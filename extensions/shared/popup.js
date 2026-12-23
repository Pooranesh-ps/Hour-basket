const api = globalThis.browser ?? globalThis.chrome;

const dot = document.querySelector("#dot");
const text = document.querySelector("#status-text");
const help = document.querySelector("#help");
const track = document.querySelector("#track");
const choose = document.querySelector("#choose");

let status = null;
let hasChosen = false;

function describe() {
  if (!status || status.connection === "connecting") return ["", "Connecting…", ""];
  if (status.connection === "not-installed") {
    return ["bad", "HourBasket app not found", "Install HourBasket for Windows. This connects by itself within a minute."];
  }
  if (status.connection === "app-closed") {
    return ["bad", "HourBasket is not running", "Open HourBasket to start tracking again."];
  }
  if (status.isPaused) return ["", "Tracking is paused", "Resume it in the HourBasket app."];
  if (!hasChosen) return ["", "Not tracking websites yet", "Choose whether HourBasket may record them."];
  if (!track.checked) return ["", "Website tracking is off here", "Browser time is still counted."];
  return ["good", "Tracking websites", ""];
}

function render() {
  const [kind, message, detail] = describe();
  dot.className = kind;
  text.textContent = message;
  help.textContent = detail;
  help.hidden = !detail;
  choose.hidden = hasChosen;
  track.parentElement.hidden = !hasChosen;
}

api.runtime.onMessage.addListener((message) => {
  if (message.type === "status") {
    status = message.status;
    render();
  }
});

track.addEventListener("change", async () => {
  await api.storage.local.set({ isAllowed: track.checked });
  api.runtime.sendMessage({ type: "choice-changed" });
  render();
});

choose.addEventListener("click", async () => {
  await api.tabs.create({ url: api.runtime.getURL("welcome.html") });
  window.close();
});

async function start() {
  const { isAllowed } = await api.storage.local.get({ isAllowed: null });
  hasChosen = isAllowed !== null;
  track.checked = Boolean(isAllowed);
  status = await api.runtime.sendMessage({ type: "get-status" });
  render();
}

start();
