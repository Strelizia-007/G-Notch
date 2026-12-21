// Reads the like button of the music site's own player bar. Sends only the song's title and whether it is liked.
const deep = (root, pick) => { for (const e of root.querySelectorAll('*')) { if (pick(e)) return e; const r = e.shadowRoot && deep(e.shadowRoot, pick); if (r) return r; } return null; };
const on = b => b.getAttribute('aria-checked') === 'true' || b.getAttribute('aria-pressed') === 'true';
const SITES = {
  'open.spotify.com': () => {
    const bar = document.querySelector('[data-testid="now-playing-widget"]'), b = bar && bar.querySelector('button[aria-checked]');
    return b && { title: (bar.querySelector('[data-testid="context-item-link"]') || bar.querySelector('a') || {}).textContent, button: b, liked: on(b) };
  },
  'music.youtube.com': () => {
    const r = document.querySelector('ytmusic-player-bar ytmusic-like-button-renderer'), t = document.querySelector('ytmusic-player-bar .title');
    return r && t && { title: t.textContent, button: r.querySelector('#button-shape-like button'), liked: r.getAttribute('like-status') === 'LIKE' };
  },
  'soundcloud.com': () => {
    const b = document.querySelector('.playbackSoundBadge__like'), t = document.querySelector('.playbackSoundBadge__titleLink');
    return b && t && { title: t.title, button: b, liked: b.classList.contains('sc-button-selected') };
  },
  'music.apple.com': () => {   // its player is built from nested components, so look through them for the favourite button
    const b = deep(document, e => e.tagName === 'BUTTON' && /favou?rite/i.test(e.getAttribute('aria-label') || '')), t = document.querySelector('.lcd-meta__primary, [data-testid="lcd-title"]');
    return b && t && { title: t.textContent, button: b, liked: on(b) || /undo|remove|un-?favou?rite/i.test(b.getAttribute('aria-label')) };
  },
};
const look = SITES[location.hostname];
async function tick() {
  if (!chrome.runtime || !chrome.runtime.id) return;   // the helper was updated or removed: this old copy stops
  const s = look(); let wait = 1000;
  if (s && s.title) {
    const r = await chrome.runtime.sendMessage({ title: s.title.trim(), liked: s.liked }).catch(() => null);
    if (!r) wait = 15000;   // G-Notch closed: ask again now and then
    if (r && r.press && s.button) s.button.click();
  }
  setTimeout(tick, wait);
}
tick();
