// Loads the real extension in Chromium, connected to the real browser host, and checks what
// arrives at a stand-in for the tracker. Runs on Linux.

import assert from "node:assert/strict";
import path from "node:path";
import { after, before, test } from "node:test";
import { chromium } from "playwright";
import {
  data, lastDomain, readManifest, registerHost, root, startSite, startTracker, state, stopAll, stopTracker, url, waitFor,
  waitForDomain, work,
} from "./helpers.mjs";

const extension = path.join(root, "dist/extensions/chromium");
const profile = path.join(work, "profile");

let context;
let first;

before(async () => {
  registerHost("chromium", path.join(profile, "NativeMessagingHosts"));
  await startSite();
  await startTracker();

  context = await chromium.launchPersistentContext(profile, {
    channel: "chromium",
    headless: true,
    env: { ...process.env, HOURBASKET_DATA: data },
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
  await stopAll();
});

test("asks first, and reports no website before it is allowed", async () => {
  const welcome = await waitFor(() => context.pages().find((page) => page.url().endsWith("/welcome.html")), "the question");
  await welcome.setViewportSize({ width: 1280, height: 800 }); // What the Chrome Web Store asks for.
  if (process.env.SCREENSHOTS) await welcome.screenshot({ path: path.join(process.env.SCREENSHOTS, "extension-welcome.png") });
  await first.goto(url("before.example"));
  await first.bringToFront();
  await waitFor(() => state.messages.length > 0, "the connection");
  await new Promise((resolve) => setTimeout(resolve, 500));
  assert.doesNotMatch(JSON.stringify(state.messages), /before/);

  await welcome.getByRole("button", { name: "Don't track websites" }).click();
  await welcome.getByText("Website tracking is off.").waitFor();
  assert.doesNotMatch(JSON.stringify(state.messages), /before/);

  await welcome.getByRole("button", { name: "Allow website tracking" }).click();
  await welcome.getByText("Website tracking is on.").waitFor();
  await welcome.close();
  await waitForDomain("before.example");
});

test("reports the domain without the rest of the address", async () => {
  await first.goto(url("www.first.example", "/secret/path?token=abc"));
  await waitForDomain("first.example");
  assert.doesNotMatch(JSON.stringify(state.messages), /secret|token|www/);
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
  const before = state.messages.length;
  await first.goto(url("background.example", "/another/page"));
  await new Promise((resolve) => setTimeout(resolve, 300));
  assert.equal(state.messages.length, before);
});

test("browser pages are not websites", async () => {
  await first.goto("chrome://version");
  await waitFor(() => lastDomain() === undefined, "no domain");
  await first.goto(url("first.example"));
  await waitForDomain("first.example");
});

test("tells a restarted tracker the current website", async () => {
  await stopTracker();
  state.messages = [];
  await startTracker();
  await waitForDomain("first.example");
});

test("the popup shows the status and can stop website tracking", async () => {
  const worker = context.serviceWorkers()[0] ?? (await context.waitForEvent("serviceworker"));
  const id = new URL(worker.url()).host;
  const manifest = readManifest("chromium");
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

  state.isPaused = true;
  await popup.reload();
  await waitFor(async () => (await status.textContent()) === "Tracking is paused", "paused status");
});
