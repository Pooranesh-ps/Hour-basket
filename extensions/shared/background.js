// Reports the domain of the active tab to the TimeTrace app through its native host.
// Only the domain ever leaves the browser, and only to this computer.

const api = globalThis.browser ?? globalThis.chrome;

const HOST = "com.timetrace.host";
const RETRY_ALARM = "retry";

let port = null;
let sequence = 0;
let lastSent; // Undefined until something is sent on the current connection.
let status = { connection: "connecting", isPaused: false };

let isReporting = false;
let reportAgain = false;
let trace = [];
const mark = (what) => trace.push(`${what}@${Date.now()}`);

function getDomain(tab) {
  if (!tab?.url || tab.incognito) return null;
  try {
    const url = new URL(tab.url);
    return url.protocol === "https:" || url.protocol === "http:" ? url.hostname : null;
  } catch {
    return null;
  }
}

// The domain in the focused window, or null when this browser profile has no focused window.
async function getActiveDomain() {
  mark("start");
  const { isStopped } = await api.storage.local.get({ isStopped: false });
  mark("storage");
  if (isStopped) return null;

  const windows = await api.windows.getAll({ populate: false });
  mark("windows");
  const focused = windows.find((window) => window.focused);
  if (!focused) return null;

  const [tab] = await api.tabs.query({ active: true, windowId: focused.id });
  mark("tabs:" + (tab?.url || "-") + ":" + (tab?.pendingUrl || "-"));
  return getDomain(tab);
}

// Events can arrive faster than the browser answers. Only one report runs at a time, and it runs
// again if something changed meanwhile, so the last message sent is always the current state.
async function report(...why) {
  mark(`event`);
  if (isReporting) {
    reportAgain = true;
    return;
  }

  isReporting = true;
  try {
    do {
      reportAgain = false;
      const domain = await getActiveDomain();
      if (port && domain !== lastSent) {
        port.postMessage({ type: "tab", sequence: ++sequence, domain, trace: trace.join(" ") });
        trace = [];
        lastSent = domain;
      }
    } while (reportAgain);
  } catch (error) {
    // A window or the connection closed while it was being read. The next event reports again.
    console.debug("TimeTrace could not report the tab.", error);
  } finally {
    isReporting = false;
  }
}

function setStatus(next) {
  status = next;
  // Nobody is listening unless the popup is open.
  api.runtime.sendMessage({ type: "status", status }).catch(() => {});
}

// While the connection is open the browser keeps this script running.
function connect() {
  if (port) return;

  const opened = api.runtime.connectNative(HOST);
  port = opened;
  lastSent = undefined;

  opened.onMessage.addListener((message) => {
    setStatus({
      connection: message.isConnected ? "connected" : "app-closed",
      isPaused: Boolean(message.isPaused),
    });
  });

  opened.onDisconnect.addListener((closed) => {
    // Reading the error tells the browser it was handled.
    const error = closed?.error ?? api.runtime.lastError;
    console.debug("TimeTrace's host closed.", error?.message);
    if (port === opened) port = null;
    setStatus({ connection: "not-installed", isPaused: false });
  });

  report();
}

api.tabs.onActivated.addListener(report);
api.tabs.onRemoved.addListener(report);
api.tabs.onReplaced?.addListener(report);
api.tabs.onUpdated.addListener((tabId, change) => {
  if (change.url || change.status) report();
});
api.windows.onFocusChanged.addListener(report);
api.windows.onRemoved.addListener(report);

api.runtime.onMessage.addListener((message, sender, reply) => {
  if (message.type === "get-status") {
    if (port) port.postMessage({ type: "status" });
    else connect();
    reply(status);
  } else if (message.type === "stopped-changed") {
    report();
  }
});

// Connects again after TimeTrace is installed or its host stops.
api.alarms.create(RETRY_ALARM, { periodInMinutes: 1 });
api.alarms.onAlarm.addListener(connect);
api.runtime.onStartup.addListener(connect);
api.runtime.onInstalled.addListener(connect);
connect();
