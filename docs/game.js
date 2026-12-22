(() => {
'use strict';
const $ = s => document.querySelector(s), TAU = Math.PI * 2;
const root = document.documentElement, calm = root.classList.contains('calm');
const clamp = (v, a, b) => Math.max(a, Math.min(b, v)), lerp = (a, b, t) => a + (b - a) * t;
const rnd = (a, b, c = 0) => { const s = Math.sin(a * 127.1 + b * 311.7 + c * 74.7) * 43758.5453; return s - Math.floor(s); };

function fit(cv) {
  const d = Math.min(devicePixelRatio || 1, 2), w = cv.clientWidth, h = cv.clientHeight;
  if (cv.width !== Math.round(w * d) || cv.height !== Math.round(h * d)) { cv.width = Math.round(w * d); cv.height = Math.round(h * d); }
  const g = cv.getContext('2d'); g.setTransform(d, 0, 0, d, 0, 0); return [g, w, h];
}

// ---- The scout, about 2 units tall, y down, centred on the hips ----
function scout(g, x, y, u, rot, t, o = {}) {
  g.save(); g.translate(x, y); g.rotate(rot); g.scale(u, u); g.lineCap = g.lineJoin = 'round';
  const f = o.flail || 0, line = (c, w, ...p) => { g.strokeStyle = c; g.lineWidth = w; g.beginPath(); g.moveTo(p[0], p[1]); for (let i = 2; i < p.length; i += 2) g.lineTo(p[i], p[i + 1]); g.stroke(); };
  const leg = (s, k) => { const a = (o.kick || 0) * .5 + s * .28 + Math.sin(t * (4 + f * 14) + k) * (.12 + f * .7), kx = s * .2 + Math.sin(a) * .42, ky = .3 + Math.cos(a) * .42, b = a - .35 + Math.sin(t * (4 + f * 11) + k * 2) * f * .6, fx = kx + Math.sin(b) * .4, fy = ky + Math.cos(b) * .4;
    line('#6847a3', .22, s * .2, .25, kx, ky, fx, fy); line('#f3eee2', .24, lerp(kx, fx, .6), lerp(ky, fy, .6), fx, fy); line('#a8502c', .32, fx, fy + .06, fx + .17, fy + .1); };
  const arm = (s, k, hold) => { const a = hold ? Math.PI : s * (1.1 + f * .9) + Math.sin(t * (3 + f * 13) + k) * (.15 + f * .8), ex = s * .36 + Math.sin(a) * .4, ey = -.42 + Math.cos(a) * .4, hx = ex + Math.sin(a + s * .3) * .36, hy = ey + Math.cos(a + s * .3) * .36;
    line('#d9c27a', .26, s * .36, -.42, ex, ey); line('#6847a3', .2, ex, ey, hx, hy); g.fillStyle = '#6847a3'; g.beginPath(); g.arc(hx, hy, .14, 0, TAU); g.fill(); };
  arm(-1, 0, false); leg(-1, 0); leg(1, 2.4);
  g.fillStyle = '#4a7389'; g.beginPath(); g.roundRect(-.4, .05, .8, .42, .14); g.fill();
  g.fillStyle = '#e6d08a'; g.beginPath(); g.roundRect(-.42, -.6, .84, .8, .22); g.fill();
  line('#33305c', .2, -.28, -.42, .3, .08);
  g.fillStyle = '#6fb5b1'; g.beginPath(); g.moveTo(-.25, -.6); g.lineTo(.25, -.6); g.lineTo(0, -.34); g.fill();
  arm(1, 1.7, o.hold);
  g.save(); g.translate(.02, -1.12); g.rotate(Math.sin(t * 5) * .04 + f * Math.sin(t * 17) * .25);
  g.fillStyle = '#5b3f96'; g.beginPath(); g.arc(0, 0, .62, 0, TAU); g.fill();
  g.save(); g.clip(); g.fillStyle = '#7c5ab8'; g.beginPath(); g.arc(-.17, -.16, .58, 0, TAU); g.fill(); g.restore();
  g.fillStyle = '#f7e38c'; g.beginPath(); g.ellipse(0, -.53, .3, .24, 0, Math.PI, TAU); g.fill(); g.fillStyle = '#6fb5b1'; g.fillRect(-.33, -.56, .66, .1);
  const wide = f || o.push; for (const s of [-1, 1]) { const ex = .12 + s * .23; g.fillStyle = '#fff3cf'; g.beginPath(); g.ellipse(ex, 0, .17, wide ? .2 : .14, 0, 0, TAU); g.fill(); g.fillStyle = '#120d3d'; g.beginPath(); g.arc(ex + .03, .01, wide ? .07 : .1, 0, TAU); g.fill();
    line('#120d1d', .06, ex - .17, (wide ? -.27 : -.15) + (s > 0 ? -.05 : .03), ex + .17, (wide ? -.27 : -.15) + (s > 0 ? .03 : -.05)); }
  g.fillStyle = '#120d1d'; g.beginPath(); g.ellipse(.12, .27, wide ? .13 : .1, wide ? .14 : .05, 0, 0, TAU); g.fill();
  if (o.dirty) { g.fillStyle = '#5a2d12'; for (const [a, b, r] of [[-.22, .26, .1], [-.1, .36, .07], [.4, .25, .09], [.33, .36, .06]]) { g.beginPath(); g.ellipse(a, b, r * 1.5, r, .5, 0, TAU); g.fill(); } }
  g.restore(); g.restore();
}
function cloud(g, x, y, s) { g.beginPath(); for (const [a, b, r] of [[-1.5, .1, .55], [-.7, -.25, .8], [.3, -.4, .95], [1.2, 0, .7], [0, .2, .8]]) { g.moveTo((a + r) * s + x, b * s + y); g.arc(a * s + x, b * s + y, r * s, 0, TAU); } g.fill(); }
function drop(g, x, y, r, a, l) { g.beginPath(); g.ellipse(x, y, r * l, r, a, 0, TAU); g.fill(); }

// ---- Sound, made on the spot ----
let ac, muted = false;
function noise(dur, freq, vol, wob) {
  if (muted || !ac) return; const n = ac.sampleRate * dur | 0, b = ac.createBuffer(1, n, ac.sampleRate), d = b.getChannelData(0); let ph = 0;
  for (let i = 0; i < n; i++) { const t = i / ac.sampleRate; ph += freq * (1 + .35 * Math.sin(t * wob) + .25 * Math.sin(t * wob * 2.7)) / ac.sampleRate; d[i] = ((ph % 1) * 2 - 1) * (.55 + Math.random() * .45) * Math.min(1, t * 30, (dur - t) * 6); }
  const s = ac.createBufferSource(), f = ac.createBiquadFilter(), v = ac.createGain(); f.type = 'lowpass'; f.frequency.value = 620; v.gain.value = vol; s.buffer = b; s.connect(f).connect(v).connect(ac.destination); s.start();
}
function twang() { if (muted || !ac) return; const o = ac.createOscillator(), v = ac.createGain(), t = ac.currentTime; o.type = 'triangle'; o.frequency.setValueAtTime(520, t); o.frequency.exponentialRampToValueAtTime(130, t + .16); v.gain.setValueAtTime(.16, t); v.gain.exponentialRampToValueAtTime(.001, t + .2); o.connect(v).connect(ac.destination); o.start(); o.stop(t + .21); }

// ---- The swinging game (y is up, 0 is the sea) ----
const top = $('#top'), cv = $('#game'), keys = {};
const P = { x: 0, y: 4, vx: 13, vy: 15, rot: 0 }, cam = { x: 0, y: 8 };
let hook = null, playing = false, T = 0, freeT = 0, hookT = 0, push = 0, rocket = 0, start = 0, best = 0, dirty = false, shown = true, pointer = null, held = false, pops = 0;
let bits = []; const glass = [];
try { best = +localStorage.getItem('grapple-best') || 0; } catch {}
const beach = x => 1.6 * clamp((9 - x) / 10, 0, 1);
function rock(i, j) { const r = rnd(i, j), q = rnd(i, j, 5); return { i, j, x: i * 12 + r * 6, y: 15 + j * 17 + q * 7, s: 1.7 + rnd(i, j, 9) * 2.3 }; }
function near(x, y, fn) { const I = Math.round(x / 12), J = Math.round((y - 18) / 17); for (let j = Math.max(0, J - 2); j <= Math.max(1, J + 2); j++) for (let i = I - 5; i <= I + 5; i++) fn(rock(i, j)); }
function hookTo(r) { hook = { x: r.x, y: r.y - r.s * .55 }; hook.l = Math.hypot(hook.x - P.x, hook.y - P.y); hookT = 0; if (playing) twang(); }
function hookAt(x, y) { let b, d = 1e9; near(x, y, r => { const k = Math.hypot(r.x - x, r.y - y); if (k < d) { d = k; b = r; } }); hookTo(b); }
function unhook() { hook = null; freeT = 0; }
function world(px, py) { const w = cv.clientWidth, h = cv.clientHeight, u = unit(w, h); return [cam.x + (px - w * .5) / u, cam.y - (py - h * .5) / u]; }
const unit = (w, h) => Math.max(h / 27, w / 60);

function auto(dt) {
  if (hook) { if (P.x > hook.x + hook.l * .42 && P.vy > 2 || hookT > 3.6) unhook(); else if (P.y < 6 || hookT > 2) hook.l -= 9 * dt; }
  else if (freeT > .45 && P.vy < 5) { let b, d = 1e9; near(P.x + 11, P.y + 12, r => { const k = Math.hypot(r.x - P.x - 11, r.y - P.y - 11); if (r.x > P.x + 4 && r.y > P.y + 5 && k < d) { d = k; b = r; } }); if (b) hookTo(b); }
  if (P.y > 48) unhook();
}
function step(dt) {
  T += dt; freeT += dt; hookT += dt;
  const pushing = playing && !rocket && (keys.KeyP || keys.push);
  if (pushing) { push += dt; if (push > 1.3) { push = 0; rocket = 3; hook = null; dirty = true; noise(3, 62, .5, 23); } }
  else { if (push > .03 && push < .5 && !rocket) { bits.push({ x: P.x, y: P.y - .4, vx: P.vx * .4, vy: 0, r: .42, life: 9, big: 1 }); noise(.35, 85, .35, 40); } push = 0; }
  if (!playing) auto(dt);
  P.vy -= 24 * dt;
  if (rocket) {
    rocket = Math.max(0, rocket - dt); P.vy = Math.min(46, P.vy + 92 * dt); P.vx += Math.sin(T * 7) * 34 * dt; P.rot += (Math.sin(T * 9) * .9 - P.rot) * 5 * dt;
    for (let k = 0; k < 3; k++) if (bits.length < 520) bits.push({ x: P.x + (Math.random() - .5) * .4, y: P.y - .5, vx: P.vx * .3 + (Math.random() - .5) * 7, vy: P.vy * .2 - 20 - Math.random() * 16, r: .12 + Math.random() * .24, life: 2.4 });
    if (Math.random() < dt * 5) splatPage(); if (Math.random() < dt * 3.5 && glass.length < 14) glass.push({ x: Math.random(), y: Math.random() * .8, r: 14 + Math.random() * 34, t: 0, s: Math.random() * 99 });
  }
  const dir = (keys.KeyD || keys.ArrowRight ? 1 : 0) - (keys.KeyA || keys.ArrowLeft ? 1 : 0);
  if (hook) {
    P.vx += (playing ? dir * 15 : 5) * dt;
    if (playing && (keys.Space || held && hookT > .25)) hook.l -= 17 * dt; else if (keys.ControlLeft) hook.l += 14 * dt;
    hook.l = Math.max(2.4, hook.l);
  } else P.vx += dir * 7 * dt;
  P.x += P.vx * dt; P.y += P.vy * dt;
  if (hook) { const dx = P.x - hook.x, dy = P.y - hook.y, d = Math.hypot(dx, dy) || 1; if (d > hook.l) { const nx = dx / d, ny = dy / d, v = P.vx * nx + P.vy * ny, k = Math.min(d - hook.l, 26 * dt); P.x -= nx * k; P.y -= ny * k; if (v > 0) { P.vx -= nx * v; P.vy -= ny * v; } if (d - hook.l > .3) { P.vx -= nx * 45 * dt; P.vy -= ny * 45 * dt; } } }
  const sp = Math.hypot(P.vx, P.vy), cap = 46; if (sp > cap) { P.vx *= cap / sp; P.vy *= cap / sp; }
  const g = beach(P.x) + 1.1;
  if (P.y < g) { if (P.x < 9) { P.y = g; P.vy = Math.max(0, P.vy); P.vx *= 1 - 5 * dt; } else { if (P.vy < -9) for (let k = 0; k < 16; k++) bits.push({ x: P.x, y: 0, vx: (Math.random() - .5) * 14, vy: 6 + Math.random() * 12, r: .1 + Math.random() * .2, life: 1, wet: 1 }); P.vy += (g - P.y) * 60 * dt; P.vy *= 1 - 5 * dt; P.vx *= 1 - 1.6 * dt; } }
  if (!rocket) P.rot += ((hook ? Math.atan2(hook.x - P.x, hook.y - P.y) * .8 : clamp(P.vx * .02, -.5, .5)) - P.rot) * 7 * dt;
  for (const b of bits) { b.life -= dt; b.vy -= 26 * dt; b.x += b.vx * dt; b.y += b.vy * dt; const f = beach(b.x); if (b.y < f) { if (b.wet || b.x > 9) b.life = 0; else { b.y = f; b.vx = b.vy = 0; } } }
  bits = bits.filter(b => b.life > 0);
  for (const s of glass) s.t += dt; while (glass.length && glass[0].t > 5) glass.shift();
}
function drawRock(g, r, X, Y, u) {
  const pts = [], n = 11; for (let k = 0; k < n; k++) { const a = k / n * TAU, q = .78 + rnd(r.i, r.j, k + 20) * .4; pts.push([X + Math.cos(a) * r.s * q * u * 1.15, Y + Math.sin(a) * r.s * q * u * (Math.sin(a) > 0 ? .95 : .55)]); }
  const path = () => { g.beginPath(); pts.forEach((p, i) => i ? g.lineTo(p[0], p[1]) : g.moveTo(p[0], p[1])); g.closePath(); };
  if (rnd(r.i, r.j, 3) > .45) palm(g, X, Y - r.s * .5 * u, u * (1.3 + rnd(r.i, r.j, 4)), rnd(r.i, r.j, 6) - .5);
  path(); g.fillStyle = '#4a474f'; g.fill(); g.save(); g.clip();
  g.fillStyle = '#6b675f'; g.fillRect(X - r.s * u * 2, Y - r.s * u, r.s * u * 1.8, r.s * u * 3);
  g.fillStyle = '#f0a254'; g.beginPath(); g.ellipse(X, Y - r.s * .72 * u, r.s * 1.5 * u, r.s * .62 * u, 0, 0, TAU); g.fill(); g.restore();
}
function palm(g, x, y, s, lean) {
  g.strokeStyle = '#94664a'; g.lineCap = 'round'; g.lineWidth = s * .2; const tx = x + lean * s * 1.4, ty = y - s * 1.9; g.beginPath(); g.moveTo(x, y + s * .2); g.quadraticCurveTo(x, y - s, tx, ty); g.stroke();
  for (let k = 0; k < 6; k++) { const a = Math.PI + k / 5 * Math.PI + Math.sin(T * 1.6 + x * .01 + k) * .05, ex = tx + Math.cos(a) * s * 1.35, ey = ty + Math.sin(a) * s * .6 + s * .4; g.fillStyle = k % 2 ? '#2f7a4d' : '#235f45'; g.beginPath(); g.moveTo(tx, ty); g.quadraticCurveTo((tx + ex) / 2, Math.min(ty, ey) - s * .55, ex, ey); g.quadraticCurveTo((tx + ex) / 2, Math.min(ty, ey) - s * .1, tx, ty); g.fill(); }
}
function draw() {
  const [g, w, h] = fit(cv), u = unit(w, h), hi = clamp((cam.y - 40) / 160, 0, 1);
  const shake = push ? push * 5 : rocket ? 4 : 0, sx = w * .5 + (Math.random() - .5) * shake, sy = h * .5 + (Math.random() - .5) * shake;
  const X = x => sx + (x - cam.x) * u, Y = y => sy - (y - cam.y) * u;
  const s = g.createLinearGradient(0, 0, 0, h); s.addColorStop(0, mix([110, 226, 240], [36, 24, 92], hi)); s.addColorStop(1, mix([200, 252, 248], [128, 110, 210], hi)); g.fillStyle = s; g.fillRect(0, 0, w, h);
  g.fillStyle = 'rgba(255,255,255,.8)'; const cw = 34; for (let i = Math.floor((cam.x * .3 - 50) / cw); i < (cam.x * .3 + 60) / cw; i++) for (let j = 0; j < 4; j++) { const cx = sx + (i * cw + rnd(i, j, 2) * 20 - cam.x * .3) * u, cy = sy - (12 + j * 22 + rnd(i, j, 7) * 12 - cam.y * .5 - 3) * u; if (cy > -90 && cy < h + 90) cloud(g, cx, cy, u * (1.4 + rnd(i, j, 8) * 1.6)); }
  for (let L = 0; L < 2; L++) { const f = L ? .55 : .35; g.fillStyle = L ? '#7fb9c4' : '#a0dbe0'; for (let i = Math.floor((cam.x * f - 45) / 15); i < (cam.x * f + 45) / 15; i++) { const bx = sx + (i * 15 + rnd(i, L, 31) * 8 - cam.x * f) * u, bh = (5 + rnd(i, L, 32) * (L ? 9 : 16)) * u, by = Y(0) + 4; g.beginPath(); g.moveTo(bx - 7 * u, by); g.lineTo(bx - 3.5 * u, by - bh * .8); g.lineTo(bx - u, by - bh); g.lineTo(bx + 2.5 * u, by - bh * .72); g.lineTo(bx + 7 * u, by); g.fill(); } }
  const sea = Y(0); if (sea < h) { const q = g.createLinearGradient(0, sea, 0, sea + 9 * u); q.addColorStop(0, '#5fdcd8'); q.addColorStop(1, '#1f9fb3'); g.fillStyle = q; g.fillRect(0, sea, w, h - sea); g.strokeStyle = '#fff'; g.lineCap = 'round'; for (let k = 0; k < 5; k++) { g.lineWidth = u * (.3 - k * .04); g.globalAlpha = k ? .55 : 1; g.beginPath(); const yy = sea + k * k * u * .42; for (let x = -20; x <= w + 20; x += 16) { const y = yy + Math.sin((x - sx) / u * .9 + cam.x * .9 + T * 2 + k * 2) * u * .13; if (k && Math.sin((x / u + cam.x) * .55 + k * 4) < .2) g.moveTo(x, y); else g.lineTo(x, y); } g.stroke(); } g.globalAlpha = 1; }
  if (X(12) > 0) { g.fillStyle = '#fbb563'; g.beginPath(); g.moveTo(-9, h + 9); g.lineTo(-9, Y(1.6)); g.lineTo(X(-1), Y(1.6)); g.quadraticCurveTo(X(5), Y(1.3), X(9.6), Y(-.3)); g.lineTo(X(14), h + 9); g.fill(); palm(g, X(-5), Y(1.5), u * 3, .3); palm(g, X(-10), Y(1.5), u * 2.4, -.4); }
  near(cam.x, cam.y, r => { const x = X(r.x), y = Y(r.y); if (x > -160 && x < w + 160 && y > -160 && y < h + 160) drawRock(g, r, x, y, u); });
  if (playing && pointer && !hook && !rocket) { const [a, b] = world(...pointer); let R, d = 1e9; near(a, b, r => { const k = Math.hypot(r.x - a, r.y - b); if (k < d) { d = k; R = r; } }); g.strokeStyle = '#fff'; g.lineWidth = 4; g.setLineDash([9, 9]); g.lineDashOffset = -T * 40; g.beginPath(); g.arc(X(R.x), Y(R.y), R.s * 1.45 * u, 0, TAU); g.stroke(); g.setLineDash([]); }
  for (const b of bits) { g.fillStyle = b.wet ? '#e9ffff' : b.big ? '#5a2d12' : '#6d3816'; if (b.big) { for (let k = 0; k < 3; k++) drop(g, X(b.x), Y(b.y + k * .3 + .15), b.r * u * (1 - k * .28), 0, 1.35); } else drop(g, X(b.x), Y(b.y), b.r * u, Math.atan2(-b.vy, b.vx), b.vx || b.vy ? 2 : 1.6); }
  if (hook) { const k = clamp(hookT / .12, 0, 1), hx = lerp(P.x, hook.x, k), hy = lerp(P.y + 1.1, hook.y, k), sag = Math.max(0, hook.l - Math.hypot(hook.x - P.x, hook.y - P.y)) * .5; for (const [c, l] of [['#4a2c14', .22], ['#b98549', .11]]) { g.strokeStyle = c; g.lineWidth = l * u; g.beginPath(); g.moveTo(X(P.x + Math.sin(P.rot) * 1.1), Y(P.y + Math.cos(P.rot) * 1.1)); g.quadraticCurveTo(X((P.x + hx) / 2), Y((P.y + hy) / 2 - sag), X(hx), Y(hy)); g.stroke(); } g.fillStyle = '#3c4a63'; g.beginPath(); g.arc(X(hx), Y(hy), .3 * u, 0, TAU); g.fill(); }
  scout(g, X(P.x), Y(P.y), u * 1.12, P.rot, T, { hold: !!hook, flail: rocket ? 1 : 0, kick: clamp(-P.vx * .05, -1, 1), dirty, push: push > .1 });
  if (push > .1) { g.fillStyle = '#2a1a4a'; g.fillRect(X(P.x) - 44, Y(P.y + 3.1), 88, 16); g.fillStyle = '#ffd84d'; g.fillRect(X(P.x) - 40, Y(P.y + 3.1) + 4, 80 * clamp(push / 1.3, 0, 1), 8); }
  for (const s of glass) { g.globalAlpha = clamp((5 - s.t) / 1.5, 0, .92); g.fillStyle = '#5a2d12'; const x = s.x * w, y = s.y * h + s.t * 12; for (let k = 0; k < 7; k++) { const a = rnd(s.s, k) * TAU, d = s.r * (.3 + rnd(s.s, k, 2)); g.beginPath(); g.arc(x + Math.cos(a) * d, y + Math.sin(a) * d, s.r * (.25 + rnd(s.s, k, 3) * .45), 0, TAU); g.fill(); } g.beginPath(); g.roundRect(x - s.r * .16, y, s.r * .32, s.r + s.t * 16, s.r * .16); g.fill(); } g.globalAlpha = 1;
}
const mix = (a, b, t) => `rgb(${a.map((v, i) => Math.round(lerp(v, b[i], t)))})`;
function follow(dt) { const w = cv.clientWidth, h = cv.clientHeight, u = unit(w, h), wide = w > 900; const tx = P.x + (playing ? 5 : wide ? -w / u * .16 : 0), ty = Math.max(playing ? 10.5 : wide ? 8.5 : 6, P.y + (playing ? 2 : wide ? 0 : -h / u * .14)), k = 1 - Math.exp(-(rocket ? 9 : 5) * dt); cam.x += (tx - cam.x) * k; cam.y += (ty - cam.y) * k; }

function splatPage() { const box = $('#controls'); if (pops > 46) return; pops++; const s = 50 + Math.random() * 150, e = document.createElementNS('http://www.w3.org/2000/svg', 'svg'); e.setAttribute('viewBox', '0 0 100 100'); e.setAttribute('class', 'splat'); e.setAttribute('aria-hidden', 'true'); let c = ''; for (let k = 0; k < 9; k++) { const a = Math.random() * TAU, d = 12 + Math.random() * 30; c += `<circle cx="${50 + Math.cos(a) * d}" cy="${50 + Math.sin(a) * d}" r="${4 + Math.random() * 14}"/>`; } e.innerHTML = '<circle cx="50" cy="50" r="22"/>' + c; e.style.cssText = `width:${s}px;left:${Math.random() * 96}%;top:${Math.random() < .5 ? Math.random() * 10 - 9 : 84 + Math.random() * 14}%`; box.prepend(e); }

let last = 0, acc = 0;
function frame(now) {
  const dt = Math.min(.05, (now - last) / 1000 || 0); last = now;
  if (shown && !document.hidden) {
    if (!calm || playing) { acc += dt; while (acc > 1 / 120) { step(1 / 120); acc -= 1 / 120; } follow(dt); }
    draw();
    if (playing) { const d = Math.max(0, Math.round(P.x - start)); if (d > best) { best = d; try { localStorage.setItem('grapple-best', best); } catch {} } $('#dist').textContent = d + ' m'; $('#best').textContent = `Best ${best} m, height ${Math.max(0, Math.round(P.y - 1))} m`; }
  }
  if (climbOn) climb(now / 1000);
  requestAnimationFrame(frame);
}
function play() { if (!playing) { playing = true; top.classList.add('playing'); hook = null; rocket = push = 0; bits = []; Object.assign(P, { x: 3, y: 2.7, vx: 0, vy: 0 }); start = 3; cam.x = 8; cam.y = 10.5; pointer = null; } if (!ac) try { ac = new (window.AudioContext || window.webkitAudioContext)(); } catch {} document.activeElement?.blur?.(); }
function stop() { playing = false; held = false; for (const k in keys) keys[k] = 0; top.classList.remove('playing'); unhook(); $('#play').focus({ preventScroll: true }); }
function act(x, y) { if (rocket) return; hook ? unhook() : hookAt(...world(x, y)); }
const at = e => { const r = cv.getBoundingClientRect(); return [e.clientX - r.left, e.clientY - r.top]; };
const mo = $('#motion'); if (root.dataset.reduce === '1') { mo.hidden = false; if (!calm) mo.textContent = 'Turn off animations'; mo.onclick = () => { try { localStorage.setItem('grapple-motion', calm ? 'on' : 'off'); } catch {} location.reload(); }; }
$('#play').onclick = play; $('#stop').onclick = stop;
$('#mute').onclick = e => { muted = !muted; e.target.textContent = 'Sound: ' + (muted ? 'off' : 'on'); };
cv.addEventListener('pointermove', e => { pointer = at(e); });
cv.addEventListener('pointerdown', e => { if (!playing) { if (e.pointerType === 'mouse') { play(); } return; } pointer = at(e); held = true; act(...pointer); });
for (const n of ['pointerup', 'pointercancel']) addEventListener(n, () => { held = false; keys.push = 0; });
$('#push').addEventListener('pointerdown', e => { e.preventDefault(); keys.push = 1; }); $('#push').addEventListener('contextmenu', e => e.preventDefault());
$('#push').addEventListener('keydown', e => { if (e.code === 'Enter' || e.code === 'Space') { keys.push = 1; e.preventDefault(); e.stopPropagation(); } }); $('#push').addEventListener('keyup', () => { keys.push = 0; });
const caps = {}; document.querySelectorAll('.key').forEach(k => { caps[k.dataset.k] = k; });
addEventListener('keydown', e => {
  caps[e.code]?.classList.add('hit'); if (e.ctrlKey && e.code !== 'ControlLeft' || e.metaKey || e.altKey) return;
  if (!playing || !shown) return; const onBtn = e.target.closest?.('button,a');
  if (e.code === 'Escape') return stop(); if (onBtn && e.code === 'Space') return;
  if (['Space', 'ArrowLeft', 'ArrowRight'].includes(e.code)) e.preventDefault();
  if (e.code === 'KeyF' && !e.repeat) act(...(pointer || [cv.clientWidth * .7, cv.clientHeight * .25])); keys[e.code] = 1;
});
addEventListener('keyup', e => { keys[e.code] = 0; caps[e.code]?.classList.remove('hit'); });
addEventListener('blur', () => { for (const k in keys) keys[k] = 0; held = false; });
addEventListener('pointerdown', () => caps.Mouse.classList.add('hit')); addEventListener('pointerup', () => caps.Mouse.classList.remove('hit')); addEventListener('pointercancel', () => caps.Mouse.classList.remove('hit'));

// ---- Scroll-driven rocket ----
const sec = $('#climb'), cc = sec.querySelector('canvas'), says = [...sec.querySelectorAll('.say')]; let climbOn = false;
function climb(t) {
  const r = sec.getBoundingClientRect(), p = calm ? .55 : clamp(-r.top / (r.height - innerHeight), 0, 1), [g, w, h] = fit(cc), u = Math.min(h / 13, w / 9), up = p * p * 26 * h * .2;
  if (calm) t = 1;
  const s = g.createLinearGradient(0, 0, 0, h); s.addColorStop(0, mix([110, 226, 240], [10, 6, 34], p)); s.addColorStop(1, mix([200, 252, 248], [104, 66, 170], p)); g.fillStyle = s; g.fillRect(0, 0, w, h);
  g.fillStyle = '#fff'; for (let k = 0; k < 130; k++) { g.globalAlpha = clamp(p * 2.4 - 1.1, 0, 1) * (.4 + .6 * Math.abs(Math.sin(t * 1.5 + k))); g.beginPath(); g.arc(rnd(k, 1) * w, (rnd(k, 2) * h + up * .05) % h, 1 + rnd(k, 3) * 2, 0, TAU); g.fill(); } g.globalAlpha = 1;
  g.fillStyle = 'rgba(255,255,255,.88)'; for (let k = 0; k < 15; k++) { const y = -k * h * .3 + up * .8 + h * .15; if (y > -200 && y < h + 200) cloud(g, rnd(k, 5) * w, y, u * (.7 + rnd(k, 6))); }
  const gy = h * .86 + up; if (gy < h + 90) { g.fillStyle = '#5fdcd8'; g.fillRect(0, gy - u * .3, w, h); g.fillStyle = '#fbb563'; g.beginPath(); g.ellipse(w * .45, gy + u * 2.4, w * .55, u * 2.7, 0, 0, TAU); g.fill(); g.fillStyle = '#5a2d12'; for (let k = 0; k < 18; k++) { const q = clamp(p * 14 - k * .1, 0, 1); drop(g, w * .45 + (rnd(k, 8) - .5) * w * .5, gy + u * (.15 + rnd(k, 9) * .8), u * .16 * q, 0, 2.6); } }
  const cx = w * (w > 800 ? .36 : .4) + Math.sin(t * 2.3) * u * .35, cy = lerp(h * .7, h * .36, clamp(p * 5, 0, 1)) + Math.sin(t * 3.1) * u * .2, on = p > .02;
  if (on) for (let k = 0; k < 170; k++) { const q = (rnd(k, 11) + t * (1.1 + rnd(k, 12) * .7)) % 1; g.fillStyle = k % 4 ? '#6d3816' : '#8a4b22'; drop(g, cx + (rnd(k, 13) - .5) * u * (.35 + q * 3), cy + u * .7 + q * h * .85, u * (.13 + rnd(k, 14) * .2), Math.PI / 2, 2.1); }
  scout(g, cx, cy, u * 1.35, on ? Math.sin(t * 5) * .45 : Math.sin(t * 40) * .02, t, { flail: on ? 1 : 0, push: true, dirty: true });
  $('#alt').textContent = Math.round(p * ALT); const now = p < .25 ? 0 : p < .66 ? 1 : 2; says.forEach((e, i) => e.classList.toggle('on', i === now));
}
const ALT = 324;

// ---- Lunch ----
let hunger = 50, bite = 0; const holes = $('#holes'), taste = $('#taste'), spots = [[222, 60], [70, 90], [250, 170]], yum = ['Crunchy.', 'Nutty.', 'Regret.'];
$('#eat').onclick = () => {
  if (!ac) try { ac = new (window.AudioContext || window.webkitAudioContext)(); } catch {} noise(.16, 190, .25, 60);
  if (hunger <= 0) { hunger = 50; bite = 0; holes.innerHTML = ''; }
  else { const [x, y] = spots[bite]; holes.innerHTML += [[0, 0, 40], [-30, 26, 27], [28, 32, 27]].map(b => `<circle cx="${x + b[0]}" cy="${y + b[1]}" r="${b[2]}"/>`).join(''); bite++; if (bite === 3) { hunger -= 10; setTimeout(() => { holes.innerHTML = ''; bite = 0; }, 500); bite = 2.5; } }
  if (bite === 2.5) { taste.textContent = hunger ? `Gone. Hunger: ${hunger}%` : 'Completely full. Click to do it all again.'; } else taste.textContent = `${bite ? yum[bite - 1] : 'Fresh one.'} Hunger: ${hunger}%`;
  $('#stam').style.flexBasis = 100 - hunger + '%';
};
new IntersectionObserver(e => { shown = e[0].isIntersecting; }).observe(top);
new IntersectionObserver(e => { climbOn = e[0].isIntersecting; }).observe(sec);
says[0].classList.add('on'); if (calm) { P.y = 9; hookTo(rock(1, 0)); hookT = 1; } cam.x = P.x - 8; follow(9); requestAnimationFrame(frame);
})();
