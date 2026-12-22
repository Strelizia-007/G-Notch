// Carries messages between player.js (in the music tab) and G-Notch on this PC, and tells G-Notch once a minute that the helper is here.
const post = (path, data) => fetch('http://127.0.0.1:47617/' + path, { method: 'POST', body: JSON.stringify(data) }).then(r => r.ok ? r.json() : null).catch(() => null);   // null: G-Notch isn't running
// YouTube picks a quality for the size of its tab, too soft for a whole desktop: ask for the best this video has for this account.
// Runs in YouTube's own page, where its player is. Says what it was and what it became.
async function best() {
  const p = document.getElementById('movie_player'); if (!p || !p.setPlaybackQualityRange) return '';
  const top = p.getAvailableQualityLevels().find(x => x !== 'auto'), was = p.getPlaybackQuality();   // best first
  if (top && top !== was) { p.setPlaybackQualityRange(top, top); await new Promise(r => setTimeout(r, 5000)); }
  return was + ' to ' + p.getPlaybackQuality() + ' of ' + top;
}
chrome.runtime.onMessage.addListener((m, sender, reply) => {
  if (m.to === 'quality') { chrome.scripting.executeScript({ target: { tabId: sender.tab.id }, world: 'MAIN', func: best }).then(r => reply(r[0].result), () => reply('')); return true; }
  post(m.to, m.data).then(reply); return true;
});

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
