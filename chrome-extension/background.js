// Send to E-Dustries Yoink: two right-click items. The only thing this does is hand a URL
// to Yoink.exe on this PC through Chrome's native messaging. No network, no storage, no tracking.
const HOST = "com.edustries.yoink";

chrome.runtime.onInstalled.addListener(() => {
  const contexts = ["page", "link", "video", "audio", "image"];
  chrome.contextMenus.create({ id: "video", title: "Yoink video", contexts });
  chrome.contextMenus.create({ id: "audio", title: "Yoink audio only", contexts });
});

chrome.contextMenus.onClicked.addListener((info) => {
  // A right-clicked link wins; a <video> src only if it's a real URL (blob: means "use the page").
  let url = info.linkUrl;
  if (!url && (info.mediaType === "video" || info.mediaType === "audio") && /^https?:/i.test(info.srcUrl || "")) url = info.srcUrl;
  if (!url) url = info.pageUrl;
  chrome.runtime.sendNativeMessage(HOST, { url, mode: info.menuItemId }, (reply) => {
    if (chrome.runtime.lastError) console.warn("Yoink not reachable:", chrome.runtime.lastError.message);
  });
});
