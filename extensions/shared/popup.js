const api = globalThis.browser ?? globalThis.chrome;

const dot = document.querySelector("#dot");
const text = document.querySelector("#status-text");
const help = document.querySelector("#help");
const track = document.querySelector("#track");

let status = null;

function describe() {
  if (!status || status.connection === "connecting") return ["", "Connecting…", ""];
  if (status.connection === "not-installed") {
    return ["bad", "TimeTrace app not found", "Install TimeTrace for Windows. This connects by itself within a minute."];
  }
  if (status.connection === "app-closed") {
    return ["bad", "TimeTrace is not running", "Open TimeTrace to start tracking again."];
  }
  if (status.isPaused) return ["", "Tracking is paused", "Resume it in the TimeTrace app."];
  if (!track.checked) return ["", "Website tracking is off here", "Browser time is still counted."];
  return ["good", "Tracking websites", ""];
}

function render() {
  const [kind, message, detail] = describe();
  dot.className = kind;
  text.textContent = message;
  help.textContent = detail;
  help.hidden = !detail;
}

api.runtime.onMessage.addListener((message) => {
  if (message.type === "status") {
    status = message.status;
    render();
  }
});

track.addEventListener("change", async () => {
  await api.storage.local.set({ isStopped: !track.checked });
  api.runtime.sendMessage({ type: "stopped-changed" });
  render();
});

async function start() {
  const { isStopped } = await api.storage.local.get({ isStopped: false });
  track.checked = !isStopped;
  status = await api.runtime.sendMessage({ type: "get-status" });
  render();
}

start();
