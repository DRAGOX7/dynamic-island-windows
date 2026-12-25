{
// Put the link to the installer here once there is one. While it is empty, the page says so.
const DOWNLOAD = 'https://github.com/DRAGOX7/dynamic-island-windows/releases/download/v1.15.0/DynamicIslandSetup-1.15.0.exe';

const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
const el = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const isl = $('#isl'), desk = $('#desk'), calm = matchMedia('(prefers-reduced-motion:reduce)'), phone = matchMedia('(max-width:640px)');
const say = t => { $('#say').textContent = ''; setTimeout(() => $('#say').textContent = t, 60); };

const paths = {
  pencil: 'M5 19l1-4L16 5l3 3L9 18zM14 7l3 3', pc: 'M4 5h16v11H4zM9 20h6M12 16v4', cap: 'M2 9.500l10-5 10 5-10 5zM6 12v4c3 2.700 9 2.700 12 0v-4',
  home: 'M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z', shelf: 'M3 4h18v5H3zM5 9v11h14V9M10 13h4', notes: 'M5 3h14v11l-6 7H5zM19 14h-6v7', clock: 'M12 8v5l3 2M12 5a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM10 2h4',
  sound: 'M4 9v6h4l5 4V5L8 9zM17 9a4 4 0 0 1 0 6M19.5 6.500a8 8 0 0 1 0 11', mute: 'M4 9v6h4l5 4V5L8 9zM17 9.500l5 5M22 9.500l-5 5', code: 'M9 4c-3 0-3 2-3 4s0 4-3 4c3 0 3 2 3 4s0 4 3 4M15 4c3 0 3 2 3 4s0 4 3 4c-3 0-3 2-3 4s0 4-3 4',
  play: 'M8 5l11 7-11 7z', pause: 'M8 5v14M16 5v14', prev: 'M18 5v14l-9-7zM6 5v14', next: 'M6 5v14l9-7zM18 5v14', x: 'M6 6l12 12M18 6 6 18', check: 'M5 13l4 4L19 7', plus: 'M12 5v14M5 12h14', shield: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z', repeat: 'M4 12a8 8 0 1 1 3 6M4 20v-5h5',
  find: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM16 16l5 5', back: 'M20 12H5M11 5l-7 7 7 7', lock: 'M6 11h12v9H6zM9 11V8a3 3 0 0 1 6 0v3', copy: 'M8 8V3h8l4 4v10h-5M4 8h11v13H4z', branch: 'M7 8v8M7 8a2.500 2.500 0 1 0 0-5 2.500 2.500 0 0 0 0 5zM7 21a2.500 2.500 0 1 0 0-5 2.500 2.500 0 0 0 0 5zM17 10a2.500 2.500 0 1 0 0-5 2.500 2.500 0 0 0 0 5zM17 10c0 4-10 2-10 6', pic: 'M4 5h16v14H4zM4 16l5-5 5 5 2-2 4 4M15.500 9v0', dir: 'M3 6h6l2 2h10v11H3z', batt: 'M3 8h15v8H3zM21 11v2M6 11v2M9 11v2M12 11v2M15 11v2', power: 'M12 3v9M7 6a8 8 0 1 0 10 0', nowifi: 'M9.500 16.500a4 4 0 0 1 5 0M12 20v0M4 4l16 16M3 9a13 13 0 0 1 5-3M13 5a13 13 0 0 1 8 4', rest: 'M8 8V5h11v11h-3M5 8h11v11H5z',
  down: 'M12 4v11M7 11l5 5 5-5M5 20h14', min: 'M4 12h16', max: 'M5 5h14v14H5z', wifi: 'M3 9a13 13 0 0 1 18 0M6 13a8.500 8.500 0 0 1 12 0M9.500 16.500a4 4 0 0 1 5 0M12 20v0', bt: 'M7 7l10 10-5 4V3l5 4L7 17', mic: 'M12 3a3 3 0 0 0-3 3v6a3 3 0 0 0 6 0V6a3 3 0 0 0-3-3zM6 11a6 6 0 0 0 12 0M12 17v4', moon: 'M20 14a8 8 0 1 1-9-10 6.500 6.500 0 0 0 9 10z', cc: 'M3 6h18v12H3zM10 10.500a2 2 0 1 0 0 3M17 10.500a2 2 0 1 0 0 3', cam: 'M4 8V5a1 1 0 0 1 1-1h3M16 4h3a1 1 0 0 1 1 1v3M20 16v3a1 1 0 0 1-1 1h-3M8 20H5a1 1 0 0 1-1-1v-3M9 12h6M12 9v6',
  bell: 'M6 17V10.500a6 6 0 0 1 12 0V17l1.500 1.500h-15zM10 21h4', text: 'M5 6V4h14v2M12 4v16M9 20h6', link: 'M10 14l4-4M8 11l-3 3a3.500 3.500 0 0 0 5 5l3-3M16 13l3-3a3.500 3.500 0 0 0-5-5l-3 3', buds: 'M7 4a4 4 0 0 1 3 4v11H8v-6a5 5 0 0 1-1-9zM17 4a4 4 0 0 0-3 4v11h2v-6a5 5 0 0 0 1-9z',
  sun: 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8zM12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.500 1.500M17.500 17.500 19 19M5 19l1.500-1.500M17.500 6.500 19 5', cloud: 'M7 18a4 4 0 0 1 0-8 5.500 5.500 0 0 1 10.500 1.500A3.300 3.300 0 0 1 17 18z', rain: 'M7 14a4 4 0 0 1 0-8 5.500 5.500 0 0 1 10.500 1.500A3.300 3.300 0 0 1 17 14zM8 18l-1 3M12.500 18l-1 3M17 18l-1 3'
};
$('#icons').innerHTML = Object.entries(paths).map(([k, d]) => `<symbol id="i-${k}" viewBox="0 0 24 24"><path d="${d}"/></symbol>`).join('');
const ic = n => `<svg class="i" aria-hidden="true"><use href="#i-${n}"/></svg>`, icon = (b, n) => $('use', b).setAttribute('href', '#i-' + n);

/* The shape: springs for width, height and corners that can change their mind halfway.
   Growing has a little bounce, shrinking has none. The same numbers as the app. */
const sp = { w: { x: 150, v: 0, t: 150 }, h: { x: 34, v: 0, t: 34 } }; let frame = 0, last = 0, floating = false;
function draw() {
  isl.style.width = sp.w.x.toFixed(1) + 'px'; isl.style.height = sp.h.x.toFixed(1) + 'px'; const r = Math.min(sp.h.x * (floating ? .5 : .42), 36).toFixed(1);
  isl.style.borderRadius = floating ? r + 'px' : `0 0 ${r}px ${r}px`; isl.style.setProperty('--ear', Math.min(16, 8 + sp.h.x / 30).toFixed(1) + 'px');
}
function step(now) {
  const dt = Math.max(0, Math.min(.032, (now - last) / 1000)); let busy = false; last = now;
  for (const s of Object.values(sp)) { const k = 2 * Math.PI / (s.up ? .46 : .42), z = s.up ? .74 : .92; for (let i = 0; i < 4; i++) { s.v += (-(k * k) * (s.x - s.t) - 2 * z * k * s.v) * dt / 4; s.x += s.v * dt / 4; } if (Math.abs(s.x - s.t) < .2 && Math.abs(s.v) < 4) { s.x = s.t; s.v = 0; } else busy = true; }
  draw(); frame = busy ? requestAnimationFrame(step) : 0;
}
function settle() { cancelAnimationFrame(frame); frame = 0; for (const s of Object.values(sp)) { s.x = s.t; s.v = 0; } draw(); }
document.addEventListener('visibilitychange', () => document.hidden && settle());
function morph(w, h) {
  for (const [s, t] of [[sp.w, w], [sp.h, h]]) if (s.t !== t) { s.up = t > s.x; s.t = t; }
  if (calm.matches || document.hidden) return settle(); clearTimeout(morph.t); morph.t = setTimeout(() => frame && settle(), 1600);
  if (!frame) { last = performance.now(); frame = requestAnimationFrame(step); }
}

/* What it shows. The most urgent thing wins, as in the app. */
const views = Object.fromEntries($$('.v').map(v => [v.dataset.v, v])), st = { open: false, tab: 'home', drop: false, ask: false, alert: false, flash: '', down: false, job: false, view: '' };
function size(v) {
  const m = (isl.classList.contains('dock') ? innerWidth : desk.clientWidth) - 24, p = phone.matches;
  return { idle: [p ? 120 : 150, 34], music: [p ? 170 : 240, 36], timer: [p ? 170 : 220, 36], hud: [Math.min(320, m), 42], down: [Math.min(390, m), 42], job: [Math.min(420, m), 42], notice: [Math.min(400, m), 44], drop: [Math.min(460, m), 130], alert: [Math.min(460, m), 96], ask: [Math.min(540, m), p ? 200 : 186], open: [Math.min(740, m), p ? 412 : 284] }[v];
}
function show() {
  const v = st.drop ? 'drop' : st.ask ? 'ask' : st.open ? 'open' : st.alert ? 'alert' : st.flash || (T.run || T.left < T.total ? 'timer' : snd.on || tour.music ? 'music' : st.job ? 'job' : st.down ? 'down' : 'idle'), [w, h] = size(v);
  for (const [k, e] of Object.entries(views)) { const on = k === v; e.classList.toggle('on', on); e.inert = !on; if (on) { e.style.width = w + 'px'; e.style.height = h + 'px'; } }
  isl.dataset.v = v; bubble(v, w); $('#tap').setAttribute('aria-expanded', st.open); morph(w, h); if (v !== st.view) { st.view = v; barsOn(); }
}
/* The second bubble: a download beside whatever the island already shows. It turns, then closes into a tick. */
const bub = $('#bub');
function bubble(v, w) {
  const room = isl.classList.contains('dock') ? innerWidth - w >= 280 : desk.clientWidth - w >= 116, on = room && !['open', 'ask', 'alert', 'drop', 'down', 'job'].includes(v) && (st.down || st.got);
  bub.classList.toggle('on', !!on); bub.inert = !on; if (on) bub.classList.toggle('done', !st.down);
}
bub.onclick = () => { openApp('files'); folder('Downloads'); if (docked) desk.scrollIntoView({ block: 'center', behavior: calm.matches ? 'auto' : 'smooth' }); };
let flashT; function flash(v, ms = 1800) { st.flash = v; show(); clearTimeout(flashT); flashT = setTimeout(() => { st.flash = ''; show(); }, ms); }
function notice(title, text, i = 'check', col = 'var(--gr)', ms = 2400) { $('#nTitle').textContent = title; $('#nText').textContent = text; icon($('#nIcon'), i); $('#nIcon').style.color = col; flash('notice', ms); say(title + ' ' + text); }
function open(tab, focus) { if (tab) pick(tab); st.open = true; $('#hint').classList.add('gone'); show(); if (focus) $(`#tabs [data-t=${st.tab}]`).focus({ preventScroll: true }); }
function close(back) { if (!st.open) return; const had = isl.contains(document.activeElement); st.open = false; show(); if (back && had) $('#tap').focus({ preventScroll: true }); }
const tabs = [['home', 'Music and clock'], ['shelf', 'Shelf'], ['notes', 'Notes and to-dos'], ['timer', 'Timer', 'clock'], ['sound', 'Sound'], ['agents', 'Coding agents', 'code']];
$('#tabs').append(...tabs.map(([t, label, i]) => { const b = el('button', { innerHTML: ic(i || t), onclick: () => pick(t), id: 't-' + t, title: label }); b.dataset.t = t; b.setAttribute('role', 'tab'); b.setAttribute('aria-label', label); b.setAttribute('aria-controls', 'p-' + t); $('#p-' + t).setAttribute('aria-labelledby', 't-' + t); return b; }));
function pick(t) { st.tab = t; for (const b of $$('#tabs button')) { const on = b.dataset.t === t; b.setAttribute('aria-selected', on); b.tabIndex = on ? 0 : -1; $('#p-' + b.dataset.t).classList.toggle('on', on); } }
$('#tabs').addEventListener('keydown', e => { const d = { ArrowRight: 1, ArrowLeft: -1 }[e.key]; if (!d) return; e.preventDefault(); pick(tabs[(tabs.findIndex(x => x[0] === st.tab) + d + tabs.length) % tabs.length][0]); $(`#tabs [data-t=${st.tab}]`).focus(); });
$('#tap').onclick = e => open(st.view === 'timer' ? 'timer' : st.view === 'music' ? 'home' : st.tab, e.detail === 0); $('#shut').onclick = () => close(true);
let hover;
isl.addEventListener('pointerenter', e => { if (e.pointerType !== 'mouse') return; tour.stop(true); clearTimeout(hover); if (!st.open && !st.ask && !st.alert) hover = setTimeout(() => isl.matches(':hover') && !bub.matches(':hover') && !st.ask && !st.alert && !st.drop && $('#tap').onclick({ detail: 1 }), 260); });
isl.addEventListener('pointerleave', e => { if (e.pointerType !== 'mouse') return; clearTimeout(hover); if (st.open && !document.activeElement?.closest('#isl :is(input,textarea)')) hover = setTimeout(() => close(), 600); });
document.addEventListener('pointerdown', e => { if (st.open && !isl.contains(e.target) && !e.target.closest('[data-do],#photo')) close(); if (!e.target.closest('#menu,#start,#search')) menu(false); if (!e.target.closest('#fly,#trayVol')) fly(false); });

/* The island leaves the desktop and follows you down the page. */
let docked = false;
function dock() {
  const r = desk.getBoundingClientRect(), d = r.top < 46; if (d === docked) return; docked = d; if (d) tour.stop(); const y = isl.getBoundingClientRect().top;
  isl.classList.toggle('dock', d); (d ? document.body : desk).insertBefore(isl, d ? $('#say') : $('.taskbar')); show(); const y2 = isl.getBoundingClientRect().top;
  if (!calm.matches && Math.abs(y - y2) < 400) isl.animate([{ transform: `translate(-50%,${y - y2}px)` }, { transform: 'translate(-50%,0)' }], { duration: 380, easing: 'cubic-bezier(.2,.9,.25,1)' });
}
addEventListener('scroll', dock, { passive: true }); addEventListener('resize', () => { dock(); show(); });

/* Sound: a small generated tune and a generated sea, through a real mixer. */
const snd = { on: false, vol: .6, tune: 0, level: 0, parts: { tune: { name: 'The tune', v: .8, mute: false }, sea: { name: 'The sea', v: .3, mute: false } } };
const tunes = [['Low tide', 196, [0, 3, 5, 7, 10, 12, 15], .42, 'triangle'], ['Slack water', 220, [0, 2, 4, 7, 9, 12, 14], .56, 'sine'], ['Foghorn', 146.8, [0, 2, 3, 7, 8, 12, 14], .7, 'sine']];
let ac, master, an, gains = {}, nextAt = 0, beat = 0, sched, spec;
function audio() {
  if (ac) return; ac = new (window.AudioContext || window.webkitAudioContext)(); master = ac.createGain(); an = ac.createAnalyser(); an.fftSize = 256; an.smoothingTimeConstant = .72; spec = new Uint8Array(an.frequencyBinCount);
  master.connect(an).connect(ac.destination); for (const k in snd.parts) { gains[k] = ac.createGain(); gains[k].connect(master); }
  const echo = ac.createDelay(1), fb = ac.createGain(); echo.delayTime.value = .38; fb.gain.value = .35; gains.tune.connect(echo); echo.connect(fb).connect(echo); echo.connect(master);
  const n = ac.sampleRate * 6, buf = ac.createBuffer(1, n, ac.sampleRate), d = buf.getChannelData(0); let l = 0; for (let i = 0; i < n; i++) { l = (l + .02 * (Math.random() * 2 - 1)) / 1.02; d[i] = l * 3 * (.45 + .55 * Math.sin(Math.PI * i / n) ** 2); }
  const sea = ac.createBufferSource(); sea.buffer = buf; sea.loop = true; sea.connect(gains.sea); sea.start(); mix();
}
function mix() { if (!ac) return; const t = ac.currentTime; master.gain.setTargetAtTime(snd.on || T.ring ? snd.vol ** 1.6 : 0, t, .04); for (const [k, p] of Object.entries(snd.parts)) gains[k].gain.setTargetAtTime(p.mute ? 0 : p.v, t, .04); }
function tone(f, at, len, type, g, out) { const o = ac.createOscillator(), e = ac.createGain(); o.type = type; o.frequency.value = f; e.gain.setValueAtTime(0, at); e.gain.linearRampToValueAtTime(g, at + .015); e.gain.exponentialRampToValueAtTime(.0008, at + len); o.connect(e).connect(out); o.start(at); o.stop(at + len); }
function schedule() {
  const [, root, scale, gap, type] = tunes[snd.tune];
  while (nextAt < ac.currentTime + .5) { if (beat % 8 === 0) tone(root / 2 * 2 ** (scale[[0, 3, 2, 4][beat / 8 % 4]] / 12), nextAt, gap * 8, 'sine', .26, gains.tune); if (Math.random() < .72) tone(root * (Math.random() < .25 ? 2 : 1) * 2 ** (scale[Math.random() * scale.length | 0] / 12), nextAt, 1.6, type, .2, gains.tune); nextAt += gap; beat++; }
  sing(Math.floor(beat / 8));
}
const words = ['The tide goes out', 'and leaves the light', 'a slow blue line', 'along the night']; $('#lyric').append(...words.map(t => el('p', { textContent: t }))); const sing = i => $$('#lyric p').forEach((p, j) => p.classList.toggle('now', j === i % words.length)); sing(1);
async function play(on = !snd.on) {
  snd.on = on; if (on) { try { audio(); await ac.resume(); nextAt = ac.currentTime + .05; clearInterval(sched); schedule(); sched = setInterval(schedule, 150); } catch { snd.on = on = false; say('This browser blocked the sound'); } } else clearInterval(sched);
  mix(); for (const b of $$('[data-do=play]')) { if (b.dataset.label) b.textContent = on ? 'Pause music' : b.dataset.label; else { icon(b, on ? 'pause' : 'play'); b.setAttribute('aria-label', on ? 'Pause' : 'Play'); } } show(); barsOn(); paintOn(); paintSong();
}
function tune(d) { snd.tune = (snd.tune + d + tunes.length) % tunes.length; for (const e of $$('.song')) e.textContent = tunes[snd.tune][0]; pos = 0; if (!snd.on) play(true); else paintSong(); }
let barF = 0, barSets = []; function barsOn() { if (!barF) barF = requestAnimationFrame(bars); }
function bars() {
  const fake = tour.music && !snd.on, live = (snd.on && ac || fake) && !calm.matches && !document.hidden; if (live && !fake) { an.getByteFrequencyData(spec); let s = 0; for (let i = 1; i < 14; i++) s += spec[i]; snd.level = s / 13 / 255; } else snd.level *= .8;
  const t = performance.now() / 170; for (const set of barSets) set.forEach((b, i) => b.style.transform = `scaleY(${fake ? (.45 + .35 * Math.sin(t + i * 1.7) * Math.sin(t * .6 + i)).toFixed(2) : live ? Math.max(.12, Math.min(1, spec[2 + Math.round(i * (set.length > 9 ? 1.5 : 5))] / 190)).toFixed(2) : snd.on ? .5 : .14})`);
  barF = live ? requestAnimationFrame(bars) : 0;
}
const vols = [];
const soundRows = [['Volume', () => snd.vol, v => snd.vol = v], ...Object.values(snd.parts).map(p => [p.name, () => p.v, v => { p.v = v; p.mute = false; }, p])];
$('#p-sound').append(...soundRows.map(([name, get, set, part], i) => {
  const r = el('input', { type: 'range', min: 0, max: 100, id: 'vol' + i, value: get() * 100 }), o = el('output'), b = el(part ? 'button' : 'span', { innerHTML: ic('sound') }); r.setAttribute('aria-label', name);
  const up = () => { r.value = Math.round(get() * 100); r.style.setProperty('--p', r.value + '%'); o.textContent = part?.mute ? 'Mute' : r.value; icon(b, part?.mute ? 'mute' : 'sound'); if (part) b.setAttribute('aria-label', (part.mute ? 'Unmute ' : 'Mute ') + name.toLowerCase()); };
  r.oninput = () => { set(r.value / 100); up(); if (!i) volUI(); mix(); }; if (part) b.onclick = e => { e.preventDefault(); part.mute = !part.mute; up(); mix(); }; vols.push(up); up(); return el('label', {}, b, el('b', { textContent: name }), r, o);
}));
function volUI() { const p = Math.round(snd.vol * 100); $('#flyVol').value = p; $('#flyVol').style.setProperty('--p', p + '%'); $('#hudBar').style.transform = `scaleX(${snd.vol})`; $('#hudNum').textContent = p; $('#traySound use').setAttribute('href', '#i-' + (p ? 'sound' : 'mute')); vols[0]?.(); }
function hud(i, v) { $('#hudIcon use').setAttribute('href', '#i-' + i); $('#hudBar').style.transform = `scaleX(${v})`; $('#hudNum').textContent = Math.round(v * 100); if (!st.open) flash('hud', 1500); }
function volume(v) { snd.vol = Math.max(0, Math.min(1, v)); mix(); volUI(); hud(snd.vol ? 'sound' : 'mute', snd.vol); } $('#flyVol').oninput = e => volume(e.target.value / 100);

/* Timer */
const T = { total: 1500, left: 1500, end: 0, run: false, ring: false }, fmt = s => { s = Math.ceil(s); return (s / 60 | 0) + ':' + String(s % 60).padStart(2, '0'); };
function paintT() { for (const e of $$('.tleft')) e.textContent = fmt(T.left); for (const c of $$('.ring .fill,.dial .fill')) c.style.strokeDashoffset = 100 - 100 * T.left / T.total; $('.rnd[data-do=timer]').textContent = T.run ? 'Pause' : T.left < T.total ? 'Resume' : 'Start'; }
function setT(s, go) { T.total = T.left = s; T.run = false; st.alert = false; if (go) startT(); else { paintT(); show(); } } function startT() { T.end = Date.now() + T.left * 1000; T.run = true; paintT(); show(); }
setInterval(() => {
  if (!T.run) return; T.left = Math.max(0, (T.end - Date.now()) / 1000);
  if (!T.left) { T.run = false; T.left = T.total; alertFor(null); close(); say('Time’s up'); if (ac) { T.ring = true; mix(); const t = ac.currentTime + .05; [0, .22, .44].forEach((d, i) => tone([660, 880, 990][i], t + d, .9, 'sine', .3, master)); setTimeout(() => { T.ring = false; mix(); }, 1600); } show(); } paintT();
}, 200);
$('#chips').append(...[[10, '10 sec'], [300, '5 min'], [900, '15 min'], [1500, '25 min'], [3000, '50 min']].map(([s, t]) => el('button', { className: 'pill', textContent: t, onclick: () => setT(s) })));
$('#treset').onclick = () => setT(T.total); $('#again').onclick = () => setT(T.total, true);
$('#ticks').innerHTML = Array.from({ length: 60 }, (_, i) => `<line x1="${i % 5 ? 226 : 219}" x2="234" y1="120" y2="120" transform="rotate(${i * 6} 120 120)"/>`).join('');

/* Notes stay in this browser */
const store = { get: k => { try { return JSON.parse(localStorage.getItem('skerry-' + k)); } catch { return null; } }, set: (k, v) => { try { localStorage.setItem('skerry-' + k, JSON.stringify(v)); } catch { } } };
$('#note').value = store.get('note') || ''; $('#note').oninput = e => store.set('note', e.target.value); let todos = store.get('todos') || [{ t: 'Drag a window around' }, { t: 'Let Claude ask something' }, { t: 'Change the wallpaper' }, { t: 'Find the island', d: true }];
for (const [i, box] of $$('.todo').entries()) { const inp = el('input', { id: 'todo' + i, placeholder: 'Call Sam in 10 sec', autocomplete: 'off' }); inp.setAttribute('aria-label', 'New to-do'); const add = el('button', { innerHTML: ic('plus') }); add.setAttribute('aria-label', 'Add'); box.append(el('form', { onsubmit: e => { e.preventDefault(); const t = inp.value.trim(); if (t) { todos.unshift(readTime(t)); inp.value = ''; paintTodos(); } } }, inp, add), el('ul')); }
function paintTodos() { store.set('todos', todos); for (const ul of $$('.todo ul')) ul.replaceChildren(...todos.map(x => { const b = el('button', { className: x.d ? 'done' : '', onclick: () => { x.d = !x.d; todos = [...todos.filter(y => !y.d), ...todos.filter(y => y.d)]; paintTodos(); } }); b.append(el('span', { className: 'grow cut', textContent: x.t })); if (x.w && !x.d) b.append(el('em', { className: x.told ? 'late' : '', textContent: x.told ? 'Late' : clockOf(x.w) })); b.setAttribute('aria-pressed', !!x.d); return el('li', {}, b); })); }

/* Reminders: the time is read from the words, as in the app (which knows many more ways to say it). */
const clockOf = w => { const d = new Date(w), days = Math.round((new Date(w).setHours(0, 0, 0, 0) - new Date().setHours(0, 0, 0, 0)) / 864e5); return (days === 1 ? 'Tomorrow ' : '') + d.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' }); };
function readTime(t) {
  let m = t.match(/\bin (\d{1,4}|an?|one|two|three|five|ten)\s*(sec|min|h)[a-z]*\b/i), w;
  if (m) w = Date.now() + ({ a: 1, an: 1, one: 1, two: 2, three: 3, five: 5, ten: 10 }[m[1].toLowerCase()] || +m[1]) * { s: 1e3, m: 6e4, h: 36e5 }[m[2][0].toLowerCase()];
  else if ((m = t.match(/(\btomorrow\s+)?\bat (\d{1,2})(?::(\d\d))?\s*(am|pm)?(\s+tomorrow)?\s*$/i)) && +m[2] < 24 && +(m[3] || 0) < 60) {
    const d = new Date(), tom = m[1] || m[5], pm = (m[4] || '').toLowerCase(); let h = +m[2]; if (pm) h = h % 12 + (pm === 'pm' ? 12 : 0); else if (h && h < 7) h += 12;
    d.setHours(h, +(m[3] || 0), 0, 0); if (tom) d.setDate(d.getDate() + 1); else if (d <= Date.now()) { if (h < 12 && !pm) d.setHours(h + 12); if (d <= Date.now()) { d.setHours(h); d.setDate(d.getDate() + 1); } } w = +d;
  }
  const rest = m && t.replace(m[0], ' ').replace(/\s+/g, ' ').trim(); return rest ? { t: rest, w } : { t };
}
function alertFor(x) { st.alert = x || true; $('#alSub').textContent = x ? x.sub || 'Reminder' : 'Timer'; $('#alTitle').textContent = x ? x.t : 'Time’s up'; icon($('#alIcon'), x ? 'bell' : 'clock'); $('#again').hidden = !!x; $('#alLater').hidden = !x || !!x.sub; $('#alDone').hidden = !x; $('#dismiss').setAttribute('aria-label', x ? 'Leave it on the list' : 'Dismiss'); }
const answered = f => () => { const x = st.alert; st.alert = false; if (x && x.t) { f(x); paintTodos(); paintDue(); } show(); };
$('#dismiss').onclick = answered(x => x.told = true); $('#alDone').onclick = answered(x => { x.d = true; todos = [...todos.filter(y => !y.d), ...todos.filter(y => y.d)]; }); $('#alLater').onclick = answered(x => { x.w = Date.now() + 1e4; });
setInterval(() => { if (st.alert || st.ask || st.drop || (isl.contains(document.activeElement) && document.activeElement.matches('input,textarea'))) return; const x = todos.find(y => y.w && !y.d && !y.told && y.w <= Date.now()); if (!x) return; alertFor(x); close(); show(); say('Reminder: ' + x.t); if (ac) [0, .16].forEach((d, i) => tone([784, 1047][i], ac.currentTime + .05 + d, .7, 'sine', .22, master)); }, 250);
$('#tea').onclick = () => { todos = todos.filter(x => x.t !== 'Tea'); todos.unshift(readTime('Tea in 5 seconds')); paintTodos(); say('Tea, in 5 seconds'); };

/* Shelf: real files, real conversion, nothing uploaded */
const shelf = []; let sel = null; const kb = n => n > 1e6 ? (n / 1e6).toFixed(1) + ' MB' : Math.max(1, Math.round(n / 1e3)) + ' KB';
function add(blob, name) { const f = { blob, name, img: /^image\//.test(blob.type), url: '' }; if (f.img) f.url = URL.createObjectURL(blob); shelf.unshift(f); if (shelf.length > 8) { const o = shelf.pop(); if (o.url) URL.revokeObjectURL(o.url); } sel = f; paintShelf(); return f; }
function paintShelf(msg) {
  $('#shelf').replaceChildren(...shelf.map(f => { const b = el('button', { className: 'file', onclick: () => { sel = f; paintShelf(); } }, f.img ? el('img', { src: f.url, alt: '' }) : el('i'), el('span', { textContent: f.name }), el('em', { textContent: kb(f.blob.size) })); b.setAttribute('aria-pressed', f === sel); return b; })); if (!shelf.length) $('#shelf').append(el('p', { textContent: 'The shelf is empty' }));
  $('#conv').replaceChildren(...(sel?.img ? [['Small JPG', 'image/jpeg', 1600], ['JPG', 'image/jpeg', 1e5], ['PNG', 'image/png', 1e5]] : []).map(([t, type, max]) => el('button', { className: 'pill', textContent: t, onclick: () => convert(sel, type, max) })));
  $('#fileNote').textContent = msg || (sel ? sel.img ? 'Convert it to:' : 'This page converts pictures only.' : 'Drop any file on this page. It stays in this tab and is never uploaded.');
}
async function convert(f, type, max) {
  try {
    const im = new Image(); im.src = f.url; await im.decode(); const k = Math.min(1, max / Math.max(im.naturalWidth, im.naturalHeight)), c = el('canvas', { width: Math.round(im.naturalWidth * k), height: Math.round(im.naturalHeight * k) }), x = c.getContext('2d');
    if (type === 'image/jpeg') { x.fillStyle = '#fff'; x.fillRect(0, 0, c.width, c.height); } x.imageSmoothingQuality = 'high'; x.drawImage(im, 0, 0, c.width, c.height); const b = await new Promise(r => c.toBlob(r, type, .82)); if (!b) throw 0;
    const base = f.name.replace(/\.[^.]+$/, '') + (max < 1e5 ? ' small' : ''), ext = type === 'image/png' ? '.png' : '.jpg'; let n = base + ext, i = 2; while (shelf.some(s => s.name === n)) n = `${base} (${i++})${ext}`; add(b, n); const t = `${kb(f.blob.size)} became ${kb(b.size)}. To keep it, right-click the picture and save it.`; paintShelf(t); say(t); return b;
  } catch { paintShelf('This picture can’t be read here. Try a JPG or PNG.'); }
}
function take(list) { for (const f of list) add(f, f.name); open('shelf'); say('On the shelf'); } $('#pick').onchange = e => { if (e.target.files.length) take(e.target.files); e.target.value = ''; };
const hasFile = e => [...(e.dataTransfer?.types || [])].includes('Files'); let dragT;
addEventListener('dragover', e => { if (!hasFile(e)) return; e.preventDefault(); tour.stop(); st.drop = true; show(); clearTimeout(dragT); dragT = setTimeout(() => { st.drop = false; show(); }, 250); }); addEventListener('drop', e => { if (!hasFile(e)) return; e.preventDefault(); clearTimeout(dragT); st.drop = false; take(e.dataTransfer.files); });
const photoSvg = `<svg xmlns="http://www.w3.org/2000/svg" width="2400" height="1600" viewBox="0 0 600 400"><defs><linearGradient id="a" x2="0" y2="1"><stop stop-color="#34296e"/><stop offset=".6" stop-color="#c94f86"/><stop offset="1" stop-color="#ffb070"/></linearGradient><linearGradient id="b" x2="0" y2="1"><stop stop-color="#8a4a8e"/><stop offset="1" stop-color="#1a1a4a"/></linearGradient></defs><path fill="url(#a)" d="M0 0h600v230H0z"/><circle cx="470" cy="150" r="38" fill="#ffe7b8"/><path d="M0 226c70-40 150-44 230-18 90-34 220-30 370 12v20H0z" fill="#5b3a78"/><path fill="url(#b)" d="M0 226h600v174H0z"/><path d="M0 250c90-26 170-18 250 4 50 14 70 40 40 54-90 24-200 22-290 14z" fill="#7a4668"/><path d="M0 292c100 22 200 16 300 2-10 20-120 34-300 28z" fill="#3f2550"/><path d="M60 262v-62l46-38 46 38v66z" fill="#d8403a"/><path d="M152 200h74v62l-74 4z" fill="#8c2340"/><path d="M50 206l56-46h78l52 42h-78l-52-42-50 50z" fill="#1c1640"/><path d="M92 214h28v26H92zM176 214h26v24h-26z" fill="#ffd56b" stroke="#ffe9d0" stroke-width="5"/><path d="M250 268h130v8H250zM270 276v34M310 276v36M352 276v36" stroke="#2c1a3c" stroke-width="7" fill="#4a2f50"/><path d="M400 318h120l-18 26h-86z" fill="#ffe9d0"/><path d="M458 318V214l46 92z" fill="#ffe9d0"/><path d="M452 306v-78l-32 78z" fill="#ffb99a"/><g stroke="#ffc9a0" stroke-width="3" stroke-linecap="round" opacity=".8"><path d="M430 250h84M448 264h50M60 350h60M220 362h80M380 372h110M330 336h40"/></g></svg>`;
const photoUrl = 'data:image/svg+xml,' + encodeURIComponent(photoSvg), photo = $('#photo'); $('i', photo).style.backgroundImage = `url("${photoUrl}")`; let photoBlob;
async function harbour() { if (!photoBlob) { const im = new Image(); im.src = photoUrl; await im.decode(); const c = el('canvas', { width: 2400, height: 1600 }); c.getContext('2d').drawImage(im, 0, 0, 2400, 1600); photoBlob = await new Promise(r => c.toBlob(r, 'image/png')); } return shelf.find(f => f.blob === photoBlob) || add(photoBlob, 'harbour.png'); }
async function shelve() { sel = await harbour(); paintShelf(); open('shelf'); say('harbour.png is on the shelf'); }
async function shrink() { const f = await harbour(), b = await convert(f, 'image/jpeg', 1600), [x, y] = $$('#sizes div'); $('b', x).textContent = kb(f.blob.size); $('b', y).textContent = kb(b.size); $('i', y).style.width = Math.max(4, 100 * b.size / f.blob.size) + '%'; notice('harbour small.jpg', kb(b.size), 'shelf'); }
let held = null;
photo.addEventListener('pointerdown', e => { if (e.button) return; photo.setPointerCapture(e.pointerId); held = { x: e.clientX, y: e.clientY, dx: 0, dy: 0, vy: 0, t: e.timeStamp, far: false }; photo.getAnimations().forEach(a => a.cancel()); });
photo.addEventListener('pointermove', e => { if (!held) return; const dy = e.clientY - held.y, dt = Math.max(1, e.timeStamp - held.t); held.vy = .6 * held.vy + .4 * (dy - held.dy) / dt * 1000; held.dx = e.clientX - held.x; held.dy = dy; held.t = e.timeStamp; if (!held.far && Math.hypot(held.dx, dy) < 6) return; held.far = true; photo.classList.add('held'); photo.style.transform = `translate(${held.dx}px,${dy}px)`; const r = isl.getBoundingClientRect(); held.near = Math.abs(e.clientX - r.x - r.width / 2) < r.width / 2 + 70 && e.clientY < r.bottom + 70; st.drop = held.near; show(); });
const release = e => { if (!held) return; const h = held; held = null; photo.classList.remove('held'); st.drop = false; show(); const from = photo.style.transform; photo.style.transform = ''; if (!h.far) return; photo.dataset.moved = 1; setTimeout(() => delete photo.dataset.moved, 50); if (!calm.matches) photo.animate([{ transform: from + (h.near ? ' scale(.3)' : ''), opacity: h.near ? 0 : 1 }, { transform: 'none', opacity: 1 }], { duration: 420, easing: 'cubic-bezier(.2,1.1,.3,1)' }); if (h.near && e.type !== 'pointercancel') shelve(); };
photo.addEventListener('pointerup', release); photo.addEventListener('pointercancel', release); photo.onclick = () => { if (!photo.dataset.moved) shelve(); };

/* The coding agent */
let agent = 'work', armT; const lines = { work: '<u>●</u> Running <b>npm test</b>', ask: '<b>●</b> Wants to run <b>npm test</b>\n\nWaiting for your answer.', allow: '<u>●</u> Allowed once, from the island\n  leap years     passed\n  common years   passed\n<u>●</u> Done', deny: '<s>●</s> Denied, from the island\n\nOkay, I won’t run the tests.', claude: '<b>●</b> Wants to run <b>npm test</b>\n\n  Allow this command? <b>y/n</b>' };
const sess = { work: 'tide-tables is running npm test', ask: 'tide-tables needs you', allow: 'tide-tables finished', deny: 'tide-tables carries on without the tests', claude: 'tide-tables is waiting in its own window' };
function paintA() { for (const t of $$('.term')) t.innerHTML = '&gt; add a test for leap years\n\n<u>●</u> Edited <b>tides.test.ts</b>\n' + lines[agent]; $('.sess').textContent = sess[agent]; $('.sess').classList.toggle('need', agent === 'ask'); paintLog(); }
/* The same session, in its own window. You can answer there too. */
const logLine = { read: ['ok', '<b>Read</b>(tides.ts)'], edit: ['ok', '<b>Update</b>(tides.test.ts)<ins>+ test(\'leap years\', () => {</ins>'], run: ['', '<b>Bash</b>(npm test)'], busy: ['wait', 'Running the tests…'], pass: ['ok', '<b>Bash</b>(npm test)<em><u>✓</u> common years</em><em><u>✓</u> leap years</em>'], done: ['ok', 'Both tests pass.'], no: ['no', '<b>Bash</b>(npm test)<em>You said no</em>'], fine: ['ok', 'Okay, I won’t run the tests.'] };
const logs = { work: ['read', 'edit', 'run', 'busy'], ask: ['read', 'edit', 'Q'], claude: ['read', 'edit', 'Q'], allow: ['read', 'edit', 'pass', 'done'], deny: ['read', 'edit', 'no', 'fine'] }; let shown = [];
function paintLog() {
  const box = $('.log'), list = logs[agent]; if (!box || shown.join() === list.join()) return; let same = 0; while (same < shown.length && shown[same] === list[same]) same++; [...box.children].slice(same).forEach(x => x.remove()); shown = list;
  const add = list.slice(same).map(k => k === 'Q' ? el('div', { className: 'opts' }, el('span', { textContent: 'Claude wants to run a command' }), el('code', { textContent: 'npm test' }), el('button', { textContent: '1. Yes', onclick: () => decide('allow') }), el('button', { textContent: '2. No', onclick: () => decide('deny') })) : el('p', { className: logLine[k][0], innerHTML: logLine[k][1] })); box.append(...add); $('.foot3 button').hidden = list.includes('Q'); $('.cc').scrollTop = 1e4;
  $('.vs .res').textContent = { allow: '✓ 2 tests passed', work: 'Running tests…' }[agent] || ''; if (moves()) G.fromTo(add, { y: 10, autoAlpha: 0 }, { y: 0, autoAlpha: 1, duration: .34, stagger: .09, ease: 'power2.out' });
}
function decide(a) { if (st.ask) return answer(a); agent = a; paintA(); notice('tide-tables', a === 'allow' ? 'Allowed' : 'Denied', a === 'allow' ? 'check' : 'x', a === 'allow' ? 'var(--gr)' : '#ff6b5e'); }
function ask() { agent = 'ask'; st.ask = true; st.open = false; paintA(); const b = [$('#allow'), $('#deny')]; b.forEach(x => x.disabled = true); clearTimeout(armT); armT = setTimeout(() => b.forEach(x => x.disabled = false), 700); show(); say('Claude wants to run npm test. Choose Allow once or Deny in the island.'); }
function answer(a) { if (!st.ask) return; agent = a; st.ask = false; paintA(); notice('tide-tables', { allow: 'Allowed once', deny: 'Denied', claude: 'Waiting in Claude' }[a], a === 'allow' ? 'check' : a === 'deny' ? 'x' : 'code', a === 'allow' ? 'var(--gr)' : a === 'deny' ? '#ff6b5e' : 'var(--or)'); }
$('#allow').onclick = () => answer('allow'); $('#deny').onclick = () => answer('deny'); $('#later').onclick = () => answer('claude');
let dl; function download() { clearInterval(dl); let mb = 0; st.down = true; st.got = false; $('#downText').textContent = '0 MB'; show(); dl = setInterval(() => { mb += .4 + Math.random() * .5; if (mb < 8.4) $('#downText').textContent = mb.toFixed(1) + ' MB'; else { clearInterval(dl); st.down = false; st.got = bub.classList.contains('on'); setTimeout(() => { st.got = false; show(); }, 2200); notice('timetable.pdf', 'Downloaded'); arrived(); } }, 190); }
/* A long job: Windows copying files. The ring fills as far as it has got, then a green tick. */
let jb; function paintJob(p, ok) { const left = Math.max(1, Math.round((100 - p) / 5.5 * .26)); for (const t of $$('.jobText')) t.textContent = ok ? 'Done' : p < 6 ? 'Calculating…' : `${Math.round(p)}% · about ${left} s left`; for (const t of $$('.jobTitle')) t.textContent = ok ? 'Copied 3 items' : 'Copying 3 items'; for (const r of $$('.jring')) r.style.strokeDasharray = `${p} ${100 - p}`; for (const s of $$('.load.job')) s.classList.toggle('ok', !!ok); }
function copy() { clearInterval(jb); let p = 0; st.job = true; paintJob(0); show(); jb = setInterval(() => { p = Math.min(100, p + 3 + Math.random() * 5); paintJob(p); if (p >= 100) { clearInterval(jb); st.job = false; paintJob(100, true); notice('Copied 3 items', 'Done'); } }, 260); }
const buds = () => notice('Earbuds', 'Connected', 'buds', 'var(--blue)');

/* Wallpaper: a skerry at sunset, drawn by the graphics card. The water ripples with the music, and near things move more than far ones as the pointer goes by. */
/* Three colours (glow, middle of the sky, top of the sky), then the mood: stars, lighthouse beam, glow, fog, how light the sky and sea are. */
const MOOD = [1, 1, .75, 0, 0];
const papers = { Ember: ['#ff7a3d', '#d23a8c', '#2a3bd0'], Night: ['#b8c8ee', '#1c3566', '#04081a', [1.6, 2.6, .28, 0, 0]], Mist: ['#dfe5ea', '#8796a6', '#334252', [0, .5, .45, .62, .45]], Noon: ['#fff8e6', '#6fb3ec', '#1f62c4', [0, 0, .9, 0, 1]], Reef: ['#3de0c0', '#1b7fd6', '#2a1c7a'], Dusk: ['#ffc37a', '#8f4ad0', '#14224f'], Graphite: ['#b9bcc6', '#4e525e', '#121318'] };
const look = { x: 0, y: 0, tx: 0, ty: 0 };
const wall = $('#wall'), skins = $$('.skin'), gl = wall.getContext('webgl', { antialias: false, preserveDrawingBuffer: true }); let uni, pal = papers.Ember, phase = 0, energy = 0, wallF = 0, seen = new Set();
const rgb = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255);
if (gl) {
  const sh = (t, s) => { const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o)); return o; }, pr = gl.createProgram();
  gl.attachShader(pr, sh(gl.VERTEX_SHADER, 'attribute vec2 a;void main(){gl_Position=vec4(a,0.,1.);}'));
  gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, `precision highp float;uniform vec2 R,M;uniform float t,e;uniform vec3 A,B,C;uniform vec4 D;uniform float L;
float h(vec2 p){p=fract(p*vec2(.1031,.1030));p+=dot(p,p.yx+33.33);return fract((p.x+p.y)*p.x*37.);}
float n(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y);}
float fb(vec2 p){float v=0.,a=.5;for(int i=0;i<4;i++){v+=a*n(p);p=p*2.03+7.1;a*=.5;}return v;}
const vec2 S=vec2(.092,.15);
vec3 sky(vec2 p,float moon){float y=max(p.y,0.);
vec3 c=mix(A*1.04+.05,mix(A,B,.75),smoothstep(0.,.17,y));c=mix(c,B*mix(.72,1.,L),smoothstep(.1,.3,y));c=mix(c,C*mix(.42,1.,L),smoothstep(.2,.64,y));
float d=length(p-S),k=fb(vec2(p.x*1.3+t*.014,y*8.5+1.3)),k2=fb(vec2(p.x*2.6-t*.01,y*17.+5.));
vec3 lit=mix(A*1.15+.16,B*.95+.04,smoothstep(.04,.42,y));
c=mix(c,lit,smoothstep(.46,.78,k)*smoothstep(.02,.1,y)*(1.-smoothstep(.22,.6,y))*.75);c=mix(c,c*.62,smoothstep(.52,.82,k2)*smoothstep(.05,.2,y)*.5);
c+=(A*.8+.1)*exp(-d*7.)*D.z;c=mix(c,A*.25+.8,smoothstep(.058,.0555,d)*moon);
vec2 sg=p*46.;float st=h(floor(sg));vec2 so=fract(sg)-.5-.5*(vec2(h(floor(sg)+3.1),h(floor(sg)+8.7))-.5);c+=step(.9,st)*smoothstep(.07,.0,length(so))*smoothstep(.24,.5,y)*(.45+.35*sin(t*1.4+st*900.))*D.x;return c;}
float hill(float x,float f,float s,float a){return a*(fb(vec2(x*f+s,s))-.18);}
float rock(float x){float b=smoothstep(.3,.02,abs(x))*.062+smoothstep(.12,.0,abs(x-.06))*.035;return b*(.72+.6*fb(vec2(x*13.,3.)))-.004;}
void main(){vec2 u=gl_FragCoord.xy/R;float H=.4;vec2 p=vec2((u.x-.5)*R.x/R.y,u.y-H)*vec2(1.,1.);p.y+=M.y*.012;vec2 q=p+vec2(M.x*.012,0.);float dp=0.;bool sea=p.y<0.;
if(sea){dp=-p.y;float z=.055/(dp+.014),w=fb(vec2((p.x+M.x*.03)*z*5.,z*13.+t*.5))-.48;q=vec2(p.x+M.x*.012+w*dp*(.55+e*.5),dp*1.02+w*dp*(.5+e*.5));}
vec3 c=sky(q,sea?0.:1.);float hx=q.x+M.x*.02;
vec3 haze=mix(A,B,.6);c=mix(c,mix(C*.35+B*.22,haze,.42),smoothstep(.0,.004,hill(hx,1.7,2.3,.16)-q.y));c=mix(c,mix(C*.22+B*.1,haze,.14),smoothstep(.0,.004,hill(hx+M.x*.02,2.6,7.7,.1)-q.y));
if(sea){c*=mix(.86,mix(.34,.78,L),smoothstep(0.,.36,dp));c=mix(c,C*.22,smoothstep(.05,.44,dp)*.6*(1.-L));float z=.055/(dp+.014),g=n(vec2((p.x)*z*34.,z*60.+t*1.7))*n(vec2(p.x*z*21.-t*.6,z*38.));
float col=exp(-abs(p.x+M.x*.012-S.x)*(9.-dp*13.));c+=(A*.8+.25)*smoothstep(.42,.7,g)*col*(1.1+e);}
// the skerry, its lighthouse and their reflection
vec2 r=p+vec2(M.x*.045+.1,0.);float ry=r.y;if(sea){float z=.055/(dp+.014),w=n(vec2(r.x*z*9.,z*24.+t*.8))-.5;r.x+=w*dp*.22;ry=dp*1.02;}
float f=1.;if(sea)f=1.-smoothstep(.02,.16,dp);float base=rock(0.06);vec2 l=vec2(r.x-.065,ry-base+.012);
float tw=.0135-l.y*.045;float m=step(0.,l.y)*step(l.y,.135)*smoothstep(tw+.0018,tw-.0006,abs(l.x));float band=step(.5,fract(l.y*14.8));
vec3 ro=C*.1+B*.05;float shade=smoothstep(-.016,.016,l.x);vec3 tc=mix(mix(vec3(.93,.9,.9),vec3(.82,.16,.17),band)*mix(.32,.95,shade),haze,.16);
vec3 o=c;o=mix(o,tc,m);o=mix(o,ro,step(.133,l.y)*step(l.y,.138)*step(abs(l.x),.0125));float lamp=step(.138,l.y)*step(l.y,.152)*step(abs(l.x),.0062);o=mix(o,vec3(1.,.93,.7),lamp);o=mix(o,ro,step(.152,l.y)*step(abs(l.x),(.166-l.y)*.75));
vec2 hs=vec2(r.x+.035,ry-rock(-.035)+.006);o=mix(o,mix(vec3(.6,.1,.12),ro,.35),step(abs(hs.x),.022)*step(0.,hs.y)*step(hs.y,.022));o=mix(o,ro,step(abs(hs.x),(.04-hs.y)*1.45)*step(.022,hs.y));o=mix(o,vec3(1.,.84,.5),step(abs(hs.x-.006),.0042)*step(.006,hs.y)*step(hs.y,.0145));
float rk=smoothstep(-.0012,.0016,rock(r.x)-ry);vec3 rc=ro+(A*.5)*smoothstep(.35,.9,fb(r*vec2(60.,120.)))*smoothstep(-.25,.2,r.x)*.55;o=mix(o,rc,rk);
c=mix(c,mix(o,c*.5,sea?.35:0.),f);
if(!sea){vec2 b=vec2(r.x-.065,p.y-base-.133);float an=t*.42,sw=cos(an);float di=abs(b.x)+.001,beam=exp(-abs(b.y-b.x*.06)/(.004+di*.085))*exp(-di*1.5)*max(0.,sign(b.x)*sw);c+=vec3(1.,.9,.66)*beam*.34*abs(sw)*D.y;c+=vec3(1.,.86,.55)*exp(-length(b)*46.)*(.5+.4*abs(sin(an)))*min(D.y,1.6);}
c=mix(c,mix(A,B,.45)*.92,D.w*(1.-.55*smoothstep(0.,.45,abs(p.y))));c*=mix(1.,mix(.8,1.,L),smoothstep(.55,1.,u.y));c*=1.-.34*(1.-.6*L)*smoothstep(.35,1.05,length((u-vec2(.5,.48))*vec2(1.05,1.)));
c+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-.5)/70.;gl_FragColor=vec4(c,1.);}`));
  gl.linkProgram(pr); gl.useProgram(pr); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.bindAttribLocation(pr, 0, 'a'); gl.vertexAttribPointer(gl.getAttribLocation(pr, 'a'), 2, gl.FLOAT, false, 0, 0); uni = n => gl.getUniformLocation(pr, n);
  const fit = () => { const k = Math.min(devicePixelRatio || 1, 1.5, 1500 / desk.clientWidth); wall.width = desk.clientWidth * k; wall.height = desk.clientHeight * k; gl.viewport(0, 0, wall.width, wall.height); gl.uniform2f(uni('R'), wall.width, wall.height); paint(); if (!fit.did) { fit.did = true; minis(); } }; new ResizeObserver(fit).observe(desk);
}
function paint() { if (!gl) return; gl.uniform1f(uni('t'), phase + 6); gl.uniform1f(uni('e'), energy); gl.uniform2f(uni('M'), look.x, look.y); ['A', 'B', 'C'].forEach((n, i) => gl.uniform3fv(uni(n), rgb(pal[i]))); const md = pal[3] || MOOD; gl.uniform4f(uni('D'), md[0], md[1], md[2], md[3]); gl.uniform1f(uni('L'), md[4]); gl.drawArrays(gl.TRIANGLES, 0, 3); for (const s of skins) if (seen.has(s)) { const g = s.classList.contains('glow'), w = g ? 96 : 960, h = g ? 54 : 520; if (s.width !== w) { s.width = w; s.height = h; } s.getContext('2d').drawImage(wall, 0, 0, w, h); } }
let wl = 0; function wallLoop(now) { if (now - wl > 32) { const dt = Math.min(.1, (now - wl) / 1000); wl = now; energy += ((snd.on ? snd.level : 0) * 1.8 - energy) * .12; phase += dt * (.9 + energy * 1.6); look.x += (look.tx - look.x) * .06; look.y += (look.ty - look.y) * .06; paint(); } wallF = seen.size && !calm.matches && !document.hidden ? requestAnimationFrame(wallLoop) : 0; }
function paintOn() { if (!wallF && seen.size && !calm.matches) wallF = requestAnimationFrame(wallLoop); else if (calm.matches) paint(); }
const see = new IntersectionObserver(l => { for (const x of l) x.isIntersecting ? seen.add(x.target) : seen.delete(x.target); paintOn(); }); for (const c of [wall, ...skins]) see.observe(c); document.addEventListener('visibilitychange', paintOn);
function paper(n) { pal = papers[n]; pal.slice(0, 3).forEach((c, i) => document.documentElement.style.setProperty('--c' + (i + 1), c)); for (const b of $$('.walls button')) b.setAttribute('aria-pressed', b.title === n); paint(); }

/* The desktop. Every window works: move it, snap it to an edge, fill the screen, fold it into the taskbar.
   GSAP does the moving because a window must be able to change its mind halfway. Without it, or with reduced motion, things just appear. */
const G = window.gsap, moves = () => G && !calm.matches && !document.hidden;
const go = (e, to, done) => { if (moves()) G.to(e, { overwrite: 'auto', ...to, onComplete: done }); else if (G) { G.killTweensOf(e); G.set(e, { ...to, duration: 0, delay: 0, stagger: 0 }); done?.(); } else { for (const k of ['left', 'top', 'width', 'height']) if (k in to) e.style[k] = to[k] + 'px'; done?.(); } };
const img = (n, c = '') => `<img src="img/icons/${n}.svg" alt="" class="${c}" draggable="false">`;
const esc = t => t.replace(/[&<>]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;' }[c]));

/* Two small files for the editor, coloured by a tiny highlighter */
const code = {
  'tides.test.ts': `import { expect, test } from 'vitest';
import { daysIn } from './tides';

test('common years', () => {
  expect(daysIn(2027)).toBe(365);
});

+test('leap years', () => {
+  expect(daysIn(2028)).toBe(366);
+  expect(daysIn(2100)).toBe(365);
+});`,
  'tides.ts': `// Tide tables need to know how long a year is.
export const isLeap = (y: number) =>
  y % 4 === 0 && (y % 100 !== 0 || y % 400 === 0);

export const daysIn = (y: number) =>
  isLeap(y) ? 366 : 365;`
};
const paintCode = t => t.split('\n').map(l => { const add = l[0] === '+', s = esc(add ? l.slice(1) : l).replace(/(\/\/.*$)|('[^']*')|\b(import|from|export|const|number)\b|\b(\d+)\b|\b([a-zA-Z]+)(?=\()/g, (m, c, s, k, n, f) => `<i class="${c ? 'c' : s ? 's' : k ? 'k' : n ? 'n' : 'f'}">${m}</i>`); return `<li${add ? ' class="add"' : ''}><span>${s || ' '}</span></li>`; }).join('');

const eq = '<span class="eq"><i></i><i></i><i></i></span>', bar = (a, b, c) => `<button data-do="prev" aria-label="Previous tune">${ic('prev')}</button><button data-do="play" class="play" aria-label="Play">${ic('play')}</button><button data-do="next" aria-label="Next tune">${ic('next')}</button>`;
const apps = {
  files: { t: 'File Explorer', i: 'explorer', s: [600, 350, .3, .2], html: `<div class="fx"><nav aria-label="Folders"></nav><div><p class="path"></p><div class="grid"></div><div class="bar"><span class="grow cut"></span><button data-f="open">Open</button><button data-f="shelf">Put on the shelf</button></div></div></div>` },
  web: { t: 'Microsoft Edge', i: 'edge', tab: 'Ferry times', s: [560, 420, .36, .1], html: `<div class="edge"><div class="addr"><span class="nav3">${ic('back')}${ic('repeat')}</span><span class="url">${ic('lock')}ferry.example/times</span></div><div class="site"><div class="pic"><b>Harbour to the north island</b></div><div class="next"><p>Next boat</p><b id="boat"></b><span id="boatIn"></span></div><ul id="boats"></ul><button data-do="download">Download the timetable</button></div></div>` },
  music: { t: 'Spotify', i: 'spotify', s: [400, 352, 0, .7], html: `<div class="sp"><div class="top"><i class="cover"></i><div><p>Playlist</p><b>Harbour nights</b><span>Skerry, 3 songs</span></div></div><ol></ol><div class="now"><i class="cover"></i><span class="grow"><b class="song cut">Low tide</b><em>Skerry</em></span><div class="keys">${bar()}</div><div class="prog"><i></i></div></div></div>` },
  code: { t: 'Visual Studio Code', i: 'vscode', s: [620, 400, .42, .3], html: `<div class="vs"><div class="side3" aria-hidden="true">${ic('copy')}${ic('find')}${ic('branch')}${ic('play')}</div><div class="ed"><div class="tabs3" role="group" aria-label="Open files"></div><ol class="src" tabindex="0" aria-label="Code"></ol></div><p class="stat"><span>${ic('branch')}main</span><span class="res"></span><span class="grow"></span><span>TypeScript</span></p></div>` },
  term: { t: 'Claude Code', i: 'claude', s: [480, 384, 1, .32], html: `<div class="cc"><div class="hello">${img('claude-code')}<p><b>Claude Code</b><span>~\\code\\tide-tables</span></p></div><p class="me">add a test for leap years</p><div class="log" aria-live="off"></div><div class="foot3"><button data-do="ask">Let Claude ask</button><small>Sample session</small></div></div>` },
  photos: { t: 'Photos', i: 'photos', tab: 'harbour.png', s: [540, 400, .5, .16], html: `<div class="ph"><div class="view"></div><div class="bar"><span class="grow cut" id="phNote">harbour.png, 2400 × 1600</span><button id="phSmall">Make a small JPG</button><button id="phShelf">Put on the shelf</button></div></div>` },
  set: { t: 'Settings', i: 'settings', s: [520, 372, .44, .2], html: `<div class="set"><h2>Personalisation</h2><p>Wallpaper</p><div class="walls"></div><div class="rowset"><span><b>Island</b><em>How it sits at the top edge</em></span><div class="two" data-set="float"><button>Notch</button><button>Floating</button></div></div><div class="rowset"><span><b>Volume keys</b><em>Watch the island when you press one</em></span><div class="two"><button data-do="quiet">Quieter</button><button data-do="loud">Louder</button></div></div></div>` }
};
const TB = 48; let zTop = 10;
const snapBox = m => { const W = desk.clientWidth, H = desk.clientHeight - TB; return m === 'max' ? { left: 0, top: 0, width: W, height: H } : { left: m === 'left' ? 0 : W / 2, top: 0, width: W / 2, height: H }; };
const px = e => ({ left: e.offsetLeft, top: e.offsetTop, width: e.offsetWidth, height: e.offsetHeight });

/* Where a window opens: composed for a wide screen, side by side in a narrow one, full width on a phone. */
function home(k) {
  const W = desk.clientWidth, H = desk.clientHeight, top = W < 1200 && !phone.matches && (k === 'music' || k === 'term') ? 92 : 50, free = H - TB - top - 14, p = phone.matches, wide = W >= 1000, [sw, sh, fx, fy] = apps[k].s; let w = Math.min(sw, W - 28), h = Math.min(sh, free), x = (W - w) * fx, y = top + (free - h) * fy; const snug = W < 1200 && W >= 700, mus = snug ? Math.min(400, Math.round((W - 130) * .47)) : wide ? 400 : Math.min(440, W - 122);
  if (p) return { left: 10, top: top + (free - h) * (k === 'music' ? 1 : .5), width: W - 20, height: h };
  if (k === 'music') { w = mus; x = snug || !wide ? 108 : W * .105; y = top + (free - h) * (wide ? .62 : .5); }
  else if (k === 'term') { if (!wide || snug) { w = snug ? Math.min(480, W - 130 - mus) : mus; y = top + (free - h) * .5; } x = W - w - (wide ? Math.max(26, W * .035) : 12); }
  else x = Math.max(14, Math.min(W - w - 14, x));
  return { left: Math.round(x), top: Math.round(y), width: Math.round(w), height: Math.round(h) };
}
const put = (a, box, how = {}) => go(a.el, { ...box, duration: .42, ease: 'power3.out', ...how });
function fitAll() { const W = desk.clientWidth, H = desk.clientHeight - TB; for (const [k, a] of Object.entries(apps)) { if (!a.on) continue; if (!a.moved) a.box = home(k); else { a.box.width = Math.min(a.box.width, W - 20); a.box.height = Math.min(a.box.height, H - 20); a.box.left = Math.max(60 - a.box.width, Math.min(W - 60, a.box.left)); a.box.top = Math.max(0, Math.min(H - 44, a.box.top)); } if (G) G.killTweensOf(a.el, 'left,top,width,height'); for (const [n, v] of Object.entries(a.mode ? snapBox(a.mode) : a.box)) a.el.style[n] = v + 'px'; } }
function setMode(k, m) { const a = apps[k]; a.mode = a.el.dataset.mode = m; a.el.classList.toggle('max', m === 'max'); a.el.classList.toggle('snapped', !!m); $('[data-w=max]', a.el).setAttribute('aria-label', (m === 'max' ? 'Restore ' : 'Maximise ') + a.t); icon($('[data-w=max]', a.el), m === 'max' ? 'rest' : 'max'); put(a, m ? snapBox(m) : a.box); }
/* Folding into the taskbar: the window shrinks towards its own icon, and grows back out of it. */
const toIcon = a => { const r = a.tb.getBoundingClientRect(), s = $('#start').getBoundingClientRect(), t = r.width ? r : s, d = desk.getBoundingClientRect(), b = px(a.el); return { x: t.x + t.width / 2 - d.x - (b.left + b.width / 2), y: t.y + t.height / 2 - d.y - (b.top + b.height / 2) }; };
function openApp(k) {
  const a = apps[k], fresh = !a.on; if (fresh) { a.on = true; a.moved = false; a.mode = a.el.dataset.mode = ''; a.el.classList.remove('max', 'snapped'); a.box = home(k); for (const [n, v] of Object.entries(a.box)) a.el.style[n] = v + 'px'; }
  if (!phone.matches && k !== 'music' && k !== 'term') $('#hint').classList.add('gone'); const was = a.shown; a.shown = true; a.el.hidden = false; a.el.inert = false; front(k); a.show?.();
  if (!was && G) { const f = toIcon(a); if (moves() && !a.leaving) G.set(a.el, fresh ? { x: f.x * .16, y: 34, scale: .9, autoAlpha: 0 } : { ...f, scale: .12, autoAlpha: 0 }); a.leaving = false; go(a.el, { x: 0, y: 0, scale: 1, autoAlpha: 1, duration: fresh ? .46 : .42, ease: 'expo.out' }); }
}
function hideApp(k, close) {
  const a = apps[k]; if (!a.shown) return; a.shown = false; a.leaving = true; a.el.inert = true; if (close) a.on = false; const end = () => { if (!a.shown) { a.el.hidden = true; a.leaving = false; } };
  if (G) go(a.el, close ? { scale: .94, autoAlpha: 0, duration: .16, ease: 'power2.in' } : { ...toIcon(a), scale: .12, autoAlpha: 0, duration: .32, ease: 'power3.in' }, end); else end();
  const next = Object.values(apps).filter(x => x.shown).sort((p, q) => q.el.style.zIndex - p.el.style.zIndex)[0]; if (next) zTop = +next.el.style.zIndex; marks(); if (a.el.contains(document.activeElement)) a.tb.focus({ preventScroll: true });
}
function front(k) { const e = apps[k].el; if (+e.style.zIndex !== zTop) e.style.zIndex = zTop = Math.max(zTop, ...Object.values(apps).map(a => +a.el.style.zIndex || 0)) + 1; marks(); }
function marks() { for (const a of Object.values(apps)) { const top = a.shown && +a.el.style.zIndex === zTop; a.tb.classList.toggle('on', !!a.on); a.tb.classList.toggle('top', !!top); a.el.classList.toggle('back', !top); a.tb.setAttribute('aria-pressed', !!top); } }

const snapEl = $('#snap'); let snapTo = '';
function snap(m) { if (m === snapTo) return; snapTo = m; if (m) { const b = snapBox(m), g = 8; if (!snapEl.classList.contains('on')) Object.assign(snapEl.style, { left: b.left + b.width * .2 + 'px', top: b.top + b.height * .2 + 'px', width: b.width * .6 + 'px', height: b.height * .6 + 'px' }); snapEl.offsetWidth; Object.assign(snapEl.style, { left: b.left + g + 'px', top: b.top + g + 'px', width: b.width - 2 * g + 'px', height: b.height - 2 * g + 'px' }); } snapEl.classList.toggle('on', !!m); }
for (const [k, a] of Object.entries(apps)) {
  const w = a.el = el('div', { className: 'w w-' + k, hidden: true, innerHTML: `<header>${a.tab ? `<span class="tab">${img(a.i)}<b class="cut">${a.tab}</b></span><span></span>` : `${img(a.i)}<span class="cut">${a.t}</span>`}<button data-w="min">${ic('min')}</button><button data-w="max">${ic('max')}</button><button data-w="x">${ic('x')}</button></header><div class="in">${a.html}</div>` }); w.setAttribute('role', 'group'); w.setAttribute('aria-label', a.t + ' window');
  for (const b of $$('[data-w]', w)) { b.setAttribute('aria-label', { min: 'Minimise ', max: 'Maximise ', x: 'Close ' }[b.dataset.w] + a.t); b.onclick = () => b.dataset.w === 'max' ? setMode(k, a.mode === 'max' ? '' : 'max') : hideApp(k, b.dataset.w === 'x'); }
  $('#windows').append(w); w.addEventListener('pointerdown', () => front(k), true); w.addEventListener('focusin', () => a.shown && front(k)); const head = $('header', w); let g;
  head.addEventListener('pointerdown', e => { if (e.target.closest('button') || e.button) return; head.setPointerCapture(e.pointerId); g = { x: e.clientX, y: e.clientY, on: false }; });
  head.addEventListener('pointermove', e => {
    if (!g) return; const d = desk.getBoundingClientRect(), mx = e.clientX - d.x, my = e.clientY - d.y;
    if (!g.on) { if (Math.hypot(e.clientX - g.x, e.clientY - g.y) < 4) return; g.on = true; w.classList.add('moving'); if (G) G.killTweensOf(w, 'left,top,width,height'); const now = px(w); if (a.mode) { const f = (g.x - d.x - now.left) / now.width; a.mode = w.dataset.mode = ''; w.classList.remove('max', 'snapped'); icon($('[data-w=max]', w), 'max'); Object.assign(w.style, { width: a.box.width + 'px', height: a.box.height + 'px' }); g.dx = a.box.width * f; g.dy = g.y - d.y - now.top; } else { g.dx = g.x - d.x - now.left; g.dy = g.y - d.y - now.top; } }
    w.style.left = Math.max(60 - w.offsetWidth, Math.min(desk.clientWidth - 60, mx - g.dx)) + 'px'; w.style.top = Math.max(0, Math.min(desk.clientHeight - TB - 40, my - g.dy)) + 'px'; if (!phone.matches) snap(my < 6 ? 'max' : mx < 10 ? 'left' : mx > desk.clientWidth - 10 ? 'right' : '');
  });
  const up = e => { if (!g) return; const on = g.on; g = null; w.classList.remove('moving'); const m = snapTo; snap(''); if (!on) return; a.moved = true; if (m && e.type === 'pointerup') { a.box = { ...a.box, ...(a.box.width ? { width: w.offsetWidth, height: w.offsetHeight } : {}), top: Math.max(50, a.box.top) }; setMode(k, m); } else a.box = px(w); }; head.addEventListener('pointerup', up); head.addEventListener('pointercancel', up);
  head.ondblclick = e => { if (!e.target.closest('button')) setMode(k, a.mode === 'max' ? '' : 'max'); };
  const tb = a.tb = el('button', { innerHTML: img(a.i), className: 'tb-' + k, onclick: () => { if (a.shown && +w.style.zIndex === zTop) hideApp(k); else openApp(k); if (moves()) G.fromTo($('img', tb), { scale: .78 }, { scale: 1, duration: .5, ease: 'back.out(3)', overwrite: true }); } }); tb.setAttribute('aria-label', a.t); $('#apps').append(tb);
  $('#pins').append(el('button', { innerHTML: img(a.i) + `<span>${a.t.replace('Visual Studio Code', 'VS Code').replace('Microsoft ', '')}</span>`, onclick: () => { menu(false); openApp(k); } })); $('#pins').lastChild.dataset.also = { music: 'music songs', term: 'terminal agent', web: 'browser internet', files: 'folders documents', photos: 'pictures' }[k] || '';
}

/* Start, search and the quick settings */
const pop = (sel, btn, on) => { const e = $(sel); if (on === !e.hidden) return; btn.setAttribute('aria-expanded', on); if (on) { e.hidden = false; if (moves()) G.fromTo(e, { y: 40, opacity: 0 }, { y: 0, opacity: 1, duration: .32, ease: 'expo.out', overwrite: true }); /* opacity, because what is hidden can't take the keyboard */ else if (G) G.set(e, { y: 0, opacity: 1 }); } else { const had = e.contains(document.activeElement); e.hidden = true; if (had) btn.focus({ preventScroll: true }); } };
const menu = (on, find) => { pop('#menu', $('#start'), on); if (on) { $('#find').value = ''; filter(); if (moves()) G.fromTo('#pins button', { y: 14, autoAlpha: 0 }, { y: 0, autoAlpha: 1, duration: .34, stagger: .022, ease: 'power3.out', overwrite: true, delay: .04 }); if (find) $('#find').focus({ preventScroll: true }); } }, fly = on => pop('#fly', $('#trayVol'), on);
$('#start').onclick = () => menu($('#menu').hidden); $('#search').onclick = () => menu($('#menu').hidden, true); $('#trayVol').onclick = () => fly($('#fly').hidden);
function filter() { const q = $('#find').value.trim().toLowerCase(); let n = 0; for (const b of $$('#menu .hit3, #pins button')) { b.hidden = !(b.textContent + ' ' + (b.dataset.also || '')).toLowerCase().includes(q); n += !b.hidden; } $('#none').hidden = !!n; }
$('#find').oninput = filter; $('#find').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); $$('#pins button, #menu .hit3').find(b => !b.hidden)?.click(); } };
for (const b of $$('[data-open]')) b.onclick = () => { menu(false); openApp(b.dataset.open); if (b.dataset.open === 'code') edit('tides.test.ts'); };
$('#power').onclick = () => { menu(false); boot(true); };
const dim = $('#dim'); let light = 1;
$('#flyLight').oninput = e => { light = e.target.value / 100; e.target.style.setProperty('--p', e.target.value + '%'); dim.style.opacity = (1 - light) * .62; hud('sun', light); };
for (const b of $$('#fly [data-q]')) b.onclick = () => { const on = b.getAttribute('aria-pressed') !== 'true', q = b.dataset.q; b.setAttribute('aria-pressed', on); if (q === 'night') desk.classList.toggle('warm', on); else if (q === 'bt') { if (on) buds(); else notice('Earbuds', 'Disconnected', 'buds', '#a1a1a8'); } else { notice('Wi-Fi', on ? 'Connected' : 'Off', 'wifi', on ? 'var(--blue)' : '#a1a1a8'); icon($('#trayNet'), on ? 'wifi' : 'nowifi'); } };

/* File Explorer */
const docs = { harbour: { n: 'harbour.png', d: 'Picture, 2400 × 1600', open: () => openApp('photos') }, test: { n: 'tides.test.ts', i: 'ts', d: 'TypeScript file', open: () => { openApp('code'); edit('tides.test.ts'); } }, tides: { n: 'tides.ts', i: 'ts', d: 'TypeScript file', open: () => { openApp('code'); edit('tides.ts'); } }, code: { n: 'tide-tables', i: 'folder', d: 'Folder', open: () => folder('tide-tables') }, pics: { n: 'Pictures', i: 'folder', d: 'Folder', open: () => folder('Pictures') }, pdf: { n: 'timetable.pdf', i: 'pdf', d: 'PDF, 8.4 MB', open: () => openApp('web') } };
const folders = { Home: ['code', 'pics', 'harbour'], Pictures: ['harbour'], 'tide-tables': ['test', 'tides'], Downloads: [] }; let here = 'Home', chosen = null;
const thumb = d => d.i ? img(d.i) : `<i class="th"></i>`;
function folder(n) {
  here = n; chosen = null; const f = apps.files.el; $('.fx nav', f).replaceChildren(...Object.keys(folders).map(x => { const b = el('button', { innerHTML: ic({ Home: 'home', Pictures: 'pic', Downloads: 'down' }[x] || 'dir') + `<span>${x}</span>`, onclick: () => folder(x) }); b.setAttribute('aria-pressed', x === n); return b; })); $('.path', f).textContent = n === 'Home' ? 'Home' : 'This PC  ›  ' + n;
  $('.grid', f).replaceChildren(...(folders[n].length ? folders[n].map(k => { const d = docs[k], b = el('button', { innerHTML: thumb(d) + `<span>${d.n}</span>`, onclick: e => { if (chosen === k && e.detail !== 2 || e.detail === 0 && chosen === k) d.open(); else pickFile(k, b); }, ondblclick: () => d.open() }); return b; }) : st.down ? [el('p', { textContent: 'timetable.pdf is on its way.' })] : [el('p', { textContent: 'Nothing here yet.' }), el('button', { className: 'txt', textContent: 'Download a file', onclick: download })])); pickFile(null);
  if (moves() && !f.hidden) G.fromTo($$('.grid>*', f), { y: 8, autoAlpha: 0 }, { y: 0, autoAlpha: 1, duration: .26, stagger: .03, ease: 'power2.out' });
}
function pickFile(k, b) { chosen = k; const f = apps.files.el, d = docs[k]; for (const x of $$('.grid button', f)) x.setAttribute('aria-pressed', x === b); $('.bar .grow', f).textContent = d ? d.d : folders[here].length + (folders[here].length === 1 ? ' item' : ' items'); $('[data-f=open]', f).hidden = !d; $('[data-f=shelf]', f).hidden = k !== 'harbour'; }
$('[data-f=open]').onclick = () => docs[chosen]?.open(); $('[data-f=shelf]').onclick = () => shelve();
function arrived() { if (!folders.Downloads.length) { folders.Downloads.push('pdf'); folders.Home.push('pdf'); } folder(here); const p = $('#pdf'); p.hidden = false; if (moves()) G.fromTo(p, { scale: .4, autoAlpha: 0 }, { scale: 1, autoAlpha: 1, duration: .6, ease: 'back.out(2)' }); }
$('#pdf').onclick = () => { openApp('files'); folder('Downloads'); }; $('#proj').onclick = () => { openApp('files'); folder('tide-tables'); };
$('.ph .view').style.backgroundImage = $('.edge .pic').style.backgroundImage = `url("${photoUrl}")`; document.documentElement.style.setProperty('--photo', `url("${photoUrl}")`);
$('#phShelf').onclick = () => shelve(); $('#phSmall').onclick = async () => { await shrink(); const [a, b] = $$('#sizes b'); $('#phNote').textContent = `${a.textContent} became ${b.textContent}`; };

/* Editor */
let tabOn = 'tides.test.ts';
function edit(n) { tabOn = n; const v = apps.code.el; $('.tabs3', v).replaceChildren(...Object.keys(code).map(f => { const b = el('button', { innerHTML: img('ts') + `<span>${f}</span>`, onclick: () => edit(f) }); b.setAttribute('aria-pressed', f === n); return b; })); $('.src', v).innerHTML = paintCode(code[n]); }

/* Spotify: three tunes, each with its own cover and its own clock */
const lengths = [168, 204, 187]; let pos = 0;
const mmss = s => (s / 60 | 0) + ':' + String(s % 60 | 0).padStart(2, '0');
$('.sp ol').append(...tunes.map(([n], i) => { const b = el('button', { innerHTML: `<em><span>${i + 1}</span>${eq}</em><i class="cover" data-tune="${i}"></i><b class="cut">${n}</b><span>${mmss(lengths[i])}</span>`, onclick: () => { if (snd.tune === i) play(); else { tune(i - snd.tune); } } }); return el('li', {}, b); }));
function paintSong() { document.documentElement.dataset.tune = snd.tune; $$('.sp ol button').forEach((b, i) => { b.classList.toggle('sel', i === snd.tune); b.classList.toggle('play3', i === snd.tune && snd.on); b.setAttribute('aria-label', `${snd.on && i === snd.tune ? 'Pause' : 'Play'} ${tunes[i][0]}`); }); $('.prog i').style.transform = `scaleX(${pos / lengths[snd.tune]})`; }
setInterval(() => { if (!snd.on) return; pos += .5; if (pos >= lengths[snd.tune]) tune(1); $('.prog i').style.transform = `scaleX(${pos / lengths[snd.tune]})`; }, 500);

/* Edge: the next boats, from the clock */
function boats() { const d = new Date(), now = d.getHours() * 60 + d.getMinutes(), all = [370, 490, 700, 905, 1120, 1300], f = m => String(m / 60 | 0).padStart(2, '0') + ':' + String(m % 60).padStart(2, '0'), i = all.findIndex(m => m > now), left = i < 0 ? all[0] + 1440 - now : all[i] - now, at = i < 0 ? 0 : i; $('#boat').textContent = f(all[at]); $('#boatIn').textContent = 'in ' + (left >= 60 ? (left / 60 | 0) + ' h ' : '') + left % 60 + ' min'; $('#boats').replaceChildren(...[1, 2, 3].map(j => el('li', {}, el('b', { textContent: f(all[(at + j) % all.length]) }), el('span', { textContent: j === 2 ? '10 min late' : 'On time', className: j === 2 ? 'late' : '' })))); } boats(); setInterval(boats, 2e4);

/* Wallpapers, with small pictures of themselves */
$('.walls').append(...Object.keys(papers).map(n => { const x = el('button', { title: n, onclick: () => paper(n) }, el('canvas', { width: 168, height: 100 })); x.setAttribute('aria-label', n + ' wallpaper'); return x; }));
function minis() { if (!gl) return; const keep = pal; for (const b of $$('.walls button')) { pal = papers[b.title]; paint(); $('canvas', b).getContext('2d').drawImage(wall, 0, 0, 168, 100); } pal = keep; paint(); }
const style = f => { floating = f; isl.classList.toggle('float', f); $$('[data-set=float] button').forEach((b, i) => b.setAttribute('aria-pressed', f === !!i)); draw(); show(); }; $$('[data-set=float] button').forEach((b, i) => b.onclick = () => style(!!i));
desk.addEventListener('pointermove', e => { const r = desk.getBoundingClientRect(); look.tx = (e.clientX - r.x) / r.width - .5; look.ty = (e.clientY - r.y) / r.height - .5; });
new ResizeObserver(fitAll).observe(desk);

/* Switching on: the taskbar rises, the icons land, the windows open. Restart in the Start menu plays it again. */
function boot(again) {
  const start = () => { for (const k of Object.keys(apps)) if (apps[k].on) { const a = apps[k]; a.on = a.shown = a.leaving = false; a.el.hidden = true; } marks(); openApp('music'); if (desk.clientWidth >= 700) openApp('term'); /* room for both side by side */ if (!moves()) return; const t = G.timeline({ defaults: { ease: 'expo.out' } }); t.fromTo('.taskbar', { y: TB + 6 }, { y: 0, duration: .7 }, 0).fromTo('#start,#search,#apps button', { scale: .4, autoAlpha: 0 }, { scale: 1, autoAlpha: 1, duration: .5, stagger: .035, ease: 'back.out(2)', clearProps: 'transform' }, .18).fromTo('.deskfile:not([hidden])', { y: 16, autoAlpha: 0 }, { y: 0, autoAlpha: 1, duration: .6, stagger: .07, clearProps: 'transform' }, .25); };
  if (!again) return start(); tour.stop(); play(false); if (!moves()) return start(); const b = $('#boot'); b.hidden = false; G.timeline().fromTo(b, { autoAlpha: 0 }, { autoAlpha: 1, duration: .35 }).add(start, '+=1.5').to(b, { autoAlpha: 0, duration: .6, onComplete: () => b.hidden = true }); say('Restarting the desktop');
}

/* Tiles */
$('#sw').append(...[['wifi', 'Wi-Fi', 1], ['bt', 'Bluetooth', 0], ['mic', 'Microphone', 1, 'mic'], ['moon', 'Dark mode', 1], ['cc', 'Live captions', 0], ['cam', 'Screenshot', null]].map(([i, n, on, c]) => { const b = el('button', { innerHTML: `${ic(i)}<span>${n}<em></em></span>` }), up = () => { $('em', b).textContent = on === null ? 'Pick an area' : on ? 'On' : 'Off'; if (on !== null) b.setAttribute('aria-pressed', !!on); }; if (c) b.dataset.c = c; b.onclick = () => { if (on === null) return notice('Screenshot', 'Opens Windows’ own tool', 'cam', '#fff'); on = on ? 0 : 1; up(); notice(n, on ? 'On' : 'Off', i, on ? 'var(--blue)' : '#a1a1a8', 1500); }; up(); return b; }));
const tongues = [['Español', 'es', '¿De dónde sale el ferry?'], ['العربية', 'ar', 'من أين تغادر العبّارة؟'], ['Français', 'fr', 'D’où part le ferry ?'], ['Deutsch', 'de', 'Wo fährt die Fähre ab?'], ['Türkçe', 'tr', 'Feribot nereden kalkıyor?'], ['日本語', 'ja', 'フェリーはどこから出ますか？']];
$('#langs').append(...tongues.map(([n, l], i) => el('button', { textContent: n, lang: l, onclick: () => tongue(i) }))); function tongue(i) { const o = $('#trOut'); o.textContent = tongues[i][2]; o.lang = tongues[i][1]; o.dir = tongues[i][1] === 'ar' ? 'rtl' : 'ltr'; $$('#langs button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); } tongue(0);
const clips = [['text', 'Meet at the pier at five'], ['link', 'github.com/tide-tables'], ['#ff7a3d', '#FF7A3D'], ['text', 'Order number 20418'], ['link', 'ferry.example/times']];
function clip() { const q = $('#clipIn').value.trim().toLowerCase(), f = clips.filter(c => c[1].toLowerCase().includes(q)); $('#clipOut').replaceChildren(...(f.length ? f.slice(0, 4).map(([k, t]) => { const li = el('li', { innerHTML: k[0] === '#' ? `<i style="background:${k}"></i>` : ic(k) }); li.append(el('span', { className: 'cut', textContent: t })); return li; }) : [el('li', { textContent: 'Nothing matches' })])); } $('#clipIn').oninput = clip; clip();
{ const d = new Date(); $('#days').innerHTML = [['cloud', 14], ['rain', 13], ['sun', 15], ['rain', 10], ['cloud', 11]].map(([i, t], k) => { const x = new Date(d); x.setDate(d.getDate() + k + 1); return `<span>${x.toLocaleDateString('en', { weekday: 'short' })}${ic(i)}${t}°</span>`; }).join(''); }
for (const t of $$('.tile')) t.addEventListener('pointermove', e => { const r = t.getBoundingClientRect(); t.style.setProperty('--mx', e.clientX - r.x + 'px'); t.style.setProperty('--my', e.clientY - r.y + 'px'); });

/* Deadlines: sample courses, dates counted from today. The reminder is answered on the island above. */
const dues = [['Lab report 2', 'Chemistry', 1, 23, 59], ['Quiz 3', 'Statistics', 3, 10, 0], ['Essay', 'World history', 5, 23, 59]].map(([t, c, d, h, m]) => { const w = new Date(); w.setDate(w.getDate() + d); w.setHours(h, m, 0, 0); return { t, c, d: false, soon: w - Date.now() < 72 * 36e5, at: (d < 2 ? 'Tomorrow' : w.toLocaleDateString('en', { weekday: 'long' })) + ' ' + w.toLocaleTimeString([], { hour: 'numeric', minute: '2-digit' }) }; });
function paintDue() { const had = $$('#due button').indexOf(document.activeElement); $('#due').replaceChildren(...dues.map(x => { const b = el('button', { onclick: () => { x.d = !x.d; paintDue(); } }, el('span', { className: 'grow' }, el('b', { textContent: x.t }), el('em', { textContent: x.c })), el('em', { className: x.soon ? 'soon' : '', textContent: x.d ? 'Done' : x.at })); b.setAttribute('aria-pressed', x.d); return el('li', {}, b); })); if (had >= 0) $$('#due button')[had].focus({ preventScroll: true }); }
$('#dueTry').onclick = () => { if (st.ask || st.drop) return; tour.stop(); if (dues.every(x => x.d)) { dues.forEach(x => x.d = false); paintDue(); } const x = dues.find(y => !y.d); x.sub = 'Due ' + x.at.replace('Tomorrow', 'tomorrow'); alertFor(x); close(); show(); say(x.t + ', ' + x.sub); }; paintDue();

{ /* Windows' own box beside the island's, until the switch is on */
  const s = $('#scene'), only = $('#only'); let t; const ping = () => { clearTimeout(t); s.classList.remove('msg'); t = setTimeout(() => { s.classList.add('msg'); say(s.classList.contains('only') ? 'Sam: At the pier, on the island' : 'Sam: At the pier, on the island and in Windows’ own box'); }, calm.matches ? 0 : 420); };
  $('#ping').onclick = ping; only.onclick = () => { const on = s.classList.toggle('only'); only.setAttribute('aria-checked', on); if (!s.classList.contains('msg')) ping(); };
}
{ /* The teleprompter: starts after a breath, a click pauses, and it stops at the end */
  const box = $('#roll'), go = $('#rollGo'); let on = false, v = 26, y = 0, f = 0, t0 = 0, wait = 0;
  const label = () => go.textContent = on ? 'Pause' : y > 0 && y < end() ? 'Go on' : 'Roll it', end = () => box.scrollHeight - box.clientHeight;
  const run = now => { const dt = Math.min(.1, (now - t0) / 1000); t0 = now; if ((wait -= dt) < 0) { y = Math.min(end(), y + v * dt); box.scrollTop = y; } if (y >= end()) on = false; f = on ? requestAnimationFrame(run) : 0; label(); };
  go.onclick = () => { on = !on; if (on) { if (box.scrollTop >= end() - 1) box.scrollTop = 0; y = box.scrollTop; wait = y ? 0 : .6; t0 = performance.now(); f ||= requestAnimationFrame(run); } label(); };
  $('#rollSlow').onclick = () => v = Math.max(8, v - 8); $('#rollFast').onclick = () => v = Math.min(90, v + 8);
}
{ /* The colour picker, over the same harbour picture */
  const c = $('#spot'), g = c.getContext('2d', { willReadFrequently: true }), im = new Image(); let p = [300, 90];
  const hexAt = (x, y) => '#' + [...g.getImageData(x, y, 1, 1).data].slice(0, 3).map(n => n.toString(16).padStart(2, '0')).join('').toUpperCase();
  const draw = () => { const [x, y] = p; g.drawImage(im, 0, 0, 480, 320); const h = hexAt(x, y); $('#spotHex').textContent = h; $('#spotDot').style.background = h; const bx = x > 360 ? x - 112 : x + 18, by = y > 150 ? y - 112 : y + 18, cells = [...g.getImageData(Math.max(0, x - 4), Math.max(0, y - 4), 9, 9).data]; g.fillStyle = '#000'; g.beginPath(); g.roundRect(bx - 5, by - 5, 100, 100, 16); g.fill(); for (let i = 0; i < 81; i++) { g.fillStyle = `rgb(${cells.slice(i * 4, i * 4 + 3)})`; g.fillRect(bx + i % 9 * 10, by + (i / 9 | 0) * 10, 10, 10); } g.strokeStyle = '#fff'; g.lineWidth = 2; g.strokeRect(bx + 40, by + 40, 10, 10); };
  const to = (x, y) => { p = [Math.max(4, Math.min(475, x | 0)), Math.max(4, Math.min(255, y | 0))]; draw(); };
  c.onpointermove = e => { const r = c.getBoundingClientRect(); to((e.clientX - r.x) * 480 / r.width, (e.clientY - r.y) * 260 / r.height); };
  c.onclick = e => { c.onpointermove(e); const h = $('#spotHex').textContent; notice(h, 'Picked', 'check', h); };
  c.onkeydown = e => { const d = { ArrowLeft: [-8, 0], ArrowRight: [8, 0], ArrowUp: [0, -8], ArrowDown: [0, 8] }[e.key]; if (d) { e.preventDefault(); to(p[0] + d[0], p[1] + d[1]); say($('#spotHex').textContent); } };
  im.onload = draw; im.src = photoUrl;
}
{ /* Arrange it: the same three moves as in the app. Equal cards, so a swap never makes them jump back and forth. */
  const all = { sky: ['cloud', 'Weather', '12°'], due: ['cap', 'Deadlines', 'Quiz 3'], pray: ['moon', 'Prayer times', 'Asr, 15:20'], pc: ['pc', 'This PC', '23%'], cam: ['cam', 'Mirror', 'Off'], batt: ['batt', 'Battery', '80%'], next: ['clock', 'Up next', 'At 14:00'] };
  const A = $('#arr'), off = $('#arrOff'), board = $('#board'), go = $('#arrGo'), ease = 'cubic-bezier(.2,.8,.2,1)', at = x => [...A.children].indexOf(x); let held = null, edit = true;
  const glide = f => { const was = new Map([...A.children].map(x => [x, x.getBoundingClientRect()])); f(); A.style.setProperty('--n', Math.max(3, A.children.length)); for (const x of A.children) { if (x === held || calm.matches) continue; x.getAnimations().forEach(n => n.cancel()); const a = was.get(x), b = x.getBoundingClientRect(); if (!a) x.animate([{ opacity: 0, scale: .9 }, { opacity: 1, scale: 1 }], { duration: 200, easing: ease }); else if (a.x !== b.x || a.y !== b.y) x.animate([{ translate: `${a.x - b.x}px ${a.y - b.y}px` }, { translate: '0 0' }], { duration: 240, easing: ease }); } };
  const moveTo = (x, j) => glide(() => { while (at(x) < j) x.before(x.nextElementSibling); while (at(x) > j) x.after(x.previousElementSibling); }); // the neighbours move: taking the held card out of the page would end the drag
  const hint = () => { $('#arrHint').textContent = !edit ? 'Press the pencil to change it again.' : board.classList.contains('bin') ? 'Let go to take it off the page' : !A.children.length ? 'Nothing here. Add one from below.' : off.children.length ? 'Drag to move. Click one below to add it.' : 'Drag to move. Everything is on the page.'; };
  const chips = () => { off.replaceChildren(...Object.keys(all).filter(k => !$(`[data-w=${k}]`, A)).map(k => { const b = el('button', { innerHTML: ic('plus') + all[k][1], onclick: () => { const c = card(k); glide(() => A.append(c)); chips(); $('.grab', c).focus({ preventScroll: true }); say(`${all[k][1]} added`); } }); b.setAttribute('aria-label', 'Add ' + all[k][1]); return b; })); hint(); };
  const remove = x => { const n = x.nextElementSibling || x.previousElementSibling; glide(() => x.remove()); chips(); (n ? $('.grab', n) : off.firstChild).focus({ preventScroll: true }); say(`${all[x.dataset.w][1]} taken off`); };
  function card(k) {
    const [i, n, v] = all[k], x = el('li'), g = el('button', { className: 'grab', innerHTML: `${ic(i)}<em>${n}</em><b>${v}</b>` }), c = el('button', { className: 'off', innerHTML: ic('x'), onclick: () => remove(x) }); let d = null;
    x.dataset.w = k; g.setAttribute('aria-label', n + '. The arrow keys move it, Delete takes it off'); c.setAttribute('aria-label', 'Take off ' + n);
    const place = e => { const r = A.getBoundingClientRect(), w = x.offsetWidth, h = x.offsetHeight, l = e.clientX - d.ox, t = e.clientY - d.oy, put = () => x.style.translate = `${l - r.x - x.offsetLeft}px ${t - r.y - x.offsetTop}px`; put(); const cx = l - r.x + w / 2, cy = t - r.y + h / 2, j = [...A.children].findIndex(o => o !== x && cx > o.offsetLeft && cx < o.offsetLeft + o.offsetWidth && cy > o.offsetTop - 30 && cy < o.offsetTop + o.offsetHeight + 30); if (j >= 0) { moveTo(x, j); put(); } board.classList.toggle('bin', cy > A.offsetHeight + 30); hint(); };
    const end = drop => { if (!d) return; const moved = d.on, bin = drop && board.classList.contains('bin'), from = x.style.translate; d = held = null; board.classList.remove('bin'); x.classList.remove('held'); x.style.translate = ''; if (!moved) return; if (bin) return remove(x); if (!calm.matches) x.animate([{ translate: from }, { translate: '0 0' }], { duration: 220, easing: ease }); hint(); };
    g.onpointerdown = e => { if (!edit || e.button) return; const r = x.getBoundingClientRect(); d = { x: e.clientX, y: e.clientY, ox: e.clientX - r.x, oy: e.clientY - r.y }; g.setPointerCapture(e.pointerId); };
    g.onpointermove = e => { if (!d) return; if (!d.on) { if (Math.hypot(e.clientX - d.x, e.clientY - d.y) < 5) return; d.on = true; held = x; x.getAnimations().forEach(n => n.cancel()); x.classList.add('held'); } place(e); };
    g.onpointerup = () => end(true); g.onpointercancel = g.onlostpointercapture = () => end(false);
    g.onkeydown = e => { if (!edit) return; const s = { ArrowLeft: -1, ArrowUp: -1, ArrowRight: 1, ArrowDown: 1 }[e.key]; if (s) { e.preventDefault(); const j = at(x) + s; if (j < 0 || j >= A.children.length) return; moveTo(x, j); say(`${n}, ${j + 1} of ${A.children.length}`); } else if (e.key === 'Delete') { e.preventDefault(); remove(x); } };
    x.append(g, c); return x;
  }
  go.onclick = () => { edit = !edit; board.classList.toggle('edit', edit); go.innerHTML = edit ? 'Done' : ic('pencil') + 'Edit'; $$('.grab', A).forEach(g => g.tabIndex = edit ? 0 : -1); hint(); };
  A.append(...['sky', 'due', 'pray', 'pc'].map(card)); A.style.setProperty('--n', 4); chips();
}
{ /* Make it yours */
  const m = $('#mini'), set = (list, i) => [...list.children].forEach((b, j) => b.setAttribute('aria-pressed', i === j));
  const hues = [['Blue', '#0a84ff'], ['Purple', '#bf5af2'], ['Pink', '#ff375f'], ['Orange', '#ff9f0a'], ['Green', '#30d158']], big = [['Slim', 132, 30], ['Normal', 160, 36], ['Large', 190, 44]];
  const hue = i => { m.style.setProperty('--a', hues[i][1]); set($('#dots'), i); }, size = i => { m.style.width = big[i][1] + 'px'; m.style.height = big[i][2] + 'px'; set($('#sizesOf'), i); };
  $('#dots').append(...hues.map(([n, c], i) => { const b = el('button', { title: n, onclick: () => hue(i) }); b.setAttribute('aria-label', n); b.style.setProperty('--d', c); return b; })); $('#sizesOf').append(...big.map(([n], i) => el('button', { textContent: n, onclick: () => size(i) }))); hue(3); size(1);
}

/* Keys */
const keyFor = e => $(`kbd[data-k="${e.code === 'KeyI' ? 'i' : e.key}"]`);
document.addEventListener('keydown', e => { keyFor(e)?.classList.add('hit'); if (e.key === 'Escape') { if (st.ask) answer('claude'); else close(true); menu(false); fly(false); } if (e.ctrlKey && e.altKey && e.code === 'KeyI') { e.preventDefault(); tour.stop(); st.open ? close(true) : open(null, true); } else if (e.ctrlKey && e.altKey && st.open && /^Digit[1-6]$/.test(e.code)) { e.preventDefault(); pick(tabs[e.code[5] - 1][0]); } });
document.addEventListener('keyup', e => keyFor(e)?.classList.remove('hit')); addEventListener('blur', () => $$('.hit').forEach(k => k.classList.remove('hit')));

/* Out of the way */
const pages = [['Ferry times', 'The next boat leaves at 18:40.'], ['Weather', 'Wind from the west, 6 m/s.'], ['Recipes', 'Fish soup for four.'], ['Maps', 'The path goes round the north side.']], win = $('#win');
const modes = { ghost: 'The island fades and your click lands on the tab under it. To open it, push the pointer against the top edge for a moment, or press Ctrl+Alt+I.', below: 'Windows keeps a strip free at the top, the way it does for the taskbar. A full window starts under the island and loses about 33 pixels of height.' };
$('.wtabs').append(...pages.map(([t], i) => el('button', { textContent: t, onclick: () => tab(i) }))); function tab(i) { $$('.wtabs button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); $('.page h3').textContent = pages[i][0]; $('.page p').textContent = pages[i][1]; } tab(0);
const over = e => { const r = $('.notch').getBoundingClientRect(); win.classList.toggle('over', e.clientX > r.left - 8 && e.clientX < r.right + 8 && e.clientY < r.bottom + 8); }; win.addEventListener('pointermove', over); win.addEventListener('pointerdown', over); win.addEventListener('pointerleave', () => win.classList.remove('over'));
const mode = m => { win.classList.toggle('ghost', m === 'ghost'); win.classList.toggle('below', m === 'below'); $('#modeText').textContent = modes[m]; }; for (const r of $$('[name=m]')) r.onchange = () => mode(r.value); mode('ghost');

/* Pictures of the app */
const pics = [['music', 'Music', 'The glow takes two colours from the cover, and changes slowly with the song', 1280, 456, 'webp'], ['widgets', 'Widgets', 'The weather, what’s due at university, and a mirror that grows to fill the island. Your next meeting fits here too', 1344], ['arrange', 'Arranging', 'Press the pencil, then drag. All your widgets are in view while you do', 1608, 544], ['controls', 'Controls', 'Up to twelve switches of your choice, with your own apps, folders and links below'], ['settings', 'Settings', 'Eleven pages: shape, size, colour, order, notifications, shortcuts and more', 1400, 800], ['notes', 'Notes', 'A notepad that saves by itself, and to-dos that remind you. Type “tomorrow at 5” and the time is set'], ['reminder', 'Reminders', 'Or pick the day and the hour, once or every week'], ['timers', 'Timers', 'Up to six at once, each with its own name. Type “Tea 5 min” or tap a length, and they survive a restart'], ['focus', 'Focus', 'Focus rounds with breaks, next to a stopwatch and an alarm'], ['agents', 'Coding agents', 'Every Claude Code and Codex session, what it is doing and for how long']];
$('#pics').append(...pics.map(([, t], i) => el('button', { textContent: t, onclick: () => pic(i) }))); function pic(i) { const [f, t, d, w = 1280, h = 456, x = 'png'] = pics[i], im = $('#pic'); im.width = w; im.height = h; im.src = `img/${f}.${x}`; im.alt = `The ${t} tab of the app`; $('#picText').textContent = d; $$('#pics button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); if (!calm.matches && im.animate) im.animate([{ transform: 'translateY(-14px) scale(.98)', opacity: .4 }, { transform: 'none', opacity: 1 }], { duration: 320, easing: 'cubic-bezier(.2,.9,.25,1)' }); } pic(0); for (const [f, , , , , x = 'png'] of pics) new Image().src = `img/${f}.${x}`;
/* The thirteen looks: real pictures of the island, with sample songs */
const LOOKS = [['black', 'Black', 'Plain black, the way the notch began. Here with the small visualizer moving under the cover.'], ['glass', 'Glass', 'Frosted glass made from your desktop picture. Light glints across it when it opens and when a message comes.'], ['ink', 'Ink', 'Living black ink that drips, and reaches for your pointer when you come close.'], ['sketch', 'Sketch', 'Black, drawn in pencil. The strokes fan out on the beat.'], ['spark', 'Spark', 'A black suit with a red web, and sparks that crackle on the beat.'], ['suit', 'Suit', 'Red and navy fabric with a raised web.'], ['colony', 'Colony', 'Dark armour with a hanging bat. Bats fly out when it opens, and a thrown blade brings each message.'], ['pixel', 'Pixel', 'A pixel city that follows the time of day. Its windows light up with the music, and a cat sits on the roof.'], ['neon', 'Neon', 'A sign of glass tubes on a dark brick wall. It flickers on when the island opens, and glows with the low notes.'], ['doodle', 'Doodle', 'Ink on white paper. While music plays, the lines are drawn again and again, as in a hand-drawn film.'], ['retro', 'Retro', 'A cream window from an old desktop. Covers are drawn in dots, and the scroll bar shows how far the song is.'], ['window', 'Window', 'A grey desktop window with a blue title bar, square corners and a level meter under the cover.'], ['sticker', 'Sticker', 'Pastel paper with thick outlines. A cat peeks over the cover and nods with the music.']];
$('#lookPick').append(...LOOKS.map(([, t], i) => el('button', { textContent: t, onclick: () => wear(i) })));
function wear(i) { const [f, t, d] = LOOKS[i], im = $('#lookImg'); im.src = `img/looks/${f}.webp`; im.alt = `The island in the ${t} look`; $('#lookText').textContent = d; $$('#lookPick button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); if (!calm.matches && im.animate) im.animate([{ opacity: .35 }, { opacity: 1 }], { duration: 240, easing: 'ease-out' }); }
wear(0); for (const [f] of LOOKS) new Image().src = `img/looks/${f}.webp`;

/* One short show on arrival. It stops the moment you touch anything. */
const tour = { music: false, ids: [], stop(keep) { // keep: the visitor is reaching for the island, so a question on it stays to be answered
    this.ids.forEach(clearTimeout); this.ids = []; if (this.live) { this.live = false; if (st.ask && !keep) { st.ask = false; agent = 'work'; paintA(); } } if (this.music) { this.music = false; show(); } } };
function startTour() { tour.live = true; const at = (ms, f) => tour.ids.push(setTimeout(f, ms)); at(900, () => { tour.music = true; show(); barsOn(); }); at(3600, download); at(9600, buds); at(13000, ask); at(17500, () => answer('claude')); at(21000, () => { tour.music = false; tour.live = false; agent = 'work'; paintA(); show(); }); }
desk.addEventListener('pointerdown', e => tour.stop(isl.contains(e.target)), true);

const acts = { play: () => play(), prev: () => tune(-1), next: () => tune(1), quiet: () => volume(snd.vol - .1), loud: () => volume(snd.vol + .1), timer: () => { if (T.run) { T.left = Math.max(.1, (T.end - Date.now()) / 1000); T.run = false; paintT(); show(); } else startT(); }, t25: () => setT(1500, true), t10: () => setT(10, true), ask, download, copy, buds, shrink };
document.addEventListener('click', e => { const b = e.target.closest('[data-do]'); if (!b) return; tour.stop(isl.contains(b)); if (!isl.contains(b)) st.open = false; acts[b.dataset.do](); });

/* Clock and download */
function clock() { const d = new Date(), t = d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false }); for (const c of $$('.clock')) c.textContent = t; $('#date').textContent = d.toLocaleDateString('en-GB'); $('#day').textContent = d.toLocaleDateString('en', { weekday: 'long' }) + '\n' + d.toLocaleDateString('en-GB', { day: 'numeric', month: 'long' }); $('#week').replaceChildren(...Array.from({ length: 7 }, (_, i) => { const x = new Date(d); x.setDate(d.getDate() + i - 3); return el(i === 3 ? 'b' : 'span', { textContent: x.getDate() }); })); } clock(); setInterval(clock, 5000);
$('#dl').append(...(DOWNLOAD ? [el('a', { className: 'btn', href: DOWNLOAD, textContent: 'Download for Windows' })] : [el('p', { textContent: 'There is no public download yet. Until there is, the desktop at the top of this page is the best way to see how it feels.' })]));

for (const b of $$('.bars')) b.innerHTML = '<i></i>'.repeat(b.classList.contains('wide') ? 24 : 5); barSets = $$('.bars').map(b => [...b.children]);
pick('home'); paintTodos(); paintShelf(); paintT(); paintA(); volUI(); paper('Ember'); style(false); edit(tabOn); folder('Home'); paintSong(); boot(); dock(); show(); settle(); barsOn();
if (!calm.matches && !location.hash && scrollY < 80) startTour();
}
