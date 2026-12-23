// Reports the domain of the active tab to the HourBasket app through its native host.
// Only the domain ever leaves the browser, and only to this computer.

const api = globalThis.browser ?? globalThis.chrome;

const HOST = "com.hourbasket.host";
const RETRY_ALARM = "retry";

// The app from the Microsoft Store can't register a native host, so it listens here, on this computer only.
const SOCKETS = [47821, 47822, 47823].map((number) => `ws://127.0.0.1:${number}/hourbasket`);
const KEEP_AWAKE = 20_000; // The browser stops this script after 30 seconds without a message.

let port = null;
let sequence = 0;
let lastSent; // Undefined until something is sent on the current connection.
let status = { connection: "connecting", isPaused: false };

let isReporting = false;
let reportAgain = false;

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
  // Nothing about websites is reported until the person has allowed it.
  const { isAllowed } = await api.storage.local.get({ isAllowed: false });
  if (!isAllowed) return null;

  const windows = await api.windows.getAll({ populate: false });
  const focused = windows.find((window) => window.focused);
  if (!focused) return null;

  const [tab] = await api.tabs.query({ active: true, windowId: focused.id });
  return getDomain(tab);
}

// Events can arrive faster than the browser answers. Only one report runs at a time, and it runs
// again if something changed meanwhile, so the last message sent is always the current state.
async function report() {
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
        port.postMessage({ type: "tab", sequence: ++sequence, domain });
        lastSent = domain;
      }
    } while (reportAgain);
  } catch (error) {
    // A window or the connection closed while it was being read. The next event reports again.
    console.debug("HourBasket could not report the tab.", error);
  } finally {
    isReporting = false;
  }
}

function setStatus(next) {
  status = next;
  // Nobody is listening unless the popup is open.
  api.runtime.sendMessage({ type: "status", status }).catch(() => {});
}

function onMessage(message) {
  setStatus({
    connection: message.isConnected ? "connected" : "app-closed",
    isPaused: Boolean(message.isPaused),
  });
}

// While the connection is open the browser keeps this script running.
function connect() {
  if (port) return;

  const opened = api.runtime.connectNative(HOST);
  let hasAnswered = false;
  port = opened;
  lastSent = undefined;

  opened.onMessage.addListener((message) => {
    hasAnswered = true;
    onMessage(message);
  });

  opened.onDisconnect.addListener((closed) => {
    // Reading the error tells the browser it was handled.
    const error = closed?.error ?? api.runtime.lastError;
    console.debug("HourBasket's host closed.", error?.message);
    if (port === opened) port = null;
    if (hasAnswered) setStatus({ connection: "not-installed", isPaused: false });
    else connectSocket(0);
  });

  report();
}

function connectSocket(index) {
  if (port) return;
  if (index === SOCKETS.length) {
    setStatus({ connection: "not-installed", isPaused: false });
    return;
  }

  const socket = new WebSocket(SOCKETS[index]);
  const opened = { postMessage: (message) => socket.send(JSON.stringify(message)) };
  let timer;

  socket.onopen = () => {
    if (port) {
      socket.close();
      return;
    }

    port = opened;
    lastSent = undefined;
    timer = setInterval(() => opened.postMessage({ type: "status" }), KEEP_AWAKE);
    opened.postMessage({ type: "status" });
    report();
  };
  socket.onmessage = (event) => onMessage(JSON.parse(event.data));
  socket.onclose = () => {
    clearInterval(timer);
    if (port === opened) {
      port = null;
      setStatus({ connection: "not-installed", isPaused: false });
    } else {
      connectSocket(index + 1);
    }
  };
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
  } else if (message.type === "choice-changed") {
    report();
  }
});

// Connects again after HourBasket is installed or its host stops.
api.alarms.create(RETRY_ALARM, { periodInMinutes: 1 });
api.alarms.onAlarm.addListener(connect);
api.runtime.onStartup.addListener(connect);
api.runtime.onInstalled.addListener(async () => {
  connect();
  const { isAllowed } = await api.storage.local.get({ isAllowed: null });
  if (isAllowed === null) await api.tabs.create({ url: api.runtime.getURL("welcome.html") });
});
connect();
