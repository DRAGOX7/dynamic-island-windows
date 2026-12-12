{
// Put the link to the installer here once there is one. While it is empty, the page says so.
const DOWNLOAD = '';

const $ = (s, r = document) => r.querySelector(s), $$ = (s, r = document) => [...r.querySelectorAll(s)];
const el = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const isl = $('#isl'), desk = $('#desk'), calm = matchMedia('(prefers-reduced-motion:reduce)'), phone = matchMedia('(max-width:640px)');
const say = t => { $('#say').textContent = ''; setTimeout(() => $('#say').textContent = t, 60); };

const paths = {
  home: 'M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z', shelf: 'M3 4h18v5H3zM5 9v11h14V9M10 13h4', notes: 'M5 3h14v11l-6 7H5zM19 14h-6v7', clock: 'M12 8v5l3 2M12 5a8 8 0 1 0 0 16 8 8 0 0 0 0-16zM10 2h4',
  sound: 'M4 9v6h4l5 4V5L8 9zM17 9a4 4 0 0 1 0 6M19.5 6.500a8 8 0 0 1 0 11', mute: 'M4 9v6h4l5 4V5L8 9zM17 9.500l5 5M22 9.500l-5 5', code: 'M9 4c-3 0-3 2-3 4s0 4-3 4c3 0 3 2 3 4s0 4 3 4M15 4c3 0 3 2 3 4s0 4 3 4c-3 0-3 2-3 4s0 4-3 4',
  play: 'M8 5l11 7-11 7z', pause: 'M8 5v14M16 5v14', prev: 'M18 5v14l-9-7zM6 5v14', next: 'M6 5v14l9-7zM18 5v14', x: 'M6 6l12 12M18 6 6 18', check: 'M5 13l4 4L19 7', plus: 'M12 5v14M5 12h14', shield: 'M12 3l8 3v6c0 5-4 8-8 9-4-1-8-4-8-9V6z', repeat: 'M4 12a8 8 0 1 1 3 6M4 20v-5h5',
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
const views = Object.fromEntries($$('.v').map(v => [v.dataset.v, v])), st = { open: false, tab: 'home', drop: false, ask: false, alert: false, flash: '', down: false, view: '' };
function size(v) {
  const m = (isl.classList.contains('dock') ? innerWidth : desk.clientWidth) - 24, p = phone.matches;
  return { idle: [p ? 120 : 150, 34], music: [p ? 170 : 240, 36], timer: [p ? 170 : 220, 36], hud: [Math.min(320, m), 42], down: [Math.min(390, m), 42], notice: [Math.min(400, m), 44], drop: [Math.min(460, m), 130], alert: [Math.min(460, m), 96], ask: [Math.min(540, m), p ? 200 : 186], open: [Math.min(740, m), p ? 412 : 284] }[v];
}
function show() {
  const v = st.drop ? 'drop' : st.ask ? 'ask' : st.open ? 'open' : st.alert ? 'alert' : st.flash || (st.down ? 'down' : T.run || T.left < T.total ? 'timer' : snd.on || tour.music ? 'music' : 'idle'), [w, h] = size(v);
  for (const [k, e] of Object.entries(views)) { const on = k === v; e.classList.toggle('on', on); e.inert = !on; if (on) { e.style.width = w + 'px'; e.style.height = h + 'px'; } }
  isl.dataset.v = v; $('#tap').setAttribute('aria-expanded', st.open); morph(w, h); if (v !== st.view) { st.view = v; barsOn(); }
}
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
isl.addEventListener('pointerenter', e => { if (e.pointerType !== 'mouse') return; tour.stop(true); clearTimeout(hover); if (!st.open && !st.ask && !st.alert) hover = setTimeout(() => isl.matches(':hover') && !st.ask && !st.alert && !st.drop && $('#tap').onclick({ detail: 1 }), 260); });
isl.addEventListener('pointerleave', e => { if (e.pointerType !== 'mouse') return; clearTimeout(hover); if (st.open && !document.activeElement?.closest('#isl :is(input,textarea)')) hover = setTimeout(() => close(), 600); });
document.addEventListener('pointerdown', e => { if (st.open && !isl.contains(e.target) && !e.target.closest('[data-do],#photo')) close(); if (!e.target.closest('#menu,#start')) menu(false); if (!e.target.closest('#fly,#trayVol')) fly(false); });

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
  mix(); for (const b of $$('[data-do=play]')) { if (b.dataset.label) b.textContent = on ? 'Pause music' : b.dataset.label; else { icon(b, on ? 'pause' : 'play'); b.setAttribute('aria-label', on ? 'Pause' : 'Play'); } } show(); barsOn(); paintOn();
}
function tune(d) { snd.tune = (snd.tune + d + tunes.length) % tunes.length; for (const e of $$('.song')) e.textContent = tunes[snd.tune][0]; if (!snd.on) play(true); }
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
function volUI() { const p = Math.round(snd.vol * 100); $('#flyVol').value = p; $('#flyVol').style.setProperty('--p', p + '%'); $('#hudBar').style.transform = `scaleX(${snd.vol})`; $('#hudNum').textContent = p; icon($('#trayVol'), p ? 'sound' : 'mute'); vols[0]?.(); }
function volume(v) { snd.vol = Math.max(0, Math.min(1, v)); mix(); volUI(); if (!st.open) flash('hud', 1500); } $('#flyVol').oninput = e => volume(e.target.value / 100);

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
function alertFor(x) { st.alert = x || true; $('#alSub').textContent = x ? 'Reminder' : 'Timer'; $('#alTitle').textContent = x ? x.t : 'Time’s up'; icon($('#alIcon'), x ? 'bell' : 'clock'); $('#again').hidden = !!x; $('#alLater').hidden = $('#alDone').hidden = !x; $('#dismiss').setAttribute('aria-label', x ? 'Leave it on the list' : 'Dismiss'); }
const answered = f => () => { const x = st.alert; st.alert = false; if (x && x.t) { f(x); paintTodos(); } show(); };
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
let agent = 'work', armT; const lines = { work: '<u>●</u> Running <b>npm test</b>', ask: '<b>●</b> Wants to run <b>npm test</b>\n\nWaiting for your answer.', allow: '<u>●</u> Allowed once, from the island\n  leap years     passed\n  spring tides   passed\n<u>●</u> Done', deny: '<s>●</s> Denied, from the island\n\nOkay, I won’t run the tests.', claude: '<b>●</b> Wants to run <b>npm test</b>\n\n  Allow this command? <b>y/n</b>' };
const sess = { work: 'tide-tables is running npm test', ask: 'tide-tables needs you', allow: 'tide-tables finished', deny: 'tide-tables carries on without the tests', claude: 'tide-tables is waiting in its own window' };
function paintA() { for (const t of $$('.term')) t.innerHTML = '&gt; add a test for leap years\n\n<u>●</u> Edited <b>tides.test.ts</b>\n' + lines[agent]; $('.sess').textContent = sess[agent]; $('.sess').classList.toggle('need', agent === 'ask'); }
function ask() { agent = 'ask'; st.ask = true; st.open = false; paintA(); const b = [$('#allow'), $('#deny')]; b.forEach(x => x.disabled = true); clearTimeout(armT); armT = setTimeout(() => b.forEach(x => x.disabled = false), 700); show(); say('Claude wants to run npm test. Choose Allow once or Deny in the island.'); }
function answer(a) { if (!st.ask) return; agent = a; st.ask = false; paintA(); notice('tide-tables', { allow: 'Allowed once', deny: 'Denied', claude: 'Waiting in Claude' }[a], a === 'allow' ? 'check' : a === 'deny' ? 'x' : 'code', a === 'allow' ? 'var(--gr)' : a === 'deny' ? '#ff6b5e' : 'var(--or)'); }
$('#allow').onclick = () => answer('allow'); $('#deny').onclick = () => answer('deny'); $('#later').onclick = () => answer('claude');
let dl; function download() { clearInterval(dl); let mb = 0; st.down = true; $('#downText').textContent = '0 MB'; show(); dl = setInterval(() => { mb += .4 + Math.random() * .5; if (mb < 8.4) $('#downText').textContent = mb.toFixed(1) + ' MB'; else { clearInterval(dl); st.down = false; notice('timetable.pdf', 'Downloaded'); } }, 190); }
const buds = () => notice('Earbuds', 'Connected', 'buds', 'var(--blue)');

/* Wallpaper: drawn by the graphics card, and it moves with the music */
const papers = { Ember: ['#ff7a3d', '#d23a8c', '#2a3bd0'], Reef: ['#3de0c0', '#1b7fd6', '#2a1c7a'], Dusk: ['#ffc37a', '#8f4ad0', '#14224f'], Graphite: ['#b9bcc6', '#4e525e', '#121318'] };
const wall = $('#wall'), skins = $$('.skin'), gl = wall.getContext('webgl', { antialias: false, preserveDrawingBuffer: true }); let uni, pal = papers.Ember, phase = 0, energy = 0, wallF = 0, seen = new Set();
const rgb = h => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16) / 255);
if (gl) {
  const sh = (t, s) => { const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); return o; }, pr = gl.createProgram();
  gl.attachShader(pr, sh(gl.VERTEX_SHADER, 'attribute vec2 a;void main(){gl_Position=vec4(a,0.,1.);}'));
  gl.attachShader(pr, sh(gl.FRAGMENT_SHADER, `precision highp float;uniform vec2 R;uniform float t,e;uniform vec3 A,B,C;
void main(){vec2 u=gl_FragCoord.xy/R,p=(gl_FragCoord.xy*2.-R)/R.y*.72;p.x+=.35;float n=0.;
for(int i=1;i<6;i++){float f=float(i);p+=(.62+e*.12)/f*sin(f*1.25*p.yx+vec2(t*.23+f*1.9,t*.19+f*2.7));n+=sin(p.x+p.y*1.3)/f;}
float a=.5+.5*sin(p.x*1.1+p.y*.7),b=.5+.5*sin(p.y*1.5-p.x*.6+1.2),s=.5+.5*sin(2.6*(p.x+p.y)+n*.8);
vec3 c=mix(C,B,smoothstep(.1,.85,a));c=mix(c,A,smoothstep(.55,1.,b)*.9);c*=.16+1.02*pow(s,1.5);c+=A*pow(s,14.)*.28*(1.+e);c*=mix(1.,.72,smoothstep(.5,1.,u.y));
c+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-.5)/70.;gl_FragColor=vec4(c,1.);}`));
  gl.linkProgram(pr); gl.useProgram(pr); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.bindAttribLocation(pr, 0, 'a'); gl.vertexAttribPointer(gl.getAttribLocation(pr, 'a'), 2, gl.FLOAT, false, 0, 0); uni = n => gl.getUniformLocation(pr, n);
  const fit = () => { const k = Math.min(1, 1100 / desk.clientWidth); wall.width = desk.clientWidth * k; wall.height = desk.clientHeight * k; gl.viewport(0, 0, wall.width, wall.height); gl.uniform2f(uni('R'), wall.width, wall.height); paint(); }; new ResizeObserver(fit).observe(desk);
}
function paint() { if (!gl) return; gl.uniform1f(uni('t'), phase + 6); gl.uniform1f(uni('e'), energy); ['A', 'B', 'C'].forEach((n, i) => gl.uniform3fv(uni(n), rgb(pal[i]))); gl.drawArrays(gl.TRIANGLES, 0, 3); for (const s of skins) if (seen.has(s)) { if (s.width !== 720) { s.width = 720; s.height = 400; } s.getContext('2d').drawImage(wall, 0, 0, 720, 400); } }
let wl = 0; function wallLoop(now) { if (now - wl > 32) { const dt = Math.min(.1, (now - wl) / 1000); wl = now; energy += ((snd.on ? snd.level : 0) * 1.8 - energy) * .12; phase += dt * (.35 + energy * 2.2); paint(); } wallF = seen.size && !calm.matches && !document.hidden ? requestAnimationFrame(wallLoop) : 0; }
function paintOn() { if (!wallF && seen.size && !calm.matches) wallF = requestAnimationFrame(wallLoop); else if (calm.matches) paint(); }
const see = new IntersectionObserver(l => { for (const x of l) x.isIntersecting ? seen.add(x.target) : seen.delete(x.target); paintOn(); }); for (const c of [wall, ...skins]) see.observe(c); document.addEventListener('visibilitychange', paintOn);
function paper(n) { pal = papers[n]; pal.forEach((c, i) => document.documentElement.style.setProperty('--c' + (i + 1), c)); for (const b of $$('.walls button')) b.setAttribute('aria-pressed', b.title === n); paint(); }

/* The desktop: windows you can move, stack, fold and fill */
const logo = { term: '<svg viewBox="0 0 32 32"><rect width="32" height="32" rx="7" fill="#26262c"/><path d="M8 10l6 6-6 6M16 22h8" stroke="#fff" stroke-width="2.600" fill="none" stroke-linecap="round" stroke-linejoin="round"/></svg>', music: '<svg viewBox="0 0 32 32"><rect width="32" height="32" rx="7" fill="#ff5c7a"/><path d="M12 22V9l11-2v12" stroke="#fff" stroke-width="2.400" fill="none"/><circle cx="9.500" cy="22" r="3.200" fill="#fff"/><circle cx="20.500" cy="19.500" r="3.200" fill="#fff"/></svg>', web: '<svg viewBox="0 0 32 32"><circle cx="16" cy="16" r="15" fill="#1d8cff"/><path d="M16 5c-7 7-7 15 0 22 7-7 7-15 0-22zM5 16h22" stroke="#fff" stroke-width="2" fill="none"/></svg>', set: '<svg viewBox="0 0 32 32"><rect width="32" height="32" rx="7" fill="#6b7280"/><path d="M7 11h9M22 11h3M7 21h3M16 21h9" stroke="#fff" stroke-width="2.600" stroke-linecap="round"/><circle cx="19" cy="11" r="3" fill="#fff"/><circle cx="13" cy="21" r="3" fill="#fff"/></svg>' };
const apps = {
  music: { t: 'Music', x: 5, y: 44, w: 36, h: 208, html: '<div class="player"><i class="cover"></i><div><b class="song">Low tide</b><div class="wide bars"></div><div class="keys"><button data-do="prev" aria-label="Previous tune">' + ic('prev') + '</button><button data-do="play" class="play" aria-label="Play">' + ic('play') + '</button><button data-do="next" aria-label="Next tune">' + ic('next') + '</button></div></div></div>' },
  term: { t: 'Claude Code', x: 54, y: 28, w: 40, h: 290, html: '<pre class="term"></pre><br><button class="pill" data-do="ask">Let Claude ask</button>' },
  web: { t: 'Browser', x: 24, y: 24, w: 46, h: 330, html: '<div class="web"><b>Ferry times</b><p>Harbour to the north island</p><table><tr><td>08:10</td><td>On time</td></tr><tr><td>11:40</td><td>On time</td></tr><tr><td>18:40</td><td>Late by 10 min</td></tr></table><button class="pill" data-do="download">Download the timetable</button></div>' },
  set: { t: 'Settings', x: 30, y: 22, w: 38, h: 330, html: '<div class="set"><p>Wallpaper</p><div class="walls"></div><p>Island style</p><div class="two" data-set="float"><button>Notch</button><button>Floating</button></div><p>Volume keys</p><div class="two"><button data-do="quiet">Quieter</button><button data-do="loud">Louder</button></div></div>' }
};
let zTop = 10;
for (const [k, a] of Object.entries(apps)) {
  const w = a.el = el('div', { className: 'w', hidden: true, innerHTML: `<header>${logo[k]}<span>${a.t}</span><button data-w="min">${ic('min')}</button><button data-w="max">${ic('max')}</button><button data-w="x">${ic('x')}</button></header><div>${a.html}</div>` }); w.setAttribute('role', 'group'); w.setAttribute('aria-label', a.t + ' window');
  for (const b of $$('[data-w]', w)) { b.setAttribute('aria-label', { min: 'Minimise ', max: 'Maximise ', x: 'Close ' }[b.dataset.w] + a.t); b.onclick = () => { if (b.dataset.w === 'max') w.classList.toggle('max'); else { w.hidden = true; if (b.dataset.w === 'x') { a.on = false; w.classList.remove('max'); } } marks(); }; }
  $('#windows').append(w); w.addEventListener('pointerdown', () => front(k), true); const bar = $('header', w); let g;
  bar.addEventListener('pointerdown', e => { if (e.target.closest('button') || e.button) return; const r = w.getBoundingClientRect(), d = desk.getBoundingClientRect(); if (w.classList.contains('max')) return; bar.setPointerCapture(e.pointerId); g = { x: e.clientX - r.x + d.x, y: e.clientY - r.y + d.y }; w.classList.add('moving'); });
  bar.addEventListener('pointermove', e => { if (!g) return; w.style.left = Math.max(60 - w.offsetWidth, Math.min(desk.clientWidth - 60, e.clientX - g.x)) + 'px'; w.style.top = Math.max(0, Math.min(desk.clientHeight - 96, e.clientY - g.y)) + 'px'; }); const up = () => { g = null; w.classList.remove('moving'); }; bar.addEventListener('pointerup', up); bar.addEventListener('pointercancel', up); bar.ondblclick = e => { if (!e.target.closest('button')) w.classList.toggle('max'); };
  const tb = el('button', { innerHTML: logo[k], title: a.t, onclick: () => { if (!w.hidden && +w.style.zIndex === zTop) w.hidden = true; else openApp(k); marks(); } }); tb.setAttribute('aria-label', a.t); $('#apps').append(a.tb = tb); $('#menu').append(el('button', { innerHTML: logo[k] + `<span>${a.t}</span>`, onclick: () => { openApp(k); menu(false); } }));
}
function place(a) { const W = desk.clientWidth, p = phone.matches, w = p ? W - 28 : Math.max(330, W * a.w / 100), h = Math.min(a.h, desk.clientHeight - 130); Object.assign(a.el.style, { width: w + 'px', height: h + 'px', left: (p ? 14 : Math.min(W - w - 12, W * a.x / 100)) + 'px', top: Math.min(desk.clientHeight - h - 66, desk.clientHeight * (p ? a.y + 8 : a.y) / 100) + 'px' }); }
function openApp(k) { const a = apps[k]; if (!a.on) { a.on = true; place(a); } a.el.hidden = false; front(k); marks(); }
function front(k) { if (+apps[k].el.style.zIndex !== zTop) apps[k].el.style.zIndex = ++zTop; marks(); }
function marks() { for (const a of Object.values(apps)) { a.tb.classList.toggle('on', !!a.on); a.tb.classList.toggle('top', !!a.on && !a.el.hidden && +a.el.style.zIndex === zTop); } }
const menu = on => { $('#menu').hidden = !on; $('#start').setAttribute('aria-expanded', on); }, fly = on => { $('#fly').hidden = !on; $('#trayVol').setAttribute('aria-expanded', on); }; $('#start').onclick = () => menu($('#menu').hidden); $('#trayVol').onclick = () => fly($('#fly').hidden);
$('.walls').append(...Object.entries(papers).map(([n, [a, b, c]]) => { const x = el('button', { title: n, onclick: () => paper(n) }); x.setAttribute('aria-label', n + ' wallpaper'); x.style.cssText = `--a:${c};--b:${b};--c:${a}`; return x; }));
const style = f => { floating = f; isl.classList.toggle('float', f); $$('[data-set=float] button').forEach((b, i) => b.setAttribute('aria-pressed', f === !!i)); draw(); show(); }; $$('[data-set=float] button').forEach((b, i) => b.onclick = () => style(!!i));

/* Tiles */
$('#sw').append(...[['wifi', 'Wi-Fi', 1], ['bt', 'Bluetooth', 0], ['mic', 'Microphone', 1, 'mic'], ['moon', 'Dark mode', 1], ['cc', 'Live captions', 0], ['cam', 'Screenshot', null]].map(([i, n, on, c]) => { const b = el('button', { innerHTML: `${ic(i)}<span>${n}<em></em></span>` }), up = () => { $('em', b).textContent = on === null ? 'Pick an area' : on ? 'On' : 'Off'; if (on !== null) b.setAttribute('aria-pressed', !!on); }; if (c) b.dataset.c = c; b.onclick = () => { if (on === null) return notice('Screenshot', 'Opens Windows’ own tool', 'cam', '#fff'); on = on ? 0 : 1; up(); notice(n, on ? 'On' : 'Off', i, on ? 'var(--blue)' : '#a1a1a8', 1500); }; up(); return b; }));
const tongues = [['Español', 'es', '¿De dónde sale el ferry?'], ['العربية', 'ar', 'من أين تغادر العبّارة؟'], ['Français', 'fr', 'D’où part le ferry ?'], ['Deutsch', 'de', 'Wo fährt die Fähre ab?'], ['Türkçe', 'tr', 'Feribot nereden kalkıyor?'], ['日本語', 'ja', 'フェリーはどこから出ますか？']];
$('#langs').append(...tongues.map(([n, l], i) => el('button', { textContent: n, lang: l, onclick: () => tongue(i) }))); function tongue(i) { const o = $('#trOut'); o.textContent = tongues[i][2]; o.lang = tongues[i][1]; o.dir = tongues[i][1] === 'ar' ? 'rtl' : 'ltr'; $$('#langs button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); } tongue(0);
const clips = [['text', 'Meet at the pier at five'], ['link', 'github.com/tide-tables'], ['#ff7a3d', '#FF7A3D'], ['text', 'Order number 20418'], ['link', 'ferry.example/times']];
function clip() { const q = $('#clipIn').value.trim().toLowerCase(), f = clips.filter(c => c[1].toLowerCase().includes(q)); $('#clipOut').replaceChildren(...(f.length ? f.slice(0, 4).map(([k, t]) => { const li = el('li', { innerHTML: k[0] === '#' ? `<i style="background:${k}"></i>` : ic(k) }); li.append(el('span', { className: 'cut', textContent: t })); return li; }) : [el('li', { textContent: 'Nothing matches' })])); } $('#clipIn').oninput = clip; clip();
{ const d = new Date(); $('#days').innerHTML = [['cloud', 14], ['rain', 13], ['sun', 15], ['rain', 10], ['cloud', 11]].map(([i, t], k) => { const x = new Date(d); x.setDate(d.getDate() + k + 1); return `<span>${x.toLocaleDateString('en', { weekday: 'short' })}${ic(i)}${t}°</span>`; }).join(''); }
for (const t of $$('.tile')) t.addEventListener('pointermove', e => { const r = t.getBoundingClientRect(); t.style.setProperty('--mx', e.clientX - r.x + 'px'); t.style.setProperty('--my', e.clientY - r.y + 'px'); });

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
const pics = [['widgets', 'Widgets', 'The weather, how busy your PC is, and a mirror that grows to fill the island. Your next meeting fits here too'], ['controls', 'Controls', 'Up to twelve switches of your choice, with your own apps, folders and links below'], ['settings', 'Settings', 'Nine pages: shape, size, colour, order, shortcuts and more'], ['notes', 'Notes', 'A notepad that saves by itself, and to-dos that remind you. Type “tomorrow at 5” and the time is set'], ['reminder', 'Reminders', 'Or pick the day and the hour, once or every week'], ['timers', 'Timers', 'Up to six at once, each with its own name. Type “Tea 5 min” or tap a length, and they survive a restart'], ['focus', 'Focus', 'Focus rounds with breaks, next to a stopwatch and an alarm'], ['agents', 'Coding agents', 'Every Claude Code session, what it is doing and for how long']];
$('#pics').append(...pics.map(([, t], i) => el('button', { textContent: t, onclick: () => pic(i) }))); function pic(i) { const [f, t, d] = pics[i], im = $('#pic'); im.width = f === 'settings' ? 1400 : 1280; im.height = f === 'settings' ? 800 : 456; im.src = `img/${f}.png`; im.alt = `The ${t} tab of the app`; $('#picText').textContent = d; $$('#pics button').forEach((b, j) => b.setAttribute('aria-pressed', i === j)); if (!calm.matches && im.animate) im.animate([{ transform: 'translateY(-14px) scale(.98)', opacity: .4 }, { transform: 'none', opacity: 1 }], { duration: 320, easing: 'cubic-bezier(.2,.9,.25,1)' }); } pic(0); for (const [f] of pics) new Image().src = `img/${f}.png`;

/* One short show on arrival. It stops the moment you touch anything. */
const tour = { music: false, ids: [], stop(keep) { // keep: the visitor is reaching for the island, so a question on it stays to be answered
    this.ids.forEach(clearTimeout); this.ids = []; if (this.live) { this.live = false; if (st.ask && !keep) { st.ask = false; agent = 'work'; paintA(); } } if (this.music) { this.music = false; show(); } } };
function startTour() { tour.live = true; const at = (ms, f) => tour.ids.push(setTimeout(f, ms)); at(900, () => { tour.music = true; show(); barsOn(); }); at(3600, download); at(9600, buds); at(13000, ask); at(17500, () => answer('claude')); at(21000, () => { tour.music = false; tour.live = false; agent = 'work'; paintA(); show(); }); }
desk.addEventListener('pointerdown', e => tour.stop(isl.contains(e.target)), true);

const acts = { play: () => play(), prev: () => tune(-1), next: () => tune(1), quiet: () => volume(snd.vol - .1), loud: () => volume(snd.vol + .1), timer: () => { if (T.run) { T.left = Math.max(.1, (T.end - Date.now()) / 1000); T.run = false; paintT(); show(); } else startT(); }, t25: () => setT(1500, true), t10: () => setT(10, true), ask, download, buds, shrink };
document.addEventListener('click', e => { const b = e.target.closest('[data-do]'); if (!b) return; tour.stop(isl.contains(b)); if (!isl.contains(b)) st.open = false; acts[b.dataset.do](); });

/* Clock and download */
function clock() { const d = new Date(), t = d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit', hour12: false }); for (const c of $$('.clock')) c.textContent = t; $('#date').textContent = d.toLocaleDateString('en-GB'); $('#day').textContent = d.toLocaleDateString('en', { weekday: 'long' }) + '\n' + d.toLocaleDateString('en-GB', { day: 'numeric', month: 'long' }); $('#week').replaceChildren(...Array.from({ length: 7 }, (_, i) => { const x = new Date(d); x.setDate(d.getDate() + i - 3); return el(i === 3 ? 'b' : 'span', { textContent: x.getDate() }); })); } clock(); setInterval(clock, 5000);
$('#dl').append(...(DOWNLOAD ? [el('a', { className: 'btn', href: DOWNLOAD, textContent: 'Download for Windows' })] : [el('p', { textContent: 'There is no public download yet. Until there is, the desktop at the top of this page is the best way to see how it feels.' })]));

for (const b of $$('.bars')) b.innerHTML = '<i></i>'.repeat(b.classList.contains('wide') ? 24 : 5); barSets = $$('.bars').map(b => [...b.children]);
pick('home'); paintTodos(); paintShelf(); paintT(); paintA(); volUI(); paper('Ember'); style(false); openApp('music'); if (!phone.matches) openApp('term'); dock(); show(); settle(); barsOn();
if (!calm.matches && !location.hash && scrollY < 80) startTour();
}
