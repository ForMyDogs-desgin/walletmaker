// Opens the WalletMaker page. If it is already open, switches to it instead.
chrome.action.onClicked.addListener(async () => {
  const open = await chrome.runtime.getContexts({ contextTypes: ["TAB"] });
  const page = open.find((c) => c.documentUrl && c.documentUrl.endsWith("/app.html"));
  if (page) {
    await chrome.tabs.update(page.tabId, { active: true });
    await chrome.windows.update(page.windowId, { focused: true });
  } else {
    await chrome.tabs.create({ url: chrome.runtime.getURL("app.html") });
  }
});
