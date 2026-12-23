// Loads the real extension in Firefox through geckodriver, connected to the real browser host.
// Skipped where Firefox or geckodriver is missing. Runs on Linux.

import assert from "node:assert/strict";
import { spawn, spawnSync } from "node:child_process";
import path from "node:path";
import { after, before, test } from "node:test";
import {
  data, lastDomain, registerHost, root, startSite, startTracker, state, stopAll, url, waitFor, waitForDomain, work,
} from "./helpers.mjs";

const PORT = 4545;
const isMissing = ["geckodriver", "firefox"].some((name) => spawnSync(name, ["--version"]).status !== 0);
const options = { skip: isMissing && "Firefox and geckodriver are not installed." };

let driver;
let session;

async function send(method, command, body) {
  const response = await fetch(`http://127.0.0.1:${PORT}${command}`, {
    method,
    headers: { "content-type": "application/json" },
    body: method === "POST" ? JSON.stringify(body ?? {}) : undefined,
  });
  const { value } = await response.json();
  assert.ok(response.ok, `${command}: ${value?.message}`);
  return value;
}

const run = (method, command, body) => send(method, `/session/${session}${command}`, body);
const open = (address) => run("POST", "/url", { url: address });

before(async () => {
  if (isMissing) return;
  registerHost("firefox", path.join(work, ".mozilla/native-messaging-hosts"));
  await startSite();
  await startTracker();

  // Newer versions of Firefox let a test click on an extension's own pages only with system access.
  driver = spawn("geckodriver", ["--port", PORT, "--allow-system-access"], {
    env: { ...process.env, HOME: work, HOURBASKET_DATA: data },
    stdio: "ignore",
  });
  await waitFor(() => send("GET", "/status").catch(() => null), "geckodriver");
  const firefox = { args: ["-headless"], prefs: { "network.dns.forceResolve": "127.0.0.1" } };
  const created = await send("POST", "/session", {
    capabilities: { alwaysMatch: { browserName: "firefox", "moz:firefoxOptions": firefox } },
  });
  session = created.sessionId;
  console.log(`Firefox ${created.capabilities.browserVersion}`);
  await run("POST", "/moz/addon/install", { path: path.join(root, "dist/extensions/firefox"), temporary: true });
});

after(async () => {
  if (session) await run("DELETE", "");
  driver?.kill();
  await stopAll();
});

test("asks first, and reports no website before it is allowed", options, async () => {
  const [firstTab, welcome] = await waitFor(async () => {
    const handles = await run("GET", "/window/handles");
    return handles.length === 2 && handles;
  }, "the question");
  await open(url("before.example"));
  await waitFor(() => state.messages.length > 0, "the connection");
  await new Promise((resolve) => setTimeout(resolve, 500));
  assert.doesNotMatch(JSON.stringify(state.messages), /before/);

  await run("POST", "/window", { handle: welcome });
  const button = await run("POST", "/element", { using: "css selector", value: "#allow" });
  await run("POST", `/element/${Object.values(button)[0]}/click`);
  await run("DELETE", "/window");
  await run("POST", "/window", { handle: firstTab });
  await waitForDomain("before.example");
});

test("reports the domain without the rest of the address", options, async () => {
  await open(url("www.first.example", "/secret/path?token=abc"));
  await waitForDomain("first.example");
  assert.doesNotMatch(JSON.stringify(state.messages), /secret|token|www/);
});

test("follows tab switches", options, async () => {
  const firstTab = await run("GET", "/window");
  const { handle } = await run("POST", "/window/new", { type: "tab" });
  await run("POST", "/window", { handle });
  await open(url("second.example"));
  await waitForDomain("second.example");

  await run("POST", "/window", { handle: firstTab });
  await waitForDomain("first.example");
});

test("browser pages are not websites", options, async () => {
  await open("about:blank");
  await waitFor(() => lastDomain() === undefined, "no domain");
});
