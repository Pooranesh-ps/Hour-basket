const api = globalThis.browser ?? globalThis.chrome;

const result = document.querySelector("#result");

async function choose(isAllowed) {
  await api.storage.local.set({ isAllowed });
  await api.runtime.sendMessage({ type: "choice-changed" });
  result.textContent = isAllowed
    ? "Website tracking is on. You can close this tab."
    : "Website tracking is off. You can close this tab.";
}

document.querySelector("#allow").addEventListener("click", () => choose(true));
document.querySelector("#decline").addEventListener("click", () => choose(false));
