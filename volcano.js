// A small volcano that runs in a 2D canvas: a height field with lava in it, printed in flat inks like the brochure around it.
// Used for the toy, for the pictures that stand in until the real films load, and for the postcards. No libraries.
(() => {
  "use strict";
  const clamp = (v, a, b) => v < a ? a : v > b ? b : v, mix = (a, b, t) => a + (b - a) * t, ease = t => t * t * (3 - 2 * t);
  const W = 168, D = 120, VX = W / 2, VZ = 58, AWAY = 72, FAR = 520;            // cells across, cells deep, where the vent is, camera distance to the front row
  const NOISE = 256, NM = NOISE - 1, noise = (() => {                          // tiling value noise, 3 octaves, once
    let s = 7; const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647, out = new Float32Array(NOISE * NOISE);
    for (const [cell, amp] of [[16, .55], [8, .3], [4, .15]]) {
      const n = NOISE / cell, g = Float32Array.from({ length: n * n }, rnd);
      for (let y = 0; y < NOISE; y++) for (let x = 0; x < NOISE; x++) {
        const gx = x / cell | 0, gy = y / cell | 0, fx = ease(x / cell - gx), fy = ease(y / cell - gy), x1 = (gx + 1) % n, y1 = (gy + 1) % n;
        out[y * NOISE + x] += amp * mix(mix(g[gy * n + gx], g[gy * n + x1], fx), mix(g[y1 * n + gx], g[y1 * n + x1], fx), fy);
      }
    }
    let lo = 1, hi = 0; for (const v of out) { if (v < lo) lo = v; if (v > hi) hi = v; } return out.map(v => (v - lo) / (hi - lo));
  })();
  const N = (x, y) => noise[(y & NM) * NOISE + (x & NM)];
  const NB = (x, y) => { const a = Math.floor(x), b = Math.floor(y), u = x - a, v = y - b; return mix(mix(N(a, b), N(a + 1, b), u), mix(N(a, b + 1), N(a + 1, b + 1), u), v); };

  /* ---------- inks ---------- */
  const rgb = h => [parseInt(h.slice(1, 3), 16), parseInt(h.slice(3, 5), 16), parseInt(h.slice(5, 7), 16)], ink = (r, g, b) => (255 << 24 | b << 16 | g << 8 | r) >>> 0, pack = h => ink(...rgb(h));
  // sky from the top down, sea from the shore out, then dark, middle and light tones of everything on land
  const INKS = {
    dawn: { sky: ["#e9836a", "#f19a78", "#f6b48b", "#f9cba0", "#fbdfb8"], sun: "#fff0c9", sunAt: [.76, .42], sea: ["#fbeacb", "#8fd0c1", "#4eaeaa", "#2b8890", "#1d6876"], rock: ["#2b2330", "#5d4350", "#a86e63"], sand: ["#332b34", "#5c4b50", "#97786b"], grass: ["#2f5b45", "#5c8a4e", "#a9b765"], wood: ["#1d4540", "#2f6b4c", "#6c9a4f"], haze: "#f6c9a4", light: [.62, .55, .3] },
    noon: { sky: ["#2f9fc0", "#4bb2c9", "#74c5cd", "#a5d8d2", "#d5ead7"], sun: "#fff6d2", sunAt: [.2, .3], sea: ["#fdf3d8", "#7fd6c4", "#32b3b3", "#1289a0", "#0d6c8c"], rock: ["#2a2632", "#5f4c55", "#ab8272"], sand: ["#37323b", "#665a60", "#b39d86"], grass: ["#2c6b3d", "#64a03f", "#bccb4f"], wood: ["#154c3c", "#2b7a43", "#74aa3e"], haze: "#b9ded3", light: [-.55, .7, .3] },
    gold: { sky: ["#d5682f", "#e58235", "#f09f40", "#f7ba57", "#fbd27d"], sun: "#fff0b8", sunAt: [.5, .5], sea: ["#fdeabf", "#7ccbb0", "#36a7a0", "#1a7f88", "#125f74"], rock: ["#2d2029", "#6a3f3e", "#c0764b"], sand: ["#3a2c31", "#6f5149", "#c19260"], grass: ["#3a5a33", "#7d8f36", "#d3b84a"], wood: ["#1f4636", "#46702f", "#94993a"], haze: "#f6bd62", light: [.75, .42, -.2] },
    storm: { sky: ["#2f3448", "#434a5f", "#5e6377", "#80808b", "#b0a48e"], sun: "#e8cf94", sunAt: [.12, .74], sea: ["#d8d6c4", "#7ea8a4", "#4b7f86", "#315f6d", "#233f55"], rock: ["#1b1822", "#403947", "#82707a"], sand: ["#26232c", "#4a434d", "#887a78"], grass: ["#27453b", "#4a6b46", "#8d9b58"], wood: ["#173430", "#2d5340", "#5e7c4b"], haze: "#8b8a90", light: [-.8, .45, .1] },
    deep: { sky: ["#05080f", "#060b14", "#07101b", "#091623", "#0b1c2b"], sun: "#0b1c2b", sunAt: [2, 2], sea: ["#0b1c2b", "#0b1c2b", "#091623", "#07101b", "#060b14"], rock: ["#080c14", "#10202d", "#1f4350"], sand: ["#0a0f18", "#122430", "#245060"], grass: ["#0b2a33", "#0f5b63", "#2bb7ab"], wood: ["#0b2a33", "#0f5b63", "#2bb7ab"], haze: "#060a12", light: [-.2, .85, .2] }
  };
  const LAVA = ["#fff0b0", "#ffbe3c", "#f4661f", "#bf2f1a", "#4a2024"].map(pack), EMBER = [240, 84, 26], PAPER = "#fbefd3", INK = "#211b20";
  for (const k in INKS) { const p = INKS[k]; for (const m of ["sea", "rock", "sand", "grass", "wood"]) p[m + "P"] = p[m].map(pack); p.hazeC = rgb(p.haze); const l = p.light, n = Math.hypot(...l); p.light = l.map(v => v / n); }

  /* ---------- the land ---------- */
  class Island {
    constructor(depth = 5) {
      const n = W * D; this.H = new Float32Array(n); this.L = new Float32Array(n); this.E = new Float32Array(n); this.Life = new Float32Array(n); this.Fresh = new Float32Array(n);
      this.S = new Float32Array(n); this.G = new Float32Array(n); this.dL = new Float32Array(n); this.dQ = new Float32Array(n); this.tmp = new Float32Array(n);
      this.puffs = []; this.bombs = []; this.trees = []; this.huts = []; this.gulls = []; this.left = 0; this.power = 0; this.pressure = 0; this.holding = false; this.area = 0; this.green = 0; this.t = 0; this.aim = { x: VX + 24, z: VZ - 10, on: 0 }; this.on = () => { }; this.base = null; this.seed = 1; this.shake = 0; this.right = 0; this.lifeOn = true;
      for (let z = 0; z < D; z++) for (let x = 0; x < W; x++) { const r = Math.hypot(x - VX, (z - VZ) * 1.15); this.H[z * W + x] = -depth - (14 - depth) * ease(clamp((r - 14) / 42, 0, 1)) + (NB(x * .7, z * .7) - .5) * 3.2; }
    }
    rnd() { this.seed = (this.seed * 48271) % 2147483647; return this.seed / 2147483647; }
    at(x, z) { return clamp(z | 0, 0, D - 1) * W + clamp(x | 0, 0, W - 1); }
    top(x, z) { const i = this.at(x, z); return this.H[i] + this.L[i]; }
    // a finished island, for the postcards and the hero
    cone(cx, cz, R, peak, o = {}) {
      const life = o.life ?? 1, salt = o.salt ?? 0;
      for (let z = 0; z < D; z++) for (let x = 0; x < W; x++) {
        const dx = x - cx, dz = (z - cz) * 1.1, a = Math.atan2(dz, dx), r = Math.hypot(dx, dz), i = z * W + x;
        const rim = R * (.72 + .62 * NB(60 + salt + Math.cos(a) * 14, 60 + Math.sin(a) * 14)), k = 1 - r / rim; if (k < -.9) continue;
        const gully = (NB(120 + salt + Math.cos(a) * 34, 120 + Math.sin(a) * 34) - .5) * peak * .3 * clamp(k * 3, 0, 1) * clamp(1.4 - k, 0, 1);
        let h = k > 0 ? peak * Math.pow(k, 1.55) + 1.1 * Math.min(1, k * 7) + gully + (NB(x * 2, z * 2) - .5) * 1.2 * Math.min(1, k * 5) : k * 13;
        const c = (o.crater ?? 3.4) - r; if (c > 0) h -= c * 1.3; const rim2 = Math.min(z, D - 1 - z, x, W - 1 - x); if (rim2 < 14) h = mix(-14, h, ease(rim2 / 14)); if (h <= this.H[i]) continue; this.H[i] = h;
        this.Life[i] = h > .9 ? clamp((1.18 - h / peak * 1.25 + (NB(x * 3 + salt, z * 3) - .5) * .9) * life, 0, 1) : 0;
      }
      this.count(); return this;
    }
    plant(n) { for (let k = 0; k < 4000 && this.trees.length < n; k++) { const x = this.rnd() * W, z = this.rnd() * D, i = this.at(x, z); if (this.Life[i] > .45 && this.H[i] > .8) this.trees.push({ x, z, s: .75 + this.rnd() * .5, g: 1, k: this.rnd() }); } this.trees.sort((a, b) => b.z - a.z); return this; }
    hut(x, z, g = 1) { this.huts.push({ x, z, g }); return this; }
    settle(n) { for (let i = 0; i < n; i++) this.step(1 / 30); this.puffs.length = 0; return this; }

    hold(on) {
      if (on && !this.holding) { this.holding = true; this.on("hold"); }
      else if (!on && this.holding) { this.holding = false; if (this.pressure > .06) { this.right = this.pressure > .88 && this.pressure < 1.04 ? 1 : 0; this.erupt(Math.min(1, this.pressure)); this.on("erupt", this.right); } this.pressure = 0; }
    }
    erupt(p) {
      this.power = p; this.left = .35 + p * 1.15; this.vol = 40 + 90 * p * Math.sqrt(p); const n = Math.round(p * p * 9), y = Math.max(0, this.top(VX, VZ));
      if (p > .3) for (let k = 0; k < n; k++) { const T = .9 + this.rnd() * .7, tx = mix(VX, this.aim.x, .5 + this.rnd() * .5) + (this.rnd() - .5) * 18, tz = mix(VZ, this.aim.z, .5 + this.rnd() * .5) + (this.rnd() - .5) * 14; this.bombs.push({ x: VX, y: y + 1, z: VZ, vx: (tx - VX) / T, vz: (tz - VZ) / T, vy: 15 * T - y / T, r: .7 + this.rnd() * .8, d: -k * .05 }); }
    }
    puff(x, y, z, r, dark) { if (this.puffs.length < 90) this.puffs.push({ x, y, z, r, a: 0, T: 2 + this.rnd() * 1.6, vx: .9 + this.rnd() * 1.4, vy: 2.4 + this.rnd() * 2.2, dark }); }
    wisp(i, every, r) { const x = ((i % W) / every | 0) * every + every / 2 + this.rnd() * 1.6, z = ((i / W | 0) / every | 0) * every + every / 2; this.puff(x, Math.max(0, this.top(x, z)) + .4, z, r + this.rnd() * r, false); }
    count() { let a = 0, g = 0; for (let i = 0; i < W * D; i++) if (this.H[i] > .1) { a++; if (this.Life[i] > .3) g++; } this.area = a; this.green = g; }

    step(dt) {
      const { H, L, E, Life, Fresh, dL, dQ } = this; this.t += dt;
      if (this.holding) { const was = this.pressure; this.pressure = Math.min(1.25, this.pressure + dt / 1.7); if (was < 1 && this.pressure >= 1) this.on("full"); }
      this.shake = Math.max(this.holding ? this.pressure * .35 : 0, this.left > 0 ? this.power : 0, this.shake - dt * 2.2);
      const under = this.top(VX, VZ) < 0;
      if (this.left > 0) {                                                       // out it comes, from a ring so that a crater stays
        this.left -= dt; const add = this.vol * dt / 12 * (1 + this.right * .25);
        for (let z = -3; z <= 3; z++) for (let x = -3; x <= 3; x++) { const r = x * x + z * z; if (r > 10) continue; const i = this.at(VX + x, VZ + z); L[i] += add; E[i] = 1; }
        if (this.rnd() < .5) { this.puff(VX + (this.rnd() - .5) * 5, Math.max(0, this.top(VX, VZ)) + 2 + this.rnd() * 3, VZ, (under ? .8 : 1) * (.9 + this.power * 1.1 + this.rnd() * .8), !under); const q = this.puffs[this.puffs.length - 1]; q.vy = 7 + this.rnd() * 7 * this.power; q.vx = 1 + this.rnd() * 5; }
        if (this.left <= 0) { for (let z = -3; z <= 3; z++) for (let x = -3; x <= 3; x++) if (x * x + z * z < 7) { const i = this.at(VX + x, VZ + z); L[i] *= .25; } this.on("over"); }
      } else if (this.holding && under && this.rnd() < .3) this.puff(VX + (this.rnd() - .5) * 7, .4, VZ + (this.rnd() - .5) * 5, .7 + this.pressure);

      const pull = this.aim.on * (this.holding || this.left > 0 ? 1.15 : .95), ax = this.aim.x, az = this.aim.z; let moved = false, x0 = W, x1 = 0, z0 = D, z1 = 0;
      for (let z = 1; z < D - 1; z++) for (let x = 1; x < W - 1; x++) if (L[z * W + x] > .012) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (z < z0) z0 = z; if (z > z1) z1 = z; }
      for (let sub = 0; sub < 3 && x1 >= x0; sub++) {
        for (let z = z0; z <= z1; z++) for (let x = x0; x <= x1; x++) {
          const i = z * W + x, l = L[i]; if (l < .012 || x < 1 || z < 1 || x > W - 2 || z > D - 2) continue;
          const e = E[i], t = H[i] + l, dx = ax - x, dz = az - z, q = (t < 0 ? .4 : 1) / (Math.hypot(dx, dz) + 3), px = dx * q * pull, pz = dz * q * pull, stiff = .1 + (1 - e) * 1.15 + N(x * 5, z * 5) * .55, mob = .05 + .17 * e; let out = 0;
          for (let k = 0; k < 4; k++) { const j = i + (k === 0 ? 1 : k === 1 ? -1 : k === 2 ? W : -W), drop = t - H[j] - L[j] + (k === 0 ? px : k === 1 ? -px : k === 2 ? pz : -pz) - stiff; if (drop <= 0) continue; const f = Math.min(l * .2, drop * mob); dL[j] += f; dQ[j] += f * e; out += f; }
          dL[i] -= out; dQ[i] -= out * e;
        }
        x0 = Math.max(1, x0 - 1); z0 = Math.max(1, z0 - 1); x1 = Math.min(W - 2, x1 + 1); z1 = Math.min(D - 2, z1 + 1);
        for (let z = z0; z <= z1; z++) for (let x = x0; x <= x1; x++) { const i = z * W + x, d = dL[i]; if (d === 0) continue; const l = L[i] + d; E[i] = l > .001 ? clamp((L[i] * E[i] + dQ[i]) / l, 0, 1) : 0; L[i] = Math.max(0, l); dL[i] = dQ[i] = 0; }
      }
      for (let i = 0; i < W * D; i++) {
        const l = L[i];
        if (l > 0) {
          moved = true; const wet = H[i] + l < .15; E[i] -= dt * (wet ? .4 : .11) * (l < .3 ? 2 : 1);
          if (l > .06 && Life[i] > 0) { if (Life[i] > .3 && this.rnd() < .12) this.wisp(i, 15, .3); Life[i] = 0; }
          if (wet && l > .1 && this.rnd() < .006) this.wisp(i, 11, .5);
          if (E[i] < .3 || l < .012) { H[i] += l; if (l > .02) Fresh[i] = 1; L[i] = 0; }
        } else { if (E[i] > 0) E[i] = Math.max(0, E[i] - dt * .1); if (Fresh[i] > 0) Fresh[i] = Math.max(0, Fresh[i] - dt * .09); }
      }
      if (this.base) for (let i = 0; i < W * D; i++) if (L[i] === 0 && E[i] < .05) { H[i] += (this.base[i] - H[i]) * dt * .08; Life[i] += (this.life0[i] - Life[i]) * dt * .07; }   // the hero loops for ever, so it forgets slowly
      else; else if (this.lifeOn) {                                               // green spreads from what is already green, and arrives by itself now and then
        const t = this.t * 30 | 0; for (let z = 1 + t % 4; z < D - 1; z += 4) for (let x = 1; x < W - 1; x++) { const i = z * W + x, h = H[i]; if (h < .55 || L[i] > 0 || Fresh[i] > .35 || E[i] > .04) continue; const near = Math.max(Life[i - 1], Life[i + 1], Life[i - W], Life[i + W]), steep = Math.abs(H[i + 1] - H[i - 1]) + Math.abs(H[i + W] - H[i - W]), cap = clamp(1.25 - h / 26 - steep * .16 + (N(x * 3, z * 3) - .5) * .7, 0, 1); if (Life[i] < cap) Life[i] = Math.min(cap, Life[i] + dt * 4 * (.02 + .2 * near * near + (N(x * 5, z * 5) > .93 ? .1 : 0))); }
        if (t % 20 === 0) this.settlers();
      }
      for (const b of this.bombs) { b.d += dt; if (b.d < 0) continue; b.x += b.vx * dt; b.z += b.vz * dt; b.y += b.vy * dt; b.vy -= 30 * dt; const i = this.at(b.x, b.z), g = Math.max(0, H[i] + L[i]); if (b.y < g && b.vy < 0) { b.dead = true; if (b.x > 2 && b.z > 2 && b.x < W - 3 && b.z < D - 3) for (const j of [i, i + 1, i - 1, i + W, i - W]) { L[j] += b.r * .75; E[j] = 1; } this.puff(b.x, g, b.z, g > .5 ? .4 + b.r * .4 : .5 + b.r * .8, false); } }
      for (const p of this.puffs) { p.a += dt; p.x += p.vx * dt; p.y += p.vy * dt * (1 - p.a / p.T * .6); }
      this.bombs = this.bombs.filter(b => !b.dead); this.puffs = this.puffs.filter(p => p.a < p.T);
      for (const o of this.trees) { if (o.g < 1) o.g = Math.min(1, o.g + dt * 1.6); if (L[this.at(o.x, o.z)] > .05) o.gone = true; } if (this.trees.some(o => o.gone)) this.trees = this.trees.filter(o => !o.gone);
      for (const o of this.huts) { if (o.g < 1 && !o.gone) o.g = Math.min(1, o.g + dt * 1.6); if (!o.gone && L.subarray(this.at(o.x - 3, o.z), this.at(o.x + 3, o.z) + 1).some(v => v > .05)) { o.gone = true; this.on("leave"); } if (o.gone) o.g -= dt * 3; } if (this.huts.some(o => o.g < 0)) this.huts = this.huts.filter(o => o.g >= 0);
      for (const g of this.gulls) this.fly(g, dt);
      return moved || this.left > 0 || this.holding || this.puffs.length > 0;
    }
    settlers() {
      this.count(); const want = Math.min(34, this.green / 22 | 0);
      for (let k = 0; k < 24 && this.trees.length < want; k++) { const x = this.rnd() * W, z = this.rnd() * D, i = this.at(x, z); if (this.Life[i] > .42 && this.H[i] > .8) { this.trees.push({ x, z, s: .7 + this.rnd() * .5, g: 0, k: this.rnd() }); this.trees.sort((a, b) => b.z - a.z); if (this.trees.length === 1) this.on("tree"); break; } }
      if (this.huts.length < Math.min(6, this.green / 200 | 0)) for (let k = 0; k < 30; k++) { const x = 6 + this.rnd() * (W - 12), z = 6 + this.rnd() * (D - 12), i = this.at(x, z), h = this.H[i]; if (this.Life[i] > .4 && h > .8 && h < 9 && Math.abs(this.top(x + 3, z) - h) < 1.6 && Math.abs(this.top(x - 3, z) - h) < 1.6 && !this.huts.some(o => Math.hypot(o.x - x, o.z - z) < 8)) { this.huts.push({ x, z, g: 0 }); this.huts.sort((a, b) => b.z - a.z); if (this.huts.length === 1) this.on("people"); break; } }
    }
    fly(g, dt) {
      if (g.sit) { g.y = Math.max(.2, this.top(g.sit[0], g.sit[1])); const i = this.at(...g.sit); if (this.L[i] > .02 || this.left > 0) { g.sit = null; g.a = 0; } return; }
      g.a += dt; const k = g.a * .5 + g.o, tx = VX + Math.cos(k) * 34, tz = VZ + 8 + Math.sin(k) * 20, ty = 15 + Math.sin(k * 2.3) * 3; g.x += (tx - g.x) * dt * 1.5; g.y += (ty - g.y) * dt * 1.5; g.z += (tz - g.z) * dt * 1.5;
    }

    // light and shade, once for every cell: slope to the sun, then a sweep for the shadows
    shade(p) {
      const { H, L, S, E, G, tmp } = this, [lx, ly, lz] = p.light, fall = ly / Math.max(.15, Math.abs(lx)) * .9, dir = lx > 0 ? -1 : 1;
      for (let z = 0; z < D; z++) {
        let hor = -99; for (let k = 0; k < W; k++) {
          const x = dir > 0 ? k : W - 1 - k, i = z * W + x, h = Math.max(0, H[i] + L[i]), a = x > 0 ? H[i - 1] + L[i - 1] : h, b = x < W - 1 ? H[i + 1] + L[i + 1] : h, c = z > 0 ? H[i - W] + L[i - W] : h, d = z < D - 1 ? H[i + W] + L[i + W] : h, nx = (a - b) * .5, nz = (c - d) * .5, m = 1 / Math.sqrt(nx * nx + nz * nz + 1);
          hor = Math.max(hor - fall, h); S[i] = clamp((nx * lx + ly + nz * lz) * m, 0, 1) * (hor > h + .6 ? .42 : 1);
        }
      }
      // heat, blurred wide: the light that lava throws around it
      let any = false; for (let i = 0; i < W * D; i++) { const v = L[i] > .02 ? E[i] : E[i] * .35; G[i] = v > .05 ? (any = true, v) : 0; } this.hot = any;
      if (any) for (const r of [3, 5]) { for (let z = 0; z < D; z++) { let s = 0; const o = z * W; for (let x = -r; x < W; x++) { s += (x + r < W ? G[o + x + r] : 0) - (x - r - 1 >= 0 ? G[o + x - r - 1] : 0); if (x >= 0) tmp[o + x] = s / (2 * r + 1); } } for (let x = 0; x < W; x++) { let s = 0; for (let z = -r; z < D; z++) { s += (z + r < D ? tmp[(z + r) * W + x] : 0) - (z - r - 1 >= 0 ? tmp[(z - r - 1) * W + x] : 0); if (z >= 0) G[z * W + x] = s / (2 * r + 1); } } }
    }
  }

  /* ---------- the press ---------- */
  class View {
    constructor(canvas, o = {}) { this.c = canvas; this.g = canvas.getContext("2d"); this.o = o; this.p = INKS[o.inks || "dawn"]; this.off = document.createElement("canvas"); this.og = this.off.getContext("2d"); this.w = 0; }
    size(cap) {
      const r = this.c.getBoundingClientRect(), w0 = Math.max(80, r.width || this.o.w || 600), h0 = Math.max(80, r.height || this.o.h || 400), k = Math.min(devicePixelRatio || 1, 2), s = Math.min(1, Math.sqrt((cap || this.o.cap || 420000) / (w0 * h0 * k * k))) * k, w = Math.round(w0 * s), h = Math.round(h0 * s);
      if (w === this.w && h === this.h) return; this.w = this.c.width = this.off.width = w; this.h = this.c.height = this.off.height = h; this.img = this.og.createImageData(w, h); this.px = new Uint32Array(this.img.data.buffer); this.yb = new Int16Array(w); this.zb = new Float32Array(w * h);
      const wide = w / h > 1.25, o = wide || !this.o.tall ? this.o : { ...this.o, ...this.o.tall }, dist = AWAY + VZ; this.f = w / 2 * dist / ((wide ? 62 : 42) / (o.zoom || 1)); this.hor = Math.round(h * (o.horizon ?? (wide ? .2 : .24))); this.camH = (h * (o.vent ?? .66) - this.hor) * dist / this.f; this.mid = w * (o.mid ?? .5); this.u = w / 900;
    }
    spot(x, y, z) { const d = z + AWAY, k = this.f / d; return [this.mid + (x - VX) * k, this.hor + (this.camH - y) * k, k]; }
    pick(sx, sy) { const d = clamp(this.camH * this.f / Math.max(4, sy - this.hor), AWAY + 4, AWAY + D - 4); return [clamp(VX + (sx - this.mid) * d / this.f, 4, W - 4), d - AWAY]; }

    draw(land, t, ui) {
      this.size(); const { g, w, h, p, hor } = this; land.shade(p); this.sky(t); this.field(land, t); this.og.putImageData(this.img, 0, 0);
      const sh = this.o.still ? 0 : land.shake * 3 * this.u; g.save(); if (sh > .05) g.translate(Math.sin(t * 61) * sh, Math.cos(t * 53) * sh); g.drawImage(this.off, 0, 0); this.things(land, t); if (ui) this.ring(land, t, ui); g.restore();
    }
    sky(t) {
      const { g, w, h, p, hor } = this, n = p.sky.length, u = Math.max(w, h * 1.2);
      p.sky.forEach((c, i) => { const y = hor * i / n; g.fillStyle = c; if (!i) { g.fillRect(0, 0, w, hor + 2); return; } g.beginPath(); g.moveTo(0, hor + 2); for (let x = 0; x <= w + 12; x += 12) g.lineTo(x, y + (NB(x / u * 90 + i * 40, i * 31) - .5) * hor * .16); g.lineTo(w, hor + 2); g.fill(); });
      const sx = p.sunAt[0] * w, sy = p.sunAt[1] * hor, r = Math.min(hor * .3, u * .045); g.fillStyle = p.sun; g.globalAlpha = .28; g.beginPath(); g.arc(sx, sy, r * 1.75, 0, 7); g.fill(); g.globalAlpha = 1; g.beginPath(); g.arc(sx, sy, r, 0, 7); g.fill();
      if (this.o.inks === "deep") return; g.fillStyle = this.o.inks === "storm" ? "#262a3b" : PAPER; g.globalAlpha = this.o.inks === "storm" ? .8 : .8;
      for (let k = 0; k < 5; k++) { const x = ((k * .27 + .06 + t * .0016 * (1 + k % 2)) % 1.25 - .12) * w, y = hor * (.2 + .16 * ((k * 7) % 4)), s = u * (.035 + .012 * (k % 3)) * (this.o.inks === "storm" ? 2.4 : 1); g.beginPath(); g.moveTo(x - s * 1.7, y); g.quadraticCurveTo(x - s * 1.2, y - s * .5, x - s * .6, y - s * .36); g.quadraticCurveTo(x - s * .1, y - s * .95, x + s * .5, y - s * .42); g.quadraticCurveTo(x + s * 1.2, y - s * .5, x + s * 1.8, y); g.fill(); } g.globalAlpha = 1;
    }
    field(land, t) {
      const { w, h, f, hor, camH, mid, px, yb, zb, p } = this, { H, L, E, Life, Fresh, S, G } = land, sea = p.seaP, deep = this.o.inks === "deep", hz = p.hazeC, sunX = p.sunAt[0] * w, still = this.o.still; px.fill(0); yb.fill(h);
      let prev = camH * f / (h - hor); const T = still ? 0 : t;
      for (let sy = h - 1; sy > hor; sy--) {
        const zz = camH * f / (sy - hor + .5), inside = zz < AWAY + D && zz > AWAY - 2, n = inside ? Math.min(8, Math.ceil((zz - prev) / .8)) : 1;
        for (let s = 1; s <= n; s++) {
          const z = prev + (zz - prev) * s / n, gz = z - AWAY, k = z / f, scale = f / z, iz = Math.floor(gz), fz = gz - iz, inZ = iz >= 0 && iz < D - 1; let gx = VX - mid * k; const fog = clamp((z - 150) / (deep ? 60 : 300), 0, 1), fogQ = Math.floor(fog * 5) / 5 * (deep ? 1 : .75), rowN = gz * 2.1 | 0, gRow = (rowN * 7 + ((T * 1.4 + rowN * .37) | 0)) & NM, sunW = w * .055 * (.35 + (sy - hor) / h * 2.4) * (.45 + N(rowN * 5, 33) * 1.1);
          for (let sx = 0; sx < w; sx++, gx += k) {
            let hh = -14, sh = .8, gl = 0, i = -1, fx = 0; const ix = gx | 0;
            if (deep) hh = -1.2; if (inZ && gx >= 0 && ix < W - 1) { i = iz * W + ix; fx = gx - ix; const j = i + W, a = H[i] + L[i], b = H[i + 1] + L[i + 1], c = H[j] + L[j], d = H[j + 1] + L[j + 1]; hh = (a + (b - a) * fx) * (1 - fz) + (c + (d - c) * fx) * fz; }
            const water = hh < 0 && !deep, top = water ? 0 : hh, y = Math.max(0, Math.ceil(hor + (camH - top) * scale)); if (y >= yb[sx]) continue;
            let col, C;
            if (water) {
              const n1 = N(gx * 1.4 + T * 1.1, gz * 1.4 + 1000), dep = -hh + (n1 - .5) * 1.4; let q = dep < .55 + Math.sin(T * 1.6 + n1 * 9) * .28 ? 0 : dep < 2.6 ? 1 : dep < 6 ? 2 : dep < 10.5 ? 3 : 4;
              if (q === 1 && Math.abs(N(gx * 5 + T * 2, gz * 5 - T) - N(gx * 4 - T * 2, gz * 6 + 90)) < .045) q = 0;   // light on the bottom
              else if (q > 1) { const far = z > 170 ? .5 : 1, u = gx * .8 * far + 4096, ui = u | 0, uf = u - ui, g1 = N(ui, gRow) * (1 - uf) + N(ui + 1, gRow) * uf, near = Math.abs(sx - sunX) < sunW; if (g1 > (near ? .56 : .8)) q = near && g1 > .64 ? 0 : q - 1; }
              col = sea[q]; if (i >= 0) { gl = G[i]; if (E[i] > .12 && hh < 0) gl = Math.max(gl, E[i] * Math.exp(hh / 5) * 1.25); }
            } else {
              if (i < 0) { col = p.rockP[N(gx * 3, gz * 3) > .62 ? 1 : 0]; } else { const j = i + (fx > .5 ? 1 : 0) + (fz > .5 ? W : 0), n1 = N(gx * 6, gz * 6), n2 = N(gx * 2.3 + 77, gz * 2.3), l = L[j], e = E[j]; sh = (S[i] * (1 - fx) + S[i + 1] * fx) * (1 - fz) + (S[i + W] * (1 - fx) + S[i + W + 1] * fx) * fz; gl = G[i];
              const v = sh + (n1 - .5) * .26, tone = v < .36 ? 0 : v < .7 ? 1 : 2;
              if (l > .03) { const q = e + (n1 - .5) * .42 + (n2 - .5) * .3; col = LAVA[q > 1.06 ? 0 : q > .86 ? 1 : q > .58 ? 2 : q > .38 ? 3 : 4]; gl = 0; }
              else if (e > .03 && Math.abs(n2 - .5) < e * .22) { col = LAVA[e > .17 ? 2 : 3]; gl = 0; }
              else { const li = (Life[i] * (1 - fx) + Life[i + 1] * fx) * (1 - fz) + (Life[i + W] * (1 - fx) + Life[i + W + 1] * fx) * fz + (n2 - .5) * .34; col = hh < .75 + (n2 - .5) * .7 && !deep ? p.sandP[tone] : li > .74 ? p.woodP[n1 > .62 ? Math.min(2, tone + 1) : tone] : li > .3 ? p.grassP[tone] : Fresh[j] > .45 ? (tone > 1 && n1 > .5 ? p.sandP[1] : p.rockP[0]) : p.rockP[tone]; } }
            }
            if (gl > .07 || fogQ > 0) { C = [col & 255, col >> 8 & 255, col >> 16 & 255]; if (gl > .07) { const a = Math.min(.85, Math.ceil(gl * 5 + (N(gx * 7, gz * 7) - .5)) / 5 * .8); if (a > 0) { C[0] = mix(C[0], EMBER[0], a); C[1] = mix(C[1], EMBER[1], a); C[2] = mix(C[2], EMBER[2], a); } } if (fogQ > 0) { C[0] = mix(C[0], hz[0], fogQ); C[1] = mix(C[1], hz[1], fogQ); C[2] = mix(C[2], hz[2], fogQ); } col = ink(C[0], C[1], C[2]); }
            for (let yy = yb[sx] - 1, o = yy * w + sx; yy >= y; yy--, o -= w) { px[o] = col; zb[o] = z; } yb[sx] = y;
          }
        }
        prev = zz;
      }
    }
    seen(x, y, d) { x |= 0; y |= 0; return x >= 0 && y >= 0 && x < this.w && y < this.h && this.zb[y * this.w + x] > d - 3; }
    things(land, t) {
      const { g, p } = this; g.lineCap = "round"; g.lineJoin = "round"; const all = [...land.trees.map(o => [o.z, 0, o]), ...land.huts.map(o => [o.z, 1, o])].sort((a, b) => b[0] - a[0]);
      for (const [z, kind, o] of all) { const y = land.top(o.x, o.z), [sx, sy, k] = this.spot(o.x, y, z); if (!this.seen(sx, sy + 1, z + AWAY)) continue; g.save(); g.translate(sx, sy); const s = k * (o.s || 1) * ease(clamp(o.g, 0, 1)); g.scale(s, s); kind ? this.hut() : o.k > .72 ? this.bush() : this.palm(o, t); g.restore(); }
      for (const b of land.bombs) { if (b.d < 0) continue; const [x, y, k] = this.spot(b.x, b.y, b.z), [x2, y2] = this.spot(b.x - b.vx * .07, b.y - b.vy * .07, b.z - b.vz * .07); g.strokeStyle = "#f4661f"; g.lineWidth = b.r * k * 1.5; g.beginPath(); g.moveTo(x2, y2); g.lineTo(x, y); g.stroke(); g.fillStyle = "#ffbe3c"; g.beginPath(); g.arc(x, y, b.r * k * .75, 0, 7); g.fill(); }
      for (let pass = 0; pass < 2; pass++) for (const pf of land.puffs) { const a = pf.a / pf.T, r = pf.r * (1 + a * 1.9) * (a < .12 ? a / .12 : a > .55 ? Math.sqrt(Math.max(0, 1 - (a - .55) / .45)) : 1), [x, y, k] = this.spot(pf.x, pf.y, pf.z), R = r * k; g.fillStyle = pass ? pf.dark ? "#a8928f" : PAPER : pf.dark ? "#6d5a60" : "#dcc3aa"; g.beginPath(); pass ? g.arc(x - R * .12, y - R * .16, R * .86, 0, 7) : g.arc(x + R * .06, y + R * .1, R, 0, 7); g.fill(); }
      for (const o of land.gulls) { const [x, y, k] = this.spot(o.x = o.sit ? o.sit[0] : o.x, o.y, o.z = o.sit ? o.sit[1] : o.z), s = k * 1.5; g.save(); g.translate(x, y); g.scale(s, s); this.gull(o, t); g.restore(); }
      if (this.o.extra) this.o.extra(g, this, land, t);
    }
    palm(o, t) { const g = this.g, sway = this.o.still ? 0 : Math.sin(t * 1.3 + o.x) * .18, lean = (o.k - .35) * 2.6, tx = lean, ty = -5.2; g.strokeStyle = this.p.rock[0]; g.lineWidth = .55; g.beginPath(); g.moveTo(0, .3); g.quadraticCurveTo(lean * .1, -3, tx, ty); g.stroke(); for (let k = 0; k < 7; k++) { const a = -2.9 + k * .44 + sway * .4, r = 2.7; g.strokeStyle = this.p.wood[k % 2 ? 1 : 0]; if (k === 3) g.strokeStyle = this.p.grass[2]; g.lineWidth = .75; g.beginPath(); g.moveTo(tx, ty); g.quadraticCurveTo(tx + Math.cos(a) * r * .7, ty + Math.sin(a) * r * .7 - .7, tx + Math.cos(a) * r, ty + Math.sin(a) * r * .5 + 1.1); g.stroke(); } }
    bush() { const g = this.g; g.fillStyle = this.p.wood[0]; g.beginPath(); g.arc(-.9, -.8, 1.3, 0, 7); g.arc(.9, -.9, 1.4, 0, 7); g.fill(); g.fillStyle = this.p.wood[2]; g.beginPath(); g.arc(.1, -1.7, 1.2, 0, 7); g.fill(); g.fillStyle = "#e2503a"; for (const [x, y] of [[-.9, -1.2], [.7, -2], [1.2, -.8]]) { g.beginPath(); g.arc(x, y, .3, 0, 7); g.fill(); } }
    hut() { const g = this.g; g.fillStyle = "#6b4438"; g.fillRect(-1.7, -2, 3.4, 2.3); g.fillStyle = "#ffd27a"; g.fillRect(-.5, -1.5, 1, 1.7); g.fillStyle = "#c98f45"; g.beginPath(); g.moveTo(-2.6, -1.7); g.lineTo(-.9, -4.4); g.lineTo(.9, -4.4); g.lineTo(2.6, -1.7); g.fill(); g.fillStyle = "#8d5a34"; g.beginPath(); g.moveTo(-2.6, -1.7); g.lineTo(-.9, -4.4); g.lineTo(-.3, -4.4); g.lineTo(-1.1, -1.7); g.fill(); }
    gull(o, t) { const g = this.g; g.strokeStyle = PAPER; g.fillStyle = PAPER; g.lineWidth = .5; if (o.sit) { g.beginPath(); g.ellipse(0, -.85, 1, .55, -.15, 0, 7); g.fill(); g.beginPath(); g.arc(.85, -1.6, .42, 0, 7); g.fill(); g.strokeStyle = "#f4a11f"; g.lineWidth = .22; g.beginPath(); g.moveTo(1.2, -1.6); g.lineTo(1.7, -1.5); g.moveTo(-.1, -.4); g.lineTo(-.1, .1); g.moveTo(.3, -.4); g.lineTo(.3, .1); g.stroke(); return; } const f = Math.sin(t * 5 + o.o * 9) * .7; g.beginPath(); g.moveTo(-2.2, -f); g.quadraticCurveTo(-1, -1 - f * .4, 0, 0); g.quadraticCurveTo(1, -1 - f * .4, 2.2, -f); g.stroke(); }
    // the pressure ring round the vent, with the bright band at the top, and the spot the lava is pulled to
    ring(land, t, ui) {
      const { g } = this, y = Math.max(0, land.top(VX, VZ)), [x, sy, k] = this.spot(VX, y, VZ), R = 15 * k, sq = clamp(this.camH / 72, .34, .62), pr = land.pressure, a0 = -Math.PI / 2, full = Math.PI * 2;
      const arc = (a, b, c, lw) => { g.strokeStyle = c; g.lineWidth = lw; g.beginPath(); g.ellipse(x, sy, R, R * sq, 0, a, b); g.stroke(); }, lw = Math.max(3, 1.25 * k); g.lineCap = "butt";
      if (land.aim.on > .05 && ui.aim) { const [ax, ay, ak] = this.spot(land.aim.x, Math.max(0, land.top(land.aim.x, land.aim.z)), land.aim.z); g.setLineDash([lw * .9, lw * 1.1]); g.strokeStyle = PAPER; g.lineWidth = lw * .5; g.globalAlpha = .95; g.beginPath(); g.moveTo(x, sy); g.quadraticCurveTo((x + ax) / 2, (sy + ay) / 2 - Math.hypot(ax - x, ay - sy) * .22, ax, ay); g.stroke(); g.setLineDash([]); g.lineWidth = lw * .55; for (const r of [2.6, 5]) { g.beginPath(); g.ellipse(ax, ay, r * ak, r * ak * sq, 0, 0, 7); g.stroke(); } g.globalAlpha = 1; }
      if (!land.holding && !ui.idle) return; g.globalAlpha = ui.idle && !land.holding ? .55 + .35 * Math.sin(t * 2.4) : 1; arc(0, full, INK, lw * 1.9); arc(0, full, PAPER, lw * 1.2); arc(a0 + full * .88, a0 + full, "#f7c53f", lw * 1.2);
      if (land.holding) { arc(a0, a0 + full * Math.min(1, pr), pr > .88 ? "#ffd84f" : "#ee5a1f", lw * 1.2); if (pr >= .88) { g.globalAlpha = .5; arc(0, full, "#fff0b0", lw * 2.6); } } g.globalAlpha = 1;
    }
  }
  window.Volcano = { Island, View, INKS, VX, VZ, W, D, clamp, ease, mix };
})();
