// A stand-in for the tracker and a website, shared by the tests of each browser.

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { mkdtempSync, mkdirSync, readFileSync, rmSync, unlinkSync, writeFileSync } from "node:fs";
import http from "node:http";
import net from "node:net";
import { tmpdir } from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

export const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "../..");
const host = path.join(root, "src/HourBasket.BrowserBridge/bin/Debug/net10.0/HourBasket.BrowserHost");

export const work = mkdtempSync(path.join(tmpdir(), "hourbasket-extension-"));
export const data = path.join(work, "data");
mkdirSync(data);

// The same rule as AppPaths, and where .NET puts named pipes on Linux.
const hash = createHash("sha256").update(data.toUpperCase()).digest("hex").slice(0, 16).toUpperCase();
const pipe = path.join(tmpdir(), `CoreFxPipe_HourBasket-${hash}`);

export const state = { messages: [], isPaused: false };
const sockets = new Set();
let tracker;
let site;

export function readManifest(browser) {
  return JSON.parse(readFileSync(path.join(root, `extensions/native-host/${browser}.json`)));
}

/** Registers the real browser host in the folder where the browser looks for it. */
export function registerHost(browser, folder) {
  const manifest = readManifest(browser);
  mkdirSync(folder, { recursive: true });
  writeFileSync(path.join(folder, `${manifest.name}.json`), JSON.stringify({ ...manifest, path: host }));
}

export function startTracker() {
  tracker = net.createServer((socket) => {
    sockets.add(socket);
    socket.on("close", () => sockets.delete(socket));
    socket.on("error", () => {});
    let buffer = Buffer.alloc(0);
    socket.on("data", (chunk) => {
      buffer = Buffer.concat([buffer, chunk]);
      while (buffer.length >= 4 && buffer.length >= 4 + buffer.readUInt32LE(0)) {
        const length = buffer.readUInt32LE(0);
        state.messages.push(JSON.parse(buffer.subarray(4, 4 + length)));
        buffer = buffer.subarray(4 + length);
        const body = Buffer.from(JSON.stringify({ isPaused: state.isPaused, isIdle: false, connectedBrowsers: [] }));
        const header = Buffer.alloc(4);
        header.writeUInt32LE(body.length);
        socket.write(Buffer.concat([header, body]));
      }
    });
  });
  return new Promise((resolve) => tracker.listen(pipe, resolve));
}

export function stopTracker() {
  for (const socket of sockets) socket.destroy();
  return new Promise((resolve) => tracker.close(resolve));
}

export async function waitFor(check, what) {
  const end = Date.now() + 15_000;
  while (Date.now() < end) {
    const result = await check();
    if (result) return result;
    await new Promise((resolve) => setTimeout(resolve, 50));
  }
  assert.fail(`Timed out waiting for ${what}. Messages: ${JSON.stringify(state.messages)}`);
}

export const lastDomain = () => state.messages.filter((m) => m.type === "tab").at(-1)?.domain;
export const waitForDomain = (domain) => waitFor(() => lastDomain() === domain, domain);
export const url = (domain, rest = "/") => `http://${domain}:${site.address().port}${rest}`;

export function startSite() {
  site = http.createServer((request, response) => {
    response.setHeader("content-type", "text/html");
    response.end("<title>Test page</title>");
  });
  return new Promise((resolve) => site.listen(0, "127.0.0.1", resolve));
}

export async function stopAll() {
  if (tracker) await stopTracker();
  site?.close();
  try {
    unlinkSync(pipe);
  } catch {
    // Closing the server usually removes it.
  }
  rmSync(work, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 });
}
