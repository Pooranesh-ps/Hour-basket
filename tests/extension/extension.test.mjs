// Loads the real extension in Chromium, connected to the real browser host, and checks what
// arrives at a stand-in for the tracker. Runs on Linux.

import assert from "node:assert/strict";
import { mkdtempSync, mkdirSync, readFileSync, rmSync, unlinkSync, writeFileSync } from "node:fs";
import http from "node:http";
import net from "node:net";
import { tmpdir } from "node:os";
import path from "node:path";
import { after, before, test } from "node:test";
import { createHash } from "node:crypto";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const extension = path.join(root, "dist/extensions/chromium");
const host = path.join(root, "src/TimeTrace.BrowserBridge/bin/Debug/net10.0/TimeTrace.BrowserHost");

const work = mkdtempSync(path.join(tmpdir(), "timetrace-extension-"));
const data = path.join(work, "data");
const profile = path.join(work, "profile");

// The same rule as AppPaths, and where .NET puts named pipes on Linux.
const hash = createHash("sha256").update(data.toUpperCase()).digest("hex").slice(0, 16).toUpperCase();
const pipe = path.join(tmpdir(), `CoreFxPipe_TimeTrace-${hash}`);

let messages = [];
let isPaused = false;
let tracker;
let sockets = new Set();
let site;
let context;
let first;

function startTracker() {
  tracker = net.createServer((socket) => {
    sockets.add(socket);
    socket.on("close", () => sockets.delete(socket));
    socket.on("error", () => {});
    let buffer = Buffer.alloc(0);
    socket.on("data", (chunk) => {
      buffer = Buffer.concat([buffer, chunk]);
      while (buffer.length >= 4 && buffer.length >= 4 + buffer.readUInt32LE(0)) {
        const length = buffer.readUInt32LE(0);
        messages.push(JSON.parse(buffer.subarray(4, 4 + length)));
        buffer = buffer.subarray(4 + length);
        const body = Buffer.from(JSON.stringify({ isPaused, isIdle: false, connectedBrowsers: [] }));
        const header = Buffer.alloc(4);
        header.writeUInt32LE(body.length);
        socket.write(Buffer.concat([header, body]));
      }
    });
  });
  return new Promise((resolve) => tracker.listen(pipe, resolve));
}

function stopTracker() {
  for (const socket of sockets) socket.destroy();
  return new Promise((resolve) => tracker.close(resolve));
}

async function waitFor(check, what) {
  const end = Date.now() + 15_000;
  while (Date.now() < end) {
    const result = await check();
    if (result) return result;
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
  assert.fail(`Timed out waiting for ${what}. Messages: ${JSON.stringify(messages)}`);
}

const lastDomain = () => messages.filter((m) => m.type === "tab").at(-1)?.domain;
const waitForDomain = (domain) => waitFor(() => lastDomain() === domain, domain);
const url = (domain, rest = "/") => `http://${domain}:${site.address().port}${rest}`;

before(async () => {
  mkdirSync(data);
  const manifest = JSON.parse(readFileSync(path.join(root, "extensions/native-host/chromium.json")));
  const hosts = path.join(profile, "NativeMessagingHosts");
  mkdirSync(hosts, { recursive: true });
  writeFileSync(path.join(hosts, `${manifest.name}.json`), JSON.stringify({ ...manifest, path: host }));

  site = http.createServer((request, response) => {
    response.setHeader("content-type", "text/html");
    response.end("<title>Test page</title>");
  });
  await new Promise((resolve) => site.listen(0, "127.0.0.1", resolve));
  await startTracker();

  context = await chromium.launchPersistentContext(profile, {
    channel: "chromium",
    headless: true,
    env: { ...process.env, TIMETRACE_DATA: data },
    args: [
      `--disable-extensions-except=${extension}`,
      `--load-extension=${extension}`,
      "--host-resolver-rules=MAP *.example 127.0.0.1",
    ],
  });
  first = context.pages()[0];
});

after(async () => {
  await context?.close();
  await stopTracker();
  site?.close();
  try {
    unlinkSync(pipe);
  } catch {
    // Closing the server usually removes it.
  }
  rmSync(work, { recursive: true, force: true });
});

test("reports the domain without the rest of the address", async () => {
  await first.goto(url("www.first.example", "/secret/path?token=abc"));
  await waitForDomain("first.example");
  assert.doesNotMatch(JSON.stringify(messages), /secret|token|www/);
});

test("follows tab switches and ignores background tabs", async () => {
  const second = await context.newPage();
  await second.goto(url("second.example"));
  await second.bringToFront();
  await waitForDomain("second.example");

  await first.goto(url("background.example"));
  await new Promise((resolve) => setTimeout(resolve, 300));
  assert.equal(lastDomain(), "second.example");

  await first.bringToFront();
  await waitForDomain("background.example");
  await second.bringToFront();
  await waitForDomain("second.example");
  await second.close();
  await waitForDomain("background.example");
});

test("sends nothing new while the domain stays the same", async () => {
  const before = messages.length;
  await first.goto(url("background.example", "/another/page"));
  await new Promise((resolve) => setTimeout(resolve, 300));
  assert.equal(messages.length, before);
});

test("browser pages are not websites", async () => {
  await first.goto("chrome://version");
  await waitFor(() => lastDomain() === undefined, "no domain");
  await first.goto(url("first.example"));
  await waitForDomain("first.example");
});

test("tells a restarted tracker the current website", async () => {
  await stopTracker();
  messages = [];
  await startTracker();
  await waitForDomain("first.example");
});

test("the popup shows the status and can stop website tracking", async () => {
  const worker = context.serviceWorkers()[0] ?? (await context.waitForEvent("serviceworker"));
  const id = new URL(worker.url()).host;
  const manifest = JSON.parse(readFileSync(path.join(root, "extensions/native-host/chromium.json")));
  assert.deepEqual(manifest.allowed_origins, [`chrome-extension://${id}/`]);

  const popup = await context.newPage();
  await popup.goto(`chrome-extension://${id}/popup.html`);
  const status = popup.locator("#status-text");
  await waitFor(async () => (await status.textContent()) === "Tracking websites", "tracking status");
  if (process.env.SCREENSHOTS) {
    await popup.setViewportSize({ width: 312, height: 300 });
    await popup.screenshot({ path: path.join(process.env.SCREENSHOTS, "extension.png") });
  }

  await popup.locator("#track").uncheck();
  assert.equal(await status.textContent(), "Website tracking is off here");
  await first.bringToFront();
  await new Promise((resolve) => setTimeout(resolve, 300));
  assert.equal(lastDomain(), undefined);

  await popup.locator("#track").check();
  await waitForDomain("first.example");

  isPaused = true;
  await popup.reload();
  await waitFor(async () => (await status.textContent()) === "Tracking is paused", "paused status");
});
