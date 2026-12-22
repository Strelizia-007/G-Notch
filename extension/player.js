// Reads the title and the like button of the site's own player and, when you look at your desktop with the Stage scene on,
// sends the picture of the video this tab is playing straight to G-Notch's desktop page, on this PC only.
(() => {
const deep = (root, pick) => { for (const e of root.querySelectorAll('*')) { if (pick(e)) return e; const r = e.shadowRoot && deep(e.shadowRoot, pick); if (r) return r; } return null; };
const on = b => b.getAttribute('aria-checked') === 'true' || b.getAttribute('aria-pressed') === 'true';
const $ = q => document.querySelector(q);
const main = () => $('video.html5-main-video');
const SITES = {
  'open.spotify.com': {
    song() {
      const bar = $('[data-testid="now-playing-widget"], [data-testid="now-playing-widget-v2"]'), b = bar && bar.querySelector('button[aria-checked]');
      return bar && { title: (bar.querySelector('[data-testid="context-item-link"]') || bar.querySelector('a') || {}).textContent, button: b, liked: b ? on(b) : null };
    },
    video: () => [...document.querySelectorAll('aside video, [data-testid*="now-playing"] video, [data-testid*="canvas"] video')].find(seen),   // the moving picture beside the song, not previews elsewhere
  },
  'www.youtube.com': {
    song() {
      if (!/^\/(watch|shorts)/.test(location.pathname)) return null;
      const b = $('ytd-watch-metadata like-button-view-model button');
      return { title: document.title.replace(/^\(\d+\+?\) /, '').replace(/ - YouTube$/, ''), button: b, liked: b ? on(b) : null };
    },
    video: main,
  },
  'music.youtube.com': {
    song() {
      const r = $('ytmusic-player-bar ytmusic-like-button-renderer'), t = $('ytmusic-player-bar .title');
      return r && t && { title: t.textContent, button: r.querySelector('#button-shape-like button'), liked: r.getAttribute('like-status') === 'LIKE' };
    },
    video: main,
  },
  'soundcloud.com': {
    song() {
      const b = $('.playbackSoundBadge__like'), t = $('.playbackSoundBadge__titleLink');
      return b && t && { title: t.title, button: b, liked: b.classList.contains('sc-button-selected') };
    },
    video: () => null,
  },
  'music.apple.com': {   // built from nested components: look through them
    song() {
      const b = deep(document, e => e.tagName === 'BUTTON' && /favou?rite/i.test(e.getAttribute('aria-label') || '')), t = $('.lcd-meta__primary, [data-testid="lcd-title"]');
      return t && { title: t.textContent, button: b, liked: b ? on(b) || /undo|remove|un-?favou?rite/i.test(b.getAttribute('aria-label')) : null };
    },
    video: () => deep(document, e => e.tagName === 'VIDEO' && seen(e)),
  },
};
const seen = v => v.videoWidth > 0 && v.readyState >= 2;
const site = SITES[location.hostname];
const ask = (to, data) => chrome.runtime.sendMessage({ to, data }).catch(() => null);

// ---------- the video, picture only: the sound stays in this tab ----------
let quality = '', finer = '';   // the video the best quality was asked for: once a video, so your own choice in the player stands
function fine() {
  if (!/(^|\.)youtube\.com$/.test(location.hostname)) return; const at = new URL(location.href).searchParams.get('v') || location.pathname; if (at === finer) return;
  finer = at; ask('quality', true).then(r => { quality = r || ''; });
}
// highest H.264 level first: the first in the list often stops at 720p
const level = c => { const m = /profile-level-id=([0-9a-f]{6})/i.exec(c.sdpFmtpLine || ''); return m ? parseInt(m[1].slice(4), 16) * 2 + (m[1].slice(0, 2) === '64' ? 1 : 0) : 0; };
// start sharp: left alone, a connection begins at 0.3 Mbit/s and works its way up
const quick = sdp => sdp.replace(/^(a=fmtp:\d+ (?!apt=).*)$/gm, '$1;x-google-start-bitrate=12000;x-google-min-bitrate=6000;x-google-max-bitrate=20000');
let live = null;   // { round, v, src, pc, track }
function stop() { if (!live) return; if (live.pc) live.pc.close(); if (live.track) live.track.stop(); live = null; }
async function send(v, round) {
  stop(); const me = live = { round, v, src: v.currentSrc };
  try { me.track = v.captureStream().getVideoTracks()[0]; } catch (e) { }   // refused: protected (DRM) videos, and files from another address
  if (!me.track) { if (v.currentSrc.startsWith('https:')) await ask('stream', { url: v.currentSrc }); return; }
  const pc = me.pc = new RTCPeerConnection(), out = pc.addTransceiver(me.track, { direction: 'sendonly' });
  const all = RTCRtpSender.getCapabilities('video').codecs, h264 = all.filter(c => c.mimeType === 'video/H264').sort((a, b) => level(b) - level(a));
  out.setCodecPreferences([...h264, ...all.filter(c => !h264.includes(c))]);   // most graphics cards pack this one themselves
  pc.onconnectionstatechange = () => { if (live === me && pc.connectionState === 'failed') stop(); };
  await pc.setLocalDescription();
  if (pc.iceGatheringState !== 'complete') await new Promise(r => { pc.onicecandidate = e => { if (!e.candidate) r(); }; setTimeout(r, 800); });
  const a = await ask('stream', { sdp: pc.localDescription.sdp });
  if (live !== me) return;
  if (!a || !a.sdp) { stop(); return; }
  await pc.setRemoteDescription({ type: 'answer', sdp: quick(a.sdp) });
  const p = out.sender.getParameters(); p.encodings[0].maxBitrate = 20e6; p.encodings[0].maxFramerate = 30; p.encodings[0].scaleResolutionDownBy = Math.max(1, v.videoHeight / Math.max(1080, Math.round(Math.min(screen.width, screen.height) * devicePixelRatio)));
  p.degradationPreference = 'maintain-resolution'; out.sender.setParameters(p).catch(() => {});
}

async function tick() {
  if (!chrome.runtime || !chrome.runtime.id) { stop(); return; }   // the helper was updated or removed: this old copy stops
  let wait = 1000;
  try {
    const s = site.song();
    if (s && s.title) {
      let v = site.video(); if (v && !seen(v)) v = null;
      const r = await ask('liked', { title: s.title.trim(), liked: s.liked, video: !!v, site: location.hostname, quality });
      if (!r) wait = 15000;   // G-Notch closed: ask again now and then
      if (r && r.press && s.button) s.button.click();
      if (!r || !r.watch || !v) stop();
      else fine();
      if (r && r.watch && v && (!live || live.round !== r.watch || live.v !== v || live.src !== v.currentSrc || live.track && live.track.readyState === 'ended')) send(v, r.watch).catch(stop);
    } else stop();
  } catch (e) { stop(); }
  setTimeout(tick, wait);
}
if (site) tick();
})();
