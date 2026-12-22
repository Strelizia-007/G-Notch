// Carries messages between player.js (in the music tab) and G-Notch on this PC, and tells G-Notch once a minute that the helper is here.
const post = (path, data) => fetch('http://127.0.0.1:47617/' + path, { method: 'POST', body: JSON.stringify(data) }).then(r => r.ok ? r.json() : null).catch(() => null);   // null: G-Notch isn't running
// YouTube picks a quality for the size of its tab: too soft for a whole desktop, or 4K and 8K that a Full HD screen can't show and that only fill memory.
// Runs in YouTube's own page, where its player is.
// With YouTube Premium: the best the video has. Says what it found and got.
async function fitting() {
  const p = document.getElementById('movie_player'); if (!p || !p.setPlaybackQualityRange) return '';
  let logo = ''; try { logo = window.ytInitialData.topbar.desktopTopbarRenderer.logo.topbarLogoRenderer.iconImage.iconType; } catch (e) { }
  const premium = /PREMIUM/.test(logo) || !!document.querySelector('ytd-topbar-logo-renderer a[title*="Premium"]');
  const all = p.getAvailableQualityLevels().filter(x => x !== 'auto'), was = p.getPlaybackQuality(), over = /^(hd1440|hd2160|hd2880|highres)$/;   // best first
  const fine = over.test(was) && Math.min(screen.width, screen.height) * devicePixelRatio > 1200, want = premium ? all[0] : fine ? was : all.find(x => !over.test(x));
  if (want && want !== was) { p.setPlaybackQualityRange(want, want); await new Promise(r => setTimeout(r, 4000)); }
  return (premium ? 'Premium ' : 'free ') + was + ' to ' + p.getPlaybackQuality() + ' of ' + all[0];
}
chrome.runtime.onMessage.addListener((m, sender, reply) => {
  if (m.to === 'quality') { chrome.scripting.executeScript({ target: { tabId: sender.tab.id }, world: 'MAIN', func: fitting }).then(r => reply(r[0].result), () => reply('')); return true; }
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
