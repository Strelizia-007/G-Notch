// Germu scene layer: live video, ASCII theme, desktop music templates and word-by-word lyrics.
// Germu Notch writes scene.js (what to show), ascii.js (photo colours per character cell) and music.js (song + synced lines).
(() => {
const $ = id => document.getElementById(id);
const vid = $('vid'), asc = $('ascii'), fx = $('fx'), fctx = fx.getContext('2d'), edge = $('edge'), ectx = edge.getContext('2d'), box = $('music'), lyr = $('lyric');
let scene = null, music = { on: false }, grid = null, asciiId = '', lineAt = -2, words = [], times = [], lastCur = -2;

function load(file, done) {
  const s = document.createElement('script');
  s.src = file + '?t=' + Date.now();
  s.onload = () => { s.remove(); done(); };
  s.onerror = () => s.remove();
  document.head.appendChild(s);
}
const hex = h => [parseInt(h.substr(0, 2), 16), parseInt(h.substr(2, 2), 16), parseInt(h.substr(4, 2), 16)];

// ---------- live video: loop only the clean middle ----------
// Many free videos open with a title card ("Growing Cumulus Cloud ... July 3rd") and end with credits, burned into
// the picture. The page skips the first ~12% (max 8 s) and the last ~8% (max 6 s), and shows the video only once
// it is past the intro, so neither a reload nor a loop ever flashes that text.
// shortcut: fixed trims, not text detection; a video with a longer intro needs bigger trims (or your own video).
let vStart = 0, vEnd = 0;
vid.style.opacity = 0; vid.style.transition = 'opacity .8s';
vid.addEventListener('loadedmetadata', () => {
  const d = vid.duration || 0, trim = d > 20;
  vStart = trim ? Math.min(8, d * 0.12) : 0; vEnd = trim ? d - Math.min(6, d * 0.08) : d;
  vid.style.opacity = 0; vid.currentTime = vStart;
});
vid.addEventListener('seeked', () => { if (vid.currentTime >= vStart - 0.1) vid.style.opacity = 1; });
vid.addEventListener('timeupdate', () => { if (vEnd && (vid.currentTime >= vEnd || vid.currentTime < vStart - 0.5)) vid.currentTime = vStart; });
vid.addEventListener('ended', () => { vid.currentTime = vStart; vid.play().catch(() => {}); });

// ---------- scene ----------
function applyScene() {
  const sc = window.GERMU_SCENE || {};
  if (scene && JSON.stringify(sc) === JSON.stringify(scene)) return;
  const rest = s => JSON.stringify({ ...s, ink: 0, accent: 0 });
  if (scene && rest(sc) === rest(scene)) { setInk(sc.ink, sc.accent); return; }   // only the colour changed: nothing to rebuild
  scene = sc; setInk(sc.ink, sc.accent);
  if (sc.video && !sc.ascii) {
    if (!decodeURI(vid.src).endsWith(sc.video)) vid.src = sc.video;
    vid.style.display = 'block'; vid.play().catch(() => {});
  } else if (vid.getAttribute('src')) { vid.pause(); vid.removeAttribute('src'); vid.load(); vid.style.display = 'none'; }
  fx.style.display = sc.ascii ? 'block' : 'none';
  if (sc.ascii) { asc.style.display = 'block'; if (sc.ascii !== asciiId) load('ascii.js', prepareAscii); }
  else { asc.style.display = 'none'; grid = null; asciiId = ''; cells = []; lit = null; stillKey = ''; asc.width = asc.height = fx.width = fx.height = 0; }
  window.GERMU_COVERED = !!(sc.video || sc.ascii);   // the glass clock stops cutting the photo when something else is behind it
  showPhoto(); draw(); setClockStyle(sc.clock); listen(sc.beat || '');
  document.body.dataset.tpl = sc.template || 'off'; document.body.dataset.sty = sc.style || 'off';
  buildTemplate(); lineAt = -2;
}

// One colour for the clock, music and lyrics. Called many times a second while you move over the colour wheel.
let inkDue = false;
function setInk(ink, accent) {
  scene.ink = ink; scene.accent = accent;
  const c = hex((ink || '#FFFFFF').slice(1));
  window.GERMU_INK = c.join(); edgeStill = false;
  setVars({ '--accent': 'rgb(' + window.GERMU_INK + ')', '--on': (0.2126 * c[0] + 0.7152 * c[1] + 0.0722 * c[2]) > 140 ? '#111' : '#fff' });
  if (!inkDue) { inkDue = true; requestAnimationFrame(() => { inkDue = false; draw(); }); }
}
window.germuInk = (ink, accent) => { if (scene) setInk(ink, accent); };

// ---------- ASCII theme ----------
const RAMP = ' .\'`:-~=+*cox%#&@';
let cells = [], sparks = [], lastA = 0, lit = null, stillKey = '';
function prepareAscii() {
  grid = window.GERMU_ASCII; if (!grid) return;
  asciiId = grid.id; cells = [];
  for (let i = 0; i < grid.cols * grid.rows; i++) {
    const [r, g, b] = hex(grid.px.substr(i * 6, 6)), lum = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255;
    cells.push({ ch: RAMP[Math.min(RAMP.length - 1, Math.floor(lum * RAMP.length))], lum, rgb: 'rgb(' + r + ',' + g + ',' + b + ')' });
  }
  sparks = Array.from({ length: 70 }, () => ({ x: Math.random(), y: Math.random(), v: 0.0006 + Math.random() * 0.0016, ch: RAMP[8 + Math.floor(Math.random() * 9)] }));
}
function asciiFrame(t) {
  if (!grid || asc.style.display === 'none' || t - lastA < 80) return;   // ~12 fps is plenty for drifting text
  lastA = t;
  const dpr = devicePixelRatio || 1, W = Math.round(innerWidth * dpr), H = Math.round(innerHeight * dpr);
  const cw = W / grid.cols, chh = H / grid.rows, accent = scene.accent || '#34c759', [ar, ag, ab] = hex(accent.slice(1));
  const setFont = c => { c.font = Math.round(chh * 0.92) + 'px Consolas, "Cascadia Mono", monospace'; c.textAlign = 'center'; c.textBaseline = 'middle'; };
  const inkOf = c => scene.look === 'accent' ? 'rgba(' + ar + ',' + ag + ',' + ab + ',' + Math.min(1, 0.12 + c.lum * 0.95).toFixed(2) + ')' : c.rgb;
  const key = [asciiId, W, H, scene.look, scene.look === 'accent' ? accent : ''].join();   // in the photo's own colours the accent doesn't matter
  if (key !== stillKey) {   // the picture never moves: painted once, plus a lit copy of it for the scan line
    stillKey = key; asc.width = fx.width = W; asc.height = fx.height = H;
    lit = document.createElement('canvas'); lit.width = W; lit.height = H;
    const s = asc.getContext('2d', { alpha: false }), l = lit.getContext('2d');
    s.fillStyle = '#05070a'; s.fillRect(0, 0, W, H); setFont(s); setFont(l); l.fillStyle = scene.look === 'accent' ? accent : '#fff';
    cells.forEach((c, i) => {
      const x = (i % grid.cols + 0.5) * cw, y = (Math.floor(i / grid.cols) + 0.5) * chh;
      if (c.ch !== ' ') { s.fillStyle = inkOf(c); s.fillText(c.ch, x, y); }
      l.fillText(c.ch === ' ' ? '.' : c.ch, x, y);
    });
    setFont(fctx);
  }
  fctx.globalAlpha = 1; fctx.clearRect(0, 0, W, H);
  const scan = ((t / 14) % (H * 1.4)) - H * 0.2, band = chh * 3;
  for (let y = Math.max(0, Math.floor((scan - band) / chh)); y < Math.min(grid.rows, (scan + band) / chh); y++) {   // rows under the scan line light up
    const near = 1 - Math.abs((y + 0.5) * chh - scan) / band, top = Math.round(y * chh), h = Math.round((y + 1) * chh) - top;
    if (near > 0.15) { fctx.globalAlpha = 0.4 + near * 0.6; fctx.drawImage(lit, 0, top, W, h, 0, top, W, h); }
  }
  fctx.globalAlpha = 1;
  for (let n = 0; n < 36; n++) {   // a few cells flicker, so the picture feels alive
    const x = Math.floor(Math.random() * grid.cols), y = Math.floor(Math.random() * grid.rows);
    fctx.fillStyle = '#05070a'; fctx.fillRect(x * cw, y * chh, cw + 0.5, chh + 0.5);
    fctx.fillStyle = inkOf(cells[y * grid.cols + x]); fctx.fillText(RAMP[1 + Math.floor(Math.random() * (RAMP.length - 1))], (x + 0.5) * cw, (y + 0.5) * chh);
  }
  const sg = fctx.createLinearGradient(0, scan - band, 0, scan + band);   // the scan line itself
  sg.addColorStop(0, 'rgba(' + ar + ',' + ag + ',' + ab + ',0)'); sg.addColorStop(0.5, 'rgba(' + ar + ',' + ag + ',' + ab + ',.18)'); sg.addColorStop(1, 'rgba(' + ar + ',' + ag + ',' + ab + ',0)');
  fctx.fillStyle = sg; fctx.fillRect(0, scan - band, W, band * 2);
  fctx.fillStyle = accent;
  for (const p of sparks) {   // particles drifting up through the picture
    p.y -= p.v * 1.2; if (p.y < -0.02) { p.y = 1.02; p.x = Math.random(); }
    fctx.globalAlpha = 0.35 + 0.5 * Math.abs(Math.sin(t / 700 + p.x * 9)); fctx.fillText(p.ch, p.x * W, p.y * H);
  }
}
// ---------- music ----------
let dotsShown = '', dotsGrid = null, dotsBorn = 0, lastDots = 0, layout = null;
function applyMusic() {
  const m = window.GERMU_MUSIC || { on: false };
  const newSong = m.title !== music.title || m.art !== music.art;
  music = m;
  if (newSong) { lineAt = -2; own.line = -2; fillMeta(); detect = detector(); }   // a new song, a new tempo
}
const songPos = () => !music.on ? 0 : music.playing ? music.pos + (Date.now() - music.stamp) / 1000 : music.pos;

// What a template looks like inside its stage; the base size (vw) must match DeskLayout.MusicBase in ClockDrag.cs.
const STAGE = { orbit: [22, 31], vinyl: [44, 20], dots: [38, 17], edge: [26, 8], half: [50, 61], cascade: [70, 30], stage: [100, 56.25] };
const ICON = { prev: 'M6 5h2.5v14H6zM20 5v14L9.5 12z', play: 'M7 4.5v15L20 12z', pause: 'M7 5h3.5v14H7zM13.5 5H17v14h-3.5z', next: 'M15.5 5H18v14h-2.5zM4 5v14l10.5-7z', find: 'M10 3a7 7 0 1 0 4.3 12.5l5 5 1.4-1.4-5-5A7 7 0 0 0 10 3zm0 2a5 5 0 1 1 0 10 5 5 0 0 1 0-10z' };
const icon = (k, z) => '<svg viewBox="0 0 24 24"' + (z ? ' data-z="' + z + '"' : '') + '><path d="' + ICON[k] + '"/></svg>';
function buildTemplate() {
  const t = scene.template || 'off';
  const meta = '<div class="meta"><b class="t"></b><span class="a"></span><div class="prog"><i></i></div></div>';

  const inner =
    t === 'orbit' ? '<div class="ring r2 spin"><i></i></div><div class="ring r1 spin"><i></i></div><canvas class="rays" width="400" height="400"></canvas><div class="glow"></div><div class="orb spin"><img class="art"></div>' + meta :
    t === 'dots' ? '<canvas class="dots" width="480" height="480"></canvas>' + meta :
    t === 'vinyl' ? '<div class="disc spin"><u></u><img class="art"><b></b></div><div class="shine"></div><div class="arm"><i></i></div>' + meta :
    t === 'half' ? '<div class="rec"><div class="sheen spin"></div><div class="rim spin"></div><div class="lab spin"><img class="art"><i></i></div></div><div class="ws"></div>' :
    t === 'cascade' ? '<div class="cw"></div>' :
    t === 'stage' ? '<div class="sbg"><canvas width="384" height="216"></canvas></div><div class="sart"></div><video class="sv" muted playsinline autoplay></video><div class="shade"></div><canvas class="rim" width="640" height="360"></canvas>'
      + '<div class="pl sck" data-p="clock"><span></span><b></b></div><div class="pl say" data-p="words"></div><div class="pl" data-p="list"><div class="glas list"></div></div><div class="pl cov" data-p="cover"></div>'
      + '<div class="pl glas bar" data-p="bar">' + icon('prev', 'prev') + icon('play', 'play') + icon('next', 'next') + '<div class="m"><b class="t"></b><small class="a"></small><div class="sk" data-z="seek"><i><em></em></i></div></div><div class="find" data-z="search">' + icon('find') + '<span>Search music</span></div></div>' :
    t === 'edge' ? meta : '';
  box.innerHTML = (t === 'cascade' ? '<canvas class="cbg" width="64" height="36"></canvas><canvas class="dust" width="960" height="540"></canvas>' : '') + (inner ? '<div class="stage">' + inner + '</div>' : '');
  own = { line: -2, cur: -1, ws: [], ts: [], live: [] };
  const st = box.querySelector('.stage');
  if (st) { st.style.width = STAGE[t][0] + 'vw'; st.style.height = STAGE[t][1] + 'vw'; }
  dotsShown = ''; edgeStill = rim.still = false; loops = null; endFilm(); fillMeta();
  if (t === 'stage') { tell('new'); placeStage(); recentSongs(); }
}

// Stage's own pieces; Germu clicks for the page, so it hears where the buttons went once a move is over
let zonesDue = 0;
function placeStage() {
  const at = layout && layout.stage; if (!at) return;
  for (const e of box.querySelectorAll('.pl')) { const q = at[e.dataset.p]; e.style.left = q.x * 100 + 'vw'; e.style.top = q.y * 100 + 'vh'; e.style.transform = 'scale(' + q.s + ')'; const l = (layout.looks || {})[e.dataset.p] || ''; if (e.dataset.look !== l) { e.dataset.look = l; e.style.display = l === 'off' ? 'none' : ''; clockText = ''; if (e.dataset.p === 'words') { own.line = -2; e.textContent = ''; e.drum = null; e.className = 'pl say'; } } }
  clearTimeout(zonesDue); if (!layout.editing) zonesDue = setTimeout(zones, 60);
}
function setVars(o) { for (const k in o) document.documentElement.style.setProperty(k, o[k]); }
function applyLayout() {
  const g = window.GERMU_LAYOUT; if (!g || JSON.stringify(g) === JSON.stringify(layout)) return;
  layout = g;
  document.body.classList.toggle('moving', !!g.editing);   // no easing while you arrange things: follow the mouse
  if (g.clock.x !== pos.x || g.clock.y !== pos.y || g.clock.s !== pos.s) { const same = g.clock.s === pos.s; pos = g.clock; if (g.editing && same && slideClock()) slid = true; else { slid = false; draw(); } }
  else if (slid && !g.editing) { slid = false; draw(); }
  setVars({ '--mx': g.music.x, '--my': g.music.y, '--ms': g.music.s, '--lx': g.lyric.x, '--ly': g.lyric.y, '--ls': g.lyric.s });
  placeStage();
}

// A picture shaped much like the screen fills it; any other is shown whole, over the soft one
function fitCover(e, pic) {
  const shape = pic.width / pic.height, screen = innerWidth / innerHeight, near = Math.abs(shape / screen - 1) < .14;
  e.style.backgroundImage = 'url("' + pic.src + '")'; e.classList.toggle('fill', near); e.classList.toggle('side', !near && shape < screen);
  e.style.setProperty('--in', (50 - 50 * shape / screen).toFixed(2) + '%'); e.classList.add('in');
}
function fillMeta() {
  for (const e of box.querySelectorAll('.t')) e.textContent = music.title || '';
  for (const e of box.querySelectorAll('.a')) e.textContent = music.artist || '';
  for (const e of box.querySelectorAll('img.art')) { if (music.art) e.src = music.art; else e.removeAttribute('src'); }
  const wide = box.querySelector('.sbg canvas');
  if (wide) {   // softened once, on a small picture: a blur on the big one would be worked out again for every frame
    const pic = new Image(), src = music.art, whole = box.querySelector('.sart'); whole.classList.remove('in'); wide.classList.remove('in');
    pic.onload = () => { if (music.art !== src) return; const c = wide.getContext('2d'), k = Math.max(420 / pic.width, 252 / pic.height); c.filter = 'blur(6px) saturate(1.25)'; c.drawImage(pic, 192 - pic.width * k / 2, 108 - pic.height * k / 2, pic.width * k, pic.height * k); wide.classList.add('in'); fitCover(whole, pic); };
    if (src) pic.src = src;
    box.querySelector('.stage').style.setProperty('--a', music.color || 'var(--accent)');
  }
  const bg = box.querySelector('.cbg'), art = new Image();
  if (bg) { art.onload = () => { const c = bg.getContext('2d'), k = Math.max(76 / art.width, 48 / art.height); c.filter = 'blur(3px) brightness(.5) saturate(1.35)'; c.drawImage(art, 32 - art.width * k / 2, 18 - art.height * k / 2, art.width * k, art.height * k); }; if (music.art) art.src = music.art; else bg.getContext('2d').clearRect(0, 0, 64, 36); }   // a tiny picture stretched over the screen is already soft: no live blur
  if (music.dots && dotsShown !== music.dots) {   // Microdots: each new cover flies in from scattered dots
    dotsShown = music.dots; dotsBorn = performance.now(); dotsGrid = [];
    for (let y = 0; y < 15; y++) for (let x = 0; x < 24; x++) {
      const [r, g, b] = hex(music.dots.substr((y * 24 + x) * 6, 6));
      dotsGrid.push({ x, y, rgb: 'rgb(' + r + ',' + g + ',' + b + ')', lum: (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255, sx: Math.random() * 24, sy: Math.random() * 15 });
    }
  }
}

// Microdots, ~30 fps: dots swell in a ripple running out from the centre (stronger on the beat), a soft light sweeps
// across, and for the first 1.4 s of a song every dot glides from a random spot to its place.
function dotsFrame(t, b) {
  const cv = box.querySelector('canvas.dots');
  if (!cv || !dotsGrid || t - lastDots < 33) return;
  lastDots = t;
  const c = cv.getContext('2d'), cw = cv.width / 24, ch = cv.height / 15, k = Math.min(1, (t - dotsBorn) / 1400), ease = 1 - Math.pow(1 - k, 3);
  const amp = music.playing ? 1 : 0.25, sweep = ((t / 2600) % 1.6 - 0.3) * 24;
  c.clearRect(0, 0, cv.width, cv.height);
  for (const d of dotsGrid) {
    const dist = Math.hypot(d.x - 11.5, (d.y - 7) * 1.6);
    const wave = Math.sin(dist * 0.7 - t / 260) * 0.5 + 0.5, glow = Math.max(0, 1 - Math.abs(d.x - sweep) / 3);
    const r = Math.max(1.2, cw * 0.46 * (0.35 + d.lum * 0.45 + amp * (0.18 * wave + 0.22 * b * (1 - dist / 14))));
    const x = (d.sx + (d.x - d.sx) * ease + 0.5) * cw, y = (d.sy + (d.y - d.sy) * ease + 0.5) * ch;
    c.globalAlpha = 0.75 + 0.25 * glow; c.fillStyle = d.rgb;
    c.beginPath(); c.arc(x, y, r * (1 + 0.25 * glow), 0, Math.PI * 2); c.fill();
  }
  c.globalAlpha = 1;
}

// The real beat: Germu measures the sound and streams 20 frequency bands (0..99) about 40 times a second (scene.beat).
// The beat is followed the way a foot taps along: from how the last 8 seconds got louder and softer comes the tempo and
// where its beats fall, and each beat is shown right when it is due, stronger when the sound is. Songs without a clear
// tempo only flash on their big hits. Each band is stretched over its own recent range, so quiet songs move the wave too.
// With no data (Germu closed) it falls back to a steady ~118 BPM.
// shortcut: may settle on half or double the tempo of some songs; that still lands on the beat.
let bands = null, bandsAt = 0, kick = 0, kickAt = 0, feed = null, feedUrl = '', runs = [];
function detector() {
  const STEP = 25, LONG = 320, env = new Float32Array(LONG), lo = [], hi = [];   // env: how much louder things got, 8 s in 25 ms steps
  let prev = null, slot = -1, period = 0, next = 0, sure = 0, looked = 0, peak = 0.01, rise = 0;
  const e = i => env[((i % LONG) + LONG) % LONG];
  function look(now) {   // the tempo (300 to 1000 ms a beat) whose rhythm repeats best, then where in it the beats fall
    let mean = 0; for (let i = 0; i < LONG; i++) mean += env[i] / LONG;
    let vari = 0; const v = []; for (let i = LONG - 1; i >= 0; i--) { const x = e(slot - i) - mean; v.push(x); vari += x * x; }
    if (vari < 1e-6) { sure = 0; return; }
    const smooth = v.map((x, i) => x + 0.6 * ((v[i - 1] || 0) + (v[i + 1] || 0))), ac = [];
    for (let l = 0; l <= 80; l++) { let c = 0; for (let i = l; i < LONG; i++) c += smooth[i] * v[i - l]; ac[l] = c / vari * LONG / (LONG - l); }
    const old = period; let best = 0, score = -1;
    for (let l = 12; l <= 40; l++) {
      const s = (ac[l] + 0.5 * Math.max(ac[2 * l], ac[2 * l - 1] || 0, ac[2 * l + 1] || 0)) * Math.exp(-0.5 * Math.pow(Math.log2(l / 20) / 0.8, 2)) * (old && Math.abs(l - old / STEP) <= 1 ? 1.25 : 1);
      if (s > score) { score = s; best = l; }
    }
    // finer than one step: the comb that fits the last 8 s best, newest beats counting most
    let top = -1, P = best, O = 0;
    for (let p = best - 0.8; p <= best + 0.8; p += 0.1) for (let o = 0; o < p; o += 0.5) {
      let s = 0, n = 0; for (let k = LONG - 1 - o, w = 1; k >= 0; k -= p, w *= 0.93) { const i = Math.floor(k), f = k - i; s += w * (smooth[i] * (1 - f) + (smooth[i + 1] || 0) * f); n += w; }
      if (s / n > top) { top = s / n; P = p; O = o; }
    }
    sure = top / Math.sqrt(vari / LONG); period = P * STEP;
    let at = (slot - O) * STEP + STEP / 2; while (at < now) at += period;
    let off = at - next; off -= Math.round(off / period) * period;                    // the new spot against the one expected
    if (next < now || !old || Math.abs(period - old) > old * 0.08) { next = at; doubt = 0; }
    else if (Math.abs(off) < period * 0.2) { next += off * 0.35; doubt = 0; }          // small: glide there, so the beat stays even
    else if (++doubt >= 3) { next += off; doubt = 0; }                                 // clearly elsewhere three looks in a row: jump
    if (next - lastHit < period * 0.6) next += period;
  }
  let lastHit = -1e9, doubt = 0, locked = false;
  return (raw, at) => {
    let up = 0; if (prev) for (let i = 0; i < 20; i++) up += Math.max(0, raw[i] - prev[i]) * (i < 8 ? 2 : 1); prev = raw;
    const s = Math.floor(at / STEP);
    if (slot < 0 || s - slot > LONG) { slot = s; env.fill(0); }
    while (slot < s) { slot++; env[slot % LONG] = 0; }
    env[slot % LONG] += up; rise = Math.max(rise * 0.93, up); peak = Math.max(up, peak * 0.998, 0.3);
    if (at - looked > 400) { looked = at; look(at); }
    let hit = 0;
    locked = sure > (locked ? 1 : 1.25);
    if (locked) { if (at >= next - STEP / 2) { hit = 0.35 + 0.65 * Math.min(1, 1.4 * rise / peak); lastHit = at; next += period; if (next < at) next = at + period; } }
    else if (up > 0.6 * peak && at - lastHit > 240) { hit = 0.4 + 0.5 * up / peak; lastHit = at; }   // no clear tempo: only the big hits
    const level = raw.map((v, i) => {
      lo[i] = lo[i] === undefined ? v : Math.min(v, lo[i] + 0.002); hi[i] = hi[i] === undefined ? v : Math.max(v, hi[i] - 0.002);
      return Math.pow(Math.max(0, Math.min(1, (v - lo[i]) / Math.max(0.15, hi[i] - lo[i]))), 1.6);
    });
    return { hit, level };
  };
}
// self-check (runs once): it finds 95 and 128 beats a minute and lands within 45 ms of them
(() => {
  for (const bpm of [95, 128]) {
    const d = detector(), T = 60000 / bpm; let n = 0, off = 0;
    for (let t = 0; t < 20000; t += 31) if (d(Array(20).fill(0.4 + 0.4 * Math.exp(-(t % T) / 90)), t).hit && t > 10000) { n++; const x = t % T; off = Math.max(off, Math.min(x, T - x)); }
    if (Math.abs(n - 10000 / T) > 1.5 || off > 45) console.error('germu: beat self-check failed', bpm, n, off);
  }
})();
let detect = detector();
function listen(url) {
  if (url === feedUrl) return;
  feedUrl = url; if (feed) feed.close(); feed = null;
  if (!url) return;
  feed = new EventSource(url);   // reconnects by itself
  feed.onmessage = e => {
    bandsAt = performance.now();
    const r = detect(JSON.parse(e.data).map(v => v / 99), bandsAt);
    bands = r.level;
    if (r.hit) hitBeat(r.hit, bandsAt);
  };
}
function hitBeat(strength, at) {
  kick = strength; kickAt = at;
  if (scene && scene.template === 'stage') { rim.waves.push({ at, s: strength }); if (rim.waves.length > 3) rim.waves.shift(); }
  if (scene && scene.template === 'edge') { runs.push({ at, s: strength }); if (runs.length > 4) runs.shift(); }
}
const liveAudio = t => bands && t - bandsAt < 500;
function beat(t) {
  if (!music.playing) return 0;
  if (!liveAudio(t) && t - kickAt > 508) hitBeat(0.8, t);
  return kick * Math.exp(-Math.max(0, t - kickAt) / 190);
}

// Edge glow, three things on top of each other: the whole edge flashes on each beat, the top and bottom rise and fall
// like a sound wave (bass in the middle, high notes at the corners), and each beat sends two lights from the bottom
// middle around the screen. Drawn small and stretched, so it costs about 0.3 MB instead of four blurred strips.
let spot = null, spotInk = '', edgeStill = false;
function edgeFrame(t, b) {
  if (!music.playing && edgeStill) return;   // paused: a calm glow, drawn once
  edgeStill = !music.playing;
  const W = edge.width, H = edge.height, ink = window.GERMU_INK, c = ectx;
  if (spotInk !== ink) {   // one soft round light, reused for everything
    spotInk = ink; spot = document.createElement('canvas'); spot.width = spot.height = 64;
    const s = spot.getContext('2d'), g = s.createRadialGradient(32, 32, 0, 32, 32, 32);
    for (const [at, a] of [[0, 1], [0.3, 0.62], [0.6, 0.2], [1, 0]]) g.addColorStop(at, 'rgba(' + ink + ',' + a + ')');
    s.fillStyle = g; s.fillRect(0, 0, 64, 64);
  }
  const light = (x, y, r, a) => { c.globalAlpha = Math.min(1, a); c.drawImage(spot, x - r, y - r, 2 * r, 2 * r); };
  c.globalAlpha = 1; c.clearRect(0, 0, W, H);
  const deep = 14 + 44 * b;
  for (const [x0, y0, x1, y1, x, y, w, h] of [[0, 0, 0, deep, 0, 0, W, deep], [0, H, 0, H - deep, 0, H - deep, W, deep], [0, 0, deep, 0, 0, 0, deep, H], [W, 0, W - deep, 0, W - deep, 0, deep, H]]) {
    const g = c.createLinearGradient(x0, y0, x1, y1), a = 0.22 + 0.63 * b;
    g.addColorStop(0, 'rgba(' + ink + ',' + a + ')'); g.addColorStop(0.35, 'rgba(' + ink + ',' + a * 0.38 + ')'); g.addColorStop(1, 'rgba(' + ink + ',0)');
    c.fillStyle = g; c.fillRect(x, y, w, h);
  }
  if (!music.playing) return;
  for (let i = 0; i < 20; i++) {
    const real = band(t, i), v = real !== null ? real : 0.25 + 0.5 * Math.abs(Math.sin(t / (170 + i * 23) + i * 1.7)) * (0.5 + 0.5 * b);
    for (const x of [W / 2 - (i + 0.5) * W / 40, W / 2 + (i + 0.5) * W / 40]) { light(x, H + 2, 8 + 50 * v, 0.5 * v); light(x, -2, 6 + 34 * v, 0.4 * v); }
  }
  runs = runs.filter(r => t - r.at < 1100);
  const half = W / 2;
  for (const r of runs) for (let n = 0; n < 6; n++) {   // a bright head with a fading tail
    const q = Math.max(0, (t - r.at) / 1100 - n * 0.022), d = (1 - Math.pow(1 - q, 1.6)) * (W + H), side = Math.min(H, Math.max(0, d - half));
    const x = d < half ? d : d < half + H ? half : W + H - d, y = H - side, a = r.s * (1 - q) * (1 - n / 6);
    light(half + x, y, 34 - n * 3, a); light(half - x, y, 34 - n * 3, a);
  }
}
const band = (t, i) => liveAudio(t) ? bands[i] : null;   // 0..1 level of band i of 20, from the real sound when there is some
// The endless CSS animations (turning covers and rings) are stepped from here, 30 times a second.
// Left to the browser they redraw at the screen's own rate, 144 times a second on this laptop.
let loops = null, turnedAt = 0;
function turn(t) {
  if (!loops) {
    loops = box.getAnimations({ subtree: true }).filter(a => a.effect.getTiming().iterations === Infinity);
    loops.forEach(a => a.pause());
  }
  const dt = Math.min(100, t - turnedAt); turnedAt = t;
  if (music.playing) for (const a of loops) a.currentTime = (a.currentTime || 0) + dt;
}
function musicFrame(t) {
  const tpl = scene && scene.template || 'off', show = music.on && tpl !== 'off';
  box.style.opacity = show ? 1 : 0;
  document.body.classList.toggle('playing', !!music.playing);
  document.body.classList.toggle('on-stage', show && tpl === 'stage');
  const b = beat(t);
  edge.style.display = show && tpl === 'edge' ? 'block' : 'none';
  if (!show) return;
  turn(t);
  if (tpl === 'edge') edgeFrame(t, b);
  const p = songPos(), bar = box.querySelector('.prog i');
  if (bar) bar.style.width = (music.dur > 0 ? Math.min(100, p / music.dur * 100) : 0) + '%';
  if (tpl === 'orbit') {
    const cv = box.querySelector('.rays'), c = cv.getContext('2d'), u = cv.width / 17.4;   // u: pixels per vw
    c.setTransform(1, 0, 0, 1, 0, 0); c.clearRect(0, 0, cv.width, cv.height); c.fillStyle = 'rgb(' + window.GERMU_INK + ')';
    for (let i = 0; i < 40; i++) {   // a ring of bars around the turning cover
      const real = band(t, i < 20 ? i : 39 - i);   // mirrored, so the bass meets the bass and the high notes the high notes
      const h = !music.playing ? 0.3 : real !== null ? 0.1 + 0.9 * Math.pow(real, 1.7) : 0.2 + 0.8 * Math.abs(Math.sin(t / (230 + (i % 7) * 19) + i * 1.3)) * (0.5 + 0.5 * b);
      const a = (i * 9 + t / 120 % 360) * Math.PI / 180, s = Math.sin(a), k = Math.cos(a);
      c.setTransform(k, s, -s, k, cv.width / 2, cv.height / 2); c.fillRect(-0.15 * u, -(6.9 + 1.6 * h) * u, 0.3 * u, 1.6 * h * u);
    }
    box.querySelector('.glow').style.opacity = 0.6 + 0.4 * b;
  }
  if (tpl === 'dots') dotsFrame(t, b);
  if (tpl === 'half') box.querySelector('.rec').style.setProperty('--hit', b.toFixed(2));
  if (tpl === 'cascade') dustFrame(t);
  if (tpl === 'stage') stageFrame(b, p); else if (OWN[tpl]) ownWords(tpl, p);
}
// ---------- Half record and Cascade: whole scenes with their own words ----------
const OWN = { half: 1, cascade: 1, stage: 1 };
let own = { line: -2, cur: -1, ws: [], ts: [], live: [] };
const el = (tag, cls, text) => { const e = document.createElement(tag); e.className = cls; e.textContent = text || ''; return e; };
const SPOTS = [[0, 0, 1, 1], [-10, -8.4, .58, .92], [9.5, -14.4, .36, .55], [1.5, -18.5, .24, 0]];   // Cascade: where the newest word and the three before it sit (vw), their size and strength
const spot_ = q => 'translate(-50%,-50%) translate(' + q[0] + 'vw,' + q[1] + 'vw) scale(' + q[2] + ')';
function sayWord(tpl, j) {
  const word = own.ws[j];
  if (tpl === 'half') {   // big outlined words cut open in three slices, small ones in italics between them; three to a group
    let ws = [...box.querySelectorAll('.ws')].pop();
    if (j % 3 === 0) { const n = el('div', 'ws'), old = ws; old.after(n); old.classList.add('out'); setTimeout(() => old.remove(), 280); ws = n; }
    const w = el('span', 'sl ' + (word.length > 4 ? 'b' : 's'), word); w.append(el('u', '', word)); ws.append(w); return;
  }
  const b = el('b', '', word); box.querySelector('.cw').append(b); own.live.unshift(b);
  own.live.forEach((x, k) => {
    const to = SPOTS[Math.min(k, 3)], from = x.spot || [4, 6, 1.25, 0];
    x.animate([{ transform: spot_(from), opacity: from[3], filter: 'blur(' + (k ? 0 : 14) + 'px)' }, { filter: 'blur(' + (k ? 5 : 3) + 'px)', offset: .35 }, { transform: spot_(to), opacity: to[3], filter: 'blur(0)' }], { duration: 460, easing: 'cubic-bezier(.2,.9,.25,1)', fill: 'forwards' });
    x.spot = to;
  });
  while (own.live.length > 4) own.live.pop().remove();
}
function ownWords(tpl, p) {
  const L = music.lines || [], sung = L.length > 0, i = sung ? lineIndex(p) : 0;   // no synced lyrics: the song's title instead
  if (i !== own.line) {
    own.line = i; own.cur = -1;
    if (i < 0) { own.ws = []; own.ts = []; }
    else if (sung) { const tm = timing(i); own.ws = tm.ws; own.ts = tm.ts; }
    else { own.ws = (music.title || '').split(/\s+/).filter(Boolean).slice(0, 6); own.ts = own.ws.map((w, j) => p + j * .35); }
  }
  let cur = -1; for (let j = 0; j < own.ts.length && own.ts[j] <= p; j++) cur = j;
  if (cur <= own.cur) return;
  for (let j = Math.max(own.cur + 1, cur - 2); j <= cur; j++) sayWord(tpl, j);
  own.cur = cur;
}
const motes = Array.from({ length: 46 }, () => [Math.random(), Math.random(), .3 + Math.random()]);
function dustFrame(t) {
  const cv = box.querySelector('.dust'), c = cv.getContext('2d'), W = cv.width, H = cv.height;
  c.clearRect(0, 0, W, H); c.strokeStyle = 'rgb(' + window.GERMU_INK + ')';
  for (const m of motes) {
    const x = (m[0] + t / 26000 * m[2]) % 1 * W, y = (m[1] + 1 - t / 34000 * m[2] % 1) % 1 * H;
    c.globalAlpha = .12 + .3 * m[2] * Math.abs(Math.sin(t / 900 + m[0] * 20)); c.lineWidth = m[2];
    c.beginPath(); c.moveTo(x, y); c.lineTo(x + 7 * m[2], y - 5 * m[2]); c.stroke();
  }
}
// ---------- Stage ----------
const tell = s => { if (window.chrome && chrome.webview) chrome.webview.postMessage(s); };
let film = null, clockText = '', playIcon = '';
function endFilm() {
  if (film && film.pc) film.pc.close();
  film = null; const st = box.querySelector('.stage'), v = box.querySelector('.sv');
  if (st) { st.classList.remove('film'); st.style.setProperty('--a', music.color || 'var(--accent)'); }
  if (v) { v.pause(); v.srcObject = null; v.removeAttribute('src'); v.load(); }
}
// The video of the song's own browser tab: { sdp } a direct connection to that tab, { url } a short clip. The cover shows until pictures arrive and whenever they stop.
window.germuStream = async o => {
  endFilm(); const v = box.querySelector('.sv'); if (!v || window.GERMU_RESTING) return;
  const me = film = {}; v.onplaying = () => { if (film === me && v.videoWidth) box.querySelector('.stage').classList.add('film'); tell('film ' + v.videoWidth + 'x' + v.videoHeight); };
  v.onresize = () => { if (film === me && v.videoWidth) tell('film ' + v.videoWidth + 'x' + v.videoHeight); };
  v.loop = !!o.url; if (o.url) { v.src = o.url; v.play().catch(() => {}); return; }
  const pc = me.pc = new RTCPeerConnection();
  pc.ontrack = e => { v.srcObject = new MediaStream([e.track]); v.play().catch(() => {}); };
  pc.onconnectionstatechange = () => { if (film === me && ['failed', 'disconnected', 'closed'].includes(pc.connectionState)) endFilm(); };
  await pc.setRemoteDescription({ type: 'offer', sdp: o.sdp }); await pc.setLocalDescription();
  if (pc.iceGatheringState !== 'complete') await new Promise(r => { pc.onicecandidate = e => { if (!e.candidate) r(); }; setTimeout(r, 800); });
  if (film === me) tell('sdp ' + pc.localDescription.sdp);
};
// Germu clicks for the page, so it needs to know where the buttons are
function zones() {
  if (!box.querySelector('.bar')) return;
  tell('zones ' + JSON.stringify([...box.querySelectorAll('[data-z]')].map(e => { const r = e.getBoundingClientRect(); return [e.dataset.z, r.left / innerWidth, r.top / innerHeight, r.width / innerWidth, r.height / innerHeight]; })));
}
function recentSongs() {
  load('recent.js', () => {
    const list = box.querySelector('.list'), cov = box.querySelector('.cov'); if (!list) return;
    const R = window.GERMU_RECENT || []; list.textContent = cov.textContent = '';
    list.append(el('h4', '', 'Played recently'));
    R.forEach((s, i) => {
      const row = el('div'), pic = el(s.art ? 'img' : 'u'), p = el('p'); if (s.art) pic.src = s.art; row.dataset.z = 'song' + i;
      p.append(el('b', '', s.title), el('small', '', s.artist)); row.append(pic, p); list.append(row);
      if (s.art && i < 3) { const c = el('img'); c.src = s.art; c.dataset.z = 'song' + i; cov.append(c); }
    });
    requestAnimationFrame(zones); setTimeout(zones, 1000);
  });
}
window.germuRecent = recentSongs;
// The light around Stage's edge. A ribbon of colour rises and falls with 20 bands of the real sound; comets chase each other
// both ways round and leap ahead on the beat; every beat also sends a wave from the bottom middle up both sides, and where
// the two halves meet at the top they burst into sparks. A new song sets off sparks all the way round.
const rim = { waves: [], sparks: [], comets: [[0, 1, 1], [.5, 1, .8], [.25, -1, .9], [.75, -1, .7]], last: 0, song: '', ink: '', still: false };
function rimAt(d, W, H) {   // a spot on the edge (0..1 clockwise from the top left) and the way inwards
  let q = ((d % 1) + 1) % 1 * 2 * (W + H);
  if (q < W) return [q, 0, 0, 1]; q -= W; if (q < H) return [W, q, -1, 0]; q -= H; if (q < W) return [W - q, H, 0, -1]; return [0, H - (q - W), 1, 0];
}
function rimSparks(d, n, W, H, power) {
  const [x, y, nx, ny] = rimAt(d, W, H);
  for (let i = 0; i < n && rim.sparks.length < 170; i++) { const a = Math.atan2(ny, nx) + (Math.random() - .5) * 2.7, v = (.25 + Math.random()) * power; rim.sparks.push({ x, y, vx: Math.cos(a) * v * .67, vy: Math.sin(a) * v * .67, life: 1, fade: .7 + Math.random() * 1.1, r: 2 + Math.random() * 5, c: Math.random() < .3 ? 2 : i & 1 }); }
}
// Over a video the edge is calm: one soft band of light that breathes with the beat, in the colours the picture has right there
const tiny = document.createElement('canvas'); tiny.width = 16; tiny.height = 9; let tinyAt = 0, inkAt = 0;
function filmRim(t, b) {
  const v = box.querySelector('.sv'), cv = box.querySelector('.rim'), c = cv.getContext('2d'), W = cv.width, H = cv.height, s = tiny.getContext('2d', { willReadFrequently: true });
  if (t - tinyAt > 200 && v.readyState >= 2) { tinyAt = t; s.globalAlpha = .35; s.filter = 'saturate(1.7) brightness(1.35)'; s.drawImage(v, 0, 0, 16, 9); }   // a little of each new picture: colours glide
  if (t - inkAt > 1500) {   // the words' colour: the liveliest one in the picture, made light enough to read
    inkAt = t; try { const p = s.getImageData(0, 0, 16, 9).data; let best = -1, q = null; for (let i = 0; i < p.length; i += 4) { const hi = Math.max(p[i], p[i + 1], p[i + 2]), lo = Math.min(p[i], p[i + 1], p[i + 2]), w = (hi - lo) * (.4 + hi / 255); if (p[i + 3] > 100 && w > best) { best = w; q = [p[i], p[i + 1], p[i + 2]]; } }
      if (q && best > 25) { const k = 235 / Math.max(...q); box.querySelector('.stage').style.setProperty('--a', 'rgb(' + q.map(x => Math.round(Math.min(255, x * k * .8 + 48))) + ')'); } } catch (e) { }   // a clip from another address may not be read: the cover's colour stays
  }
  c.globalCompositeOperation = 'source-over'; c.globalAlpha = 1; c.clearRect(0, 0, W, H);
  let bass = 0; for (let i = 0; i < 5; i++) bass += (band(t, i) || 0) / 5; const deep = 7 + 15 * Math.max(b, bass * .7), a = .3 + .5 * b;
  for (const [x0, y0, x1, y1, x, y, w, h] of [[0, 0, 0, deep, 0, 0, W, deep], [0, H, 0, H - deep, 0, H - deep, W, deep], [0, 0, deep, 0, 0, 0, deep, H], [W, 0, W - deep, 0, W - deep, 0, deep, H]]) { const g = c.createLinearGradient(x0, y0, x1, y1); g.addColorStop(0, 'rgba(255,255,255,' + a + ')'); g.addColorStop(.4, 'rgba(255,255,255,' + a * .35 + ')'); g.addColorStop(1, 'rgba(255,255,255,0)'); c.fillStyle = g; c.fillRect(x, y, w, h); }
  c.globalCompositeOperation = 'source-in'; c.drawImage(tiny, 0, 0, W, H);
}
function rimFrame(t, b) {
  if (film && box.querySelector('.film')) { if (music.playing) filmRim(t, b); rim.sparks = []; rim.waves = []; rim.last = t; return; }
  if (!music.playing && rim.still) return; rim.still = !music.playing;   // paused: one calm picture
  const cv = box.querySelector('.rim'), c = cv.getContext('2d'), W = cv.width, H = cv.height, dt = Math.min(.1, (t - rim.last) / 1000), ink = music.color || '#ff8a3d'; rim.last = t;
  if (rim.ink !== ink) {   // soft lights: the song's colour, a neighbour of it, white, and a ring of eight that flows round
    rim.ink = ink; const [r, g, bl] = hex(ink.slice(1)).map(v => v / 255), hi = Math.max(r, g, bl), lo = Math.min(r, g, bl), d = hi - lo;
    rim.h = !d ? 265 : hi === r ? ((g - bl) / d * 60 + 360) % 360 : hi === g ? (bl - r) / d * 60 + 120 : (r - g) / d * 60 + 240; rim.sat = d < .08 ? 35 : 95;
    rim.dot = [[rim.h, rim.sat, 62], [rim.h - 48, rim.sat, 64], [rim.h, 30, 96], ...[0, 22, 40, 14, -20, -48, -70, -34].map(q => [rim.h + q, rim.sat, 56])].map(q => { const k = document.createElement('canvas'); k.width = k.height = 64; const s = k.getContext('2d'), g = s.createRadialGradient(32, 32, 0, 32, 32, 32); for (const [at, a] of [[0, 1], [.25, .65], [.6, .18], [1, 0]]) g.addColorStop(at, 'hsla(' + q[0] + ',' + q[1] + '%,' + q[2] + '%,' + a + ')'); s.fillStyle = g; s.fillRect(0, 0, 64, 64); return k; });
  }
  const light = (k, x, y, r, a) => { c.globalAlpha = Math.min(1, a); r *= .67; c.drawImage(rim.dot[k], x - r, y - r, 2 * r, 2 * r); };
  c.globalCompositeOperation = 'source-over'; c.globalAlpha = 1; c.clearRect(0, 0, W, H); c.globalCompositeOperation = 'lighter';
  const P = 2 * (W + H), foot = (W + H + W / 2) / P;   // foot: the bottom middle
  rim.waves = rim.waves.filter(w => { w.q = (t - w.at) / 820; if (w.q >= 1 && !w.done) { w.done = true; rimSparks(W / 2 / P, Math.round(10 + 20 * w.s), W, H, 210); } return w.q < 1; });
  // the ribbon
  const N = 96, U = 2 / 3, flow = t / 900;
  for (let i = 0; i < N; i++) {
    const d = i / N, away = Math.abs(((d - foot + 1.5) % 1) - .5) * 2, f = Math.min(18.99, away * 19), k = Math.floor(f), g = f - k;   // bass at the bottom middle, high notes at the top
    const v0 = band(t, k), v = v0 !== null ? v0 * (1 - g) + band(t, k + 1) * g : music.playing ? .3 + .3 * Math.sin(t / 260 + k) : .12;
    let up = 12 + 74 * v + 9 * Math.sin(d * 63 + t / 210) * (.3 + v) + 7 * Math.sin(d * 38 - t / 150) * (.3 + b);
    for (const w of rim.waves) up += 70 * w.s * (1 - w.q * .5) * Math.exp(-Math.pow((away - w.q) * 14, 2));
    const [x, y, nx] = rimAt(d, W, H), deep = Math.max(8, up) * U, wide = 38, c1 = (((d * 16 + flow) % 8) + 8) % 8, a = Math.floor(c1), m = c1 - a, force = .34 + .34 * b + .2 * v;
    for (const [col, share] of [[a, 1 - m], [(a + 1) % 8, m]]) { c.globalAlpha = Math.min(1, force * share); if (nx) c.drawImage(rim.dot[3 + col], x - deep, y - wide, 2 * deep, 2 * wide); else c.drawImage(rim.dot[3 + col], x - wide, y - deep, 2 * wide, 2 * deep); }
  }
  c.globalAlpha = .5 + .5 * b; c.lineWidth = 2 + 2 * b; c.strokeStyle = 'hsl(' + rim.h + ',' + rim.sat + '%,72%)'; c.strokeRect(0, 0, W, H);   // the thin bright line the light comes from
  if (!music.playing) return;
  // the beat's wave: two bright heads
  for (const w of rim.waves) for (const way of [1, -1]) for (let n = 0; n < 9; n++) { const q = w.q - n * .018; if (q < 0) break; const [x, y] = rimAt(foot + way * q / 2, W, H); light(n < 2 ? 2 : way > 0 ? 0 : 1, x, y, (n < 2 ? 30 : 46) - n * 3, w.s * (1 - n / 9)); }
  // comets
  const speed = .055 + .34 * b;
  rim.comets.forEach((m, i) => {
    m[0] += m[1] * speed * m[2] * dt; const tail = .05 + speed * .32;
    for (let n = 18; n >= 0; n--) { const e = n / 18, [x, y, nx, ny] = rimAt(m[0] - m[1] * e * tail, W, H), sway = 3 + 3 * Math.sin(t / 120 + n * .5 + i); light(n < 3 ? 2 : i & 1, x + nx * sway, y + ny * sway, (n < 3 ? 13 : 19) * (1 - e) + 3 + 9 * b, .85 * (1 - e)); }
    if (Math.random() < .12 + .6 * b) rimSparks(m[0], 1 + (b > .6 ? 1 : 0), W, H, 70 + 120 * b);
  });
  if (rim.song !== music.title) { rim.song = music.title; for (let i = 0; i < 40; i++) rimSparks(i / 40, 3, W, H, 230); }
  // sparks
  rim.sparks = rim.sparks.filter(p => { p.life -= dt * p.fade; p.vx *= 1 - 1.6 * dt; p.vy = p.vy * (1 - 1.6 * dt) + 40 * dt; p.x += p.vx * dt; p.y += p.vy * dt; if (p.life > 0) light(p.c, p.x, p.y, p.r * (.5 + p.life), p.life * (.65 + .35 * Math.sin(t / 45 + p.x))); return p.life > 0; });
}
function stageFrame(b, p) {
  const now = new Date(), t = hm(now);
  if (t !== clockText || !box.querySelector('.sck b').textContent) { clockText = t; const sck = box.querySelector('.sck'), look = sck.dataset.look, day = sck.querySelector('span'); sck.querySelector('b').textContent = look === 'stack' ? t.replace(':', '\n') : t;
    day.textContent = now.toLocaleDateString(undefined, look === 'day' ? { weekday: 'long' } : { weekday: 'long', day: 'numeric', month: 'long' }); if (look === 'day') day.append(el('i', '', now.toLocaleDateString(undefined, { day: 'numeric', month: 'long' }))); }
  const want = music.playing ? 'pause' : 'play', btn = box.querySelector('[data-z=play] path'); if (btn.getAttribute('d') !== ICON[want]) btn.setAttribute('d', ICON[want]);
  rimFrame(performance.now(), b);
  box.querySelector('.bar em').style.width = (music.dur > 0 ? Math.min(100, p / music.dur * 100) : 0).toFixed(1) + '%';
  const say = box.querySelector('.say'), sung = (music.lines || []).length > 0, i = sung ? lineIndex(p) : -1;
  const one = say.dataset.look === 'roll' || say.dataset.look === 'echo';   // these show one word at a time
  if (i !== own.line) {
    own.line = i; own.cur = -1; own.ts = []; own.ws = []; if (!one) say.textContent = '';
    if (i >= 0) { const tm = timing(i); own.ts = tm.ts; own.ws = tm.ws; if (!one) say.append(...tm.ws.map(w => el('span', '', w))); }
  }
  let cur = -1; for (let j = 0; j < own.ts.length && own.ts[j] <= p; j++) cur = j;
  if (cur === own.cur) return;
  own.cur = cur;
  if (say.dataset.look === 'roll') { rollTo(say, own.line, own.ws, own.ts, cur); return; }
  if (one) { say.textContent = ''; if (cur >= 0) { const w = el('b', '', own.ws[cur]); w.dataset.w = own.ws[cur]; say.append(w); } return; }
  [...say.children].forEach((e, j) => { e.className = j === cur ? 'on now' : j < cur ? 'on' : ''; });
}
// The drum of the Barrel style: the word sung now in front, two before it and two after it on the round. A new line rolls on from the last.
function rollTo(host, line, ws, ts, cur) {
  let d = host.drum; if (!d || d.at.parentNode !== host) { host.textContent = ''; d = host.drum = { at: el('div', 'drum'), line: -9, base: 0, n: 0, on: new Map() }; host.append(d.at); }
  if (d.line !== line) { for (const [id, e] of d.on) if (id >= d.base + d.n) { e.remove(); d.on.delete(id); } d.base += d.n; d.n = ws.length; d.line = line; }
  if (cur < 0) return;
  const mid = d.base + cur; d.at.classList.toggle('fast', cur > 0 && ts[cur] - ts[cur - 1] < .24);
  for (let j = Math.max(0, cur - 2); j <= Math.min(ws.length - 1, cur + 2); j++) if (!d.on.has(d.base + j)) { const e = el('b', '', ws[j]); e.style.setProperty('--fit', Math.min(1, 11 / ws[j].length)); e.style.setProperty('--k', Math.min(3, j - cur + 1)); d.at.append(e); d.on.set(d.base + j, e); }
  void d.at.offsetWidth;
  for (const [id, e] of d.on) { const k = id - mid; e.style.setProperty('--k', Math.max(-3, Math.min(3, k))); e.classList.toggle('now', k === 0); if (k < -3) { e.remove(); d.on.delete(id); } }
}
// ---------- word-by-word lyrics ----------
// LRC gives line times only: each word gets a share of the line's time by its length (85% of the gap, so the line finishes before the next).
function timing(i) {
  const L = music.lines, t0 = L[i][0], t1 = i + 1 < L.length ? L[i + 1][0] : t0 + 5, span = Math.min(t1 - t0, 9) * 0.85;
  const ws = (L[i][1] || '♪').split(/\s+/).filter(Boolean), total = ws.reduce((s, w) => s + w.length + 1, 0);
  let acc = 0;
  return { ws, ts: ws.map(w => { const at = t0 + span * acc / total; acc += w.length + 1; return at; }) };
}

function lineIndex(p) { const L = music.lines || []; let i = -1; for (let k = 0; k < L.length && L[k][0] <= p; k++) i = k; return i; }

function placeLyric() {
  const sty = scene.style;
  lyr.className = 'sty-' + sty;
  if (sty === 'clock' && window.GERMU_CLOCKBOX) {   // rides just under the clock digits, at the clock's size
    const c = window.GERMU_CLOCKBOX;
    lyr.style.left = (c.x * 100) + 'vw'; lyr.style.top = 'calc(' + (c.y * 100) + 'vh + ' + (c.size * c.h) + 'px)'; lyr.style.setProperty('--ls', c.size / (innerWidth * 0.125));
  } else { lyr.style.left = ''; lyr.style.top = ''; lyr.style.removeProperty('--ls'); }
}

function buildLine(i) {
  const sty = scene.style, L = music.lines;
  const tm = timing(i); words = tm.ws; times = tm.ts; lastCur = -2;
  placeLyric();
  const span = (w, j) => '<span class="w" data-j="' + j + '">' + w.replace(/[&<>]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' }[c])) + '</span>';
  const safe = s => (s || '♪').replace(/[&<>]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' }[c]));
  if (sty === 'code') lyr.innerHTML = (i > 0 ? '<div class="prev">// ' + safe(L[i - 1][1]) + '</div>' : '') + '<div><span class="pr">&gt;</span> <span class="typed"></span><span class="cursor">▍</span></div>';
  else if (sty === 'chat') {
    let h = '';
    for (let k = Math.max(0, i - 2); k < i; k++) h += '<div class="bub ' + (k % 2 ? 'me' : '') + '">' + safe(L[k][1]) + '</div>';
    lyr.innerHTML = h + '<div class="bub now ' + (i % 2 ? 'me' : '') + '">' + words.map(span).join(' ') + '</div>';
  } else if (sty === 'stars') {
    let seed = (i + 1) * 9301;
    const rnd = () => (seed = (seed * 49297 + 233280) % 233280) / 233280;
    const pts = words.map((w, j) => [8 + (j + 0.5) / words.length * 84 + (rnd() - 0.5) * 8, 15 + rnd() * 70]);
    lyr.innerHTML = '<svg viewBox="0 0 100 100" preserveAspectRatio="none">' + pts.slice(1).map((q, j) => '<line data-j="' + (j + 1) + '" x1="' + pts[j][0] + '" y1="' + pts[j][1] + '" x2="' + q[0] + '" y2="' + q[1] + '"/>').join('') + '</svg>'
      + words.map((w, j) => '<span class="w star" data-j="' + j + '" style="left:' + pts[j][0] + '%;top:' + pts[j][1] + '%"><i></i>' + safe(w) + '</span>').join('');
  } else if (sty === 'page') {   // three lines before and after around the one being sung
    let h = '';
    for (let k = Math.max(0, i - 3); k < i; k++) h += safe(L[k][1]) + ' ';
    h += words.map(span).join(' ') + ' ';
    for (let k = i + 1; k < Math.min(L.length, i + 4); k++) h += safe(L[k][1]) + ' ';
    lyr.innerHTML = '<div class="pg">' + h + '</div>';
  } else if (sty === 'poster') lyr.innerHTML = '<div class="big"></div><div class="small">' + words.map(span).join(' ') + '</div>';
  else if (sty !== 'roll') lyr.innerHTML = words.map(span).join(' ');
}

function lyricFrame() {
  const sty = scene && !OWN[scene.template] && scene.style || 'off';
  const ok = sty !== 'off' && music.on && (music.lines || []).length > 0;
  lyr.style.opacity = ok ? 1 : 0;
  if (!ok) { lineAt = -2; return; }
  const p = songPos(), i = lineIndex(p);
  if (i < 0) { if (lineAt !== -1) { lineAt = -1; lyr.innerHTML = ''; } return; }
  if (i !== lineAt) { lineAt = i; buildLine(i); }
  let cur = -1; for (let j = 0; j < times.length && times[j] <= p; j++) cur = j;
  if (sty === 'code') {   // typed character by character between word times
    const text = words.join(' '), next = cur + 1 < times.length ? times[cur + 1] : times[cur] + 0.4;
    const startC = words.slice(0, Math.max(0, cur)).join(' ').length + (cur > 0 ? 1 : 0), w = cur >= 0 ? words[cur].length + 1 : 0;
    const frac = cur < 0 ? 0 : Math.min(1, (p - times[cur]) / Math.max(0.05, next - times[cur]));
    lyr.querySelector('.typed').textContent = text.slice(0, Math.round(startC + w * frac));
    return;
  }
  if (cur === lastCur) return;
  lastCur = cur;
  if (sty === 'roll') { rollTo(lyr, i, words, times, cur); return; }
  for (const el of lyr.querySelectorAll('[data-j]')) {
    const j = +el.dataset.j;
    el.classList.toggle('on', j <= cur); el.classList.toggle('cur', j === cur);
    if (sty === 'fisheye' && el.classList.contains('w')) { const d = j - cur; el.style.fontSize = (1 + 0.75 * Math.exp(-d * d / 1.6)).toFixed(3) + 'em'; }   // grows in the flow, so neighbours move aside
  }
  const big = sty === 'poster' && lyr.querySelector('.big');
  if (big && cur >= 0) { big.textContent = words[cur]; big.classList.remove('pop'); void big.offsetWidth; big.classList.add('pop'); }   // restart the pop for each word
}

// ---------- loop ----------
// Germu calls this when windows cover the desktop (true) and when you can see it again (false). Resting, the page keeps
// its last picture and does nothing at all.
window.germuRest = on => {
  if (!!window.GERMU_RESTING === on) return;
  window.GERMU_RESTING = on;
  if (on) { listen(''); vid.pause(); endFilm(); return; }
  if (box.querySelector('.bar')) tell('new');
  if (scene) listen(scene.beat || '');
  if (vid.src && vid.style.display !== 'none') vid.play().catch(() => {});
  pollScene(); pollMusic(); tick(); requestAnimationFrame(frame);
};
function frame(t) {
  if (window.GERMU_RESTING) return;
  if (scene) { asciiFrame(t); musicFrame(t); lyricFrame(); }
  setTimeout(() => requestAnimationFrame(frame), 26);   // about 30 a second, and none while the page is hidden
}
function pollScene() { if (!window.GERMU_RESTING) load('scene.js', applyScene); }
window.germuScene = pollScene;   // Germu calls this when a setting changed
function pollMusic() { if (window.GERMU_RESTING) return; if (scene && (scene.template !== 'off' || scene.style !== 'off')) load('music.js', applyMusic); else if (music.on) music = { on: false }; }
pollScene(); setInterval(pollMusic, 1000);
// Desktop layout (clock, music template, lyrics): read once, then Germu says when something moves. During a drag that is
// many times a second; only the newest place is drawn, once per screen refresh.
let slid = false, placeDue = false;
const heldBox = $('held');
load('layout.js', applyLayout);
window.germuPlace = l => {
  window.GERMU_LAYOUT = l; if (placeDue) return; placeDue = true;
  requestAnimationFrame(() => {
    placeDue = false; applyLayout();
    const h = window.GERMU_LAYOUT.held; heldBox.style.display = h ? 'block' : 'none';
    if (h) { heldBox.style.width = h[2] * 100 + 'vw'; heldBox.style.height = h[3] * 100 + 'vh'; heldBox.style.transform = 'translate(' + h[0] * 100 + 'vw,' + h[1] * 100 + 'vh)'; }
  });
};
requestAnimationFrame(frame);
})();
