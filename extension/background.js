// Carries messages between player.js (in the music tab) and G-Notch on this PC, and tells G-Notch once a minute that the helper is here.
const post = (path, data) => fetch('http://127.0.0.1:47617/' + path, { method: 'POST', body: JSON.stringify(data) }).then(r => r.ok ? r.json() : null).catch(() => null);   // null: G-Notch isn't running
chrome.runtime.onMessage.addListener((m, sender, reply) => { post(m.to, m.data).then(reply); return true; });

const me = chrome.runtime.getManifest();
async function hello() {
  const r = await post('hello', { version: me.version });
  if (r && r.update) chrome.runtime.reload();   // G-Notch was updated and the folder holds a newer helper: load it
}
chrome.alarms.create('hello', { periodInMinutes: 1 });
chrome.alarms.onAlarm.addListener(hello);
chrome.runtime.onStartup.addListener(hello);
chrome.runtime.onInstalled.addListener(async () => {
  hello();
  // music tabs that were open already: no need to reload them
  for (const t of await chrome.tabs.query({ url: me.content_scripts[0].matches })) chrome.scripting.executeScript({ target: { tabId: t.id }, files: ['player.js'] }).catch(() => {});
});
