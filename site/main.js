// The page around the volcano: films and pictures appear only if they are listed in media/media.json, so nothing is ever asked for that is not there.
(() => {
  "use strict";
  const $ = (s, e = document) => e.querySelector(s), $$ = (s, e = document) => [...e.querySelectorAll(s)], V = window.Volcano, still = matchMedia("(prefers-reduced-motion: reduce)");
  const json = async u => { try { const r = await fetch(u, { cache: "no-cache" }); return r.ok ? await r.json() : null; } catch { return null; } };

  /* ---------- one clock for every moving canvas; nothing runs unless you can see it ---------- */
  const acts = []; let raf = 0, last = 0;
  function beat(now) {
    raf = 0; const on = acts.filter(a => a.vis && !a.done); if (!on.length || document.hidden) return; raf = requestAnimationFrame(beat); if (now - last < 31) return; const steps = Math.min(8, Math.max(1, Math.round((now - last) / 33.3))); last = now;
    for (const a of on) { const t = performance.now(); a.tick(1 / 30, steps); a.ms = a.ms * .9 + (performance.now() - t) * .1; if (++a.n > 24 && a.ms > 22 && a.view && a.view.o.cap > 210000) { a.view.o.cap *= .75; a.n = 0; } }   // too slow here: print it coarser
  }
  const wake = () => { if (!raf && !document.hidden) raf = requestAnimationFrame(beat); };
  const eye = new IntersectionObserver(es => { for (const e of es) { const a = acts.find(a => a.el === e.target); a.vis = e.isIntersecting; if (a.vis) { if (a.start) { const s = a.start; a.start = null; s(); } } else if (a.rest) a.rest(); } wake(); }, { rootMargin: "60px" });
  const act = a => { Object.assign(a, { ms: 8, n: 0, vis: false }); acts.push(a); eye.observe(a.el); return a; };
  document.addEventListener("visibilitychange", wake); addEventListener("resize", () => { for (const a of acts) if (a.redraw) a.redraw(); });

  if (V) {
    const LESSON = { hold: 62, letgo: 112, steer: 150, hero: 110 };
    for (const c of $$("canvas[data-scene]")) {
      const a = act({ el: c, start() { const s = V.scenes[c.dataset.scene](c); a.view = s.view; a.tick = (dt, n) => s.frame(dt, n); if (still.matches) { a.done = true; s.still(LESSON[c.dataset.scene]); a.redraw = () => s.view.draw(s.land, 2, null); } }, tick() { } }); c.act = a;
    }
    for (const c of $$("canvas[data-still]")) { const a = act({ el: c, done: true, start() { const s = V.scenes[c.dataset.still](c); s.still(); a.redraw = () => s.still(); } }); c.act = a; }
    toy();
  }

  /* ---------- the working volcano ---------- */
  function toy() {
    const c = $("#toy"), say = $("#toy-say"), area = $("#toy-area"), hint = $("#toy-hint"), btn = $("#toy-hold"), { Island, View, VX, VZ, W, D, clamp } = V;
    const view = new View(c, { inks: "dawn", cap: 460000, zoom: 1.5, horizon: .2, vent: .6 }); let land, t = 0, told, touched = false, shown = 0, idle = 0, keys = new Set(), ghost = 0;
    const tell = (id, text) => { if (told[id]) return; told[id] = 1; say.textContent = text; };
    function reset() { land = new Island(2.8); land.gulls.push({ x: VX - 40, y: 18, z: VZ, o: 1, a: 0 }); told = {}; shown = -1; hint.classList.remove("gone"); hint.textContent = "Hold."; say.textContent = "Nothing here but sea."; land.aim.x = VX + 20; land.aim.z = VZ - 14;
      land.on = (k, v) => {
        if (k === "hold") { hint.textContent = "Let go."; tell("hold", "That’s it. Keep holding."); }
        else if (k === "full") tell("full", "Full. Let go whenever you like.");
        else if (k === "erupt") { hint.classList.add("gone"); if (v) { told.right = 0; tell("right", "Just right."); } else if (!told.rock) tell("under", "It’s all going on underwater. Again."); }
        else if (k === "tree") tell("tree", "A palm tree. It floated here, liked it, stayed."); else if (k === "people") tell("people", "People. They brought a goat."); else if (k === "leave") { told.leave = 0; tell("leave", "Everyone got out in time, with luggage. Four stars."); }
      }; }
    reset();
    function milestones() {
      const a = land.area; if (a !== shown) { shown = a; area.textContent = a.toLocaleString("en"); }
      if (a > 4 && !told.rock) { tell("rock", "First rock! The gull has already claimed it and left you a fish."); let b = -1, top = -9; for (let i = 0; i < W * D; i++) if (land.H[i] > top && Math.hypot(i % W - VX, (i / W | 0) - VZ) > 4) { top = land.H[i]; b = i; } land.roost = b; }
      if (land.roost >= 0 && land.left <= 0 && !land.gulls[0].sit && land.gulls[0].a > 3 && land.L[land.roost] < .02) land.gulls[0].sit = [land.roost % W, land.roost / W | 0];
      if (a > 320) tell("a1", "Room for a deckchair. Hold again, and point somewhere new."); if (land.green > 60) tell("green", "Moss. Nobody planted it."); if (a > 1500) tell("a2", "That’s a proper island. The game has about three hours more of this.");
    }
    function draw() { view.draw(land, t, { idle: !touched || idle > 6, aim: true }); }
    const a = act({ el: c, view, start: draw, rest() { if (land.holding) land.hold(false); btn.classList.remove("on"); }, redraw: draw, tick(dt, n) { for (let i = 0; i < n; i++) step(dt); milestones(); draw(); } });
    function step(dt) {
      t += still.matches && !land.holding && land.left <= 0 ? 0 : dt; idle = land.holding ? 0 : idle + dt; if (still.matches) land.shake = 0;
      if (!touched && !still.matches) { ghost += dt; const g = ghost % 9; if (ghost < 40) { land.aim.on = 1; if (g > 1.6 && g < 3.3) { if (!land.holding) { land.aim.x = VX + Math.cos(ghost) * 26; land.aim.z = VZ - 10 + Math.sin(ghost) * 14; land.hold(true); } } else if (land.holding) land.hold(false); } }   // shows how, until somebody takes over
      let mx = 0, mz = 0; for (const k of keys) { if (k === "l") mx--; if (k === "r") mx++; if (k === "u") mz++; if (k === "d") mz--; } if (mx || mz) { land.aim.on = 1; land.aim.x = clamp(land.aim.x + mx * dt * 55, 4, W - 4); land.aim.z = clamp(land.aim.z + mz * dt * 45, 4, D - 6); }
      land.step(dt);
    }
    const mine = () => { if (!touched) { touched = true; if (land.holding) { land.holding = false; land.pressure = 0; } } idle = 0; wake(); };
    const at = e => { const r = c.getBoundingClientRect(), [x, z] = view.pick((e.clientX - r.left) / r.width * view.w, (e.clientY - r.top) / r.height * view.h); land.aim.x = x; land.aim.z = z; land.aim.on = 1; };
    c.addEventListener("pointerdown", e => { if (e.button) return; mine(); at(e); try { c.setPointerCapture(e.pointerId); } catch { } land.hold(true); }); c.addEventListener("pointermove", e => { if (touched) at(e); });
    for (const n of ["pointerup", "pointercancel", "lostpointercapture"]) c.addEventListener(n, () => land.hold(false)); c.addEventListener("contextmenu", e => e.preventDefault());
    const KEY = { ArrowLeft: "l", ArrowRight: "r", ArrowUp: "u", ArrowDown: "d", a: "l", d: "r", w: "u", s: "d" };
    c.addEventListener("keydown", e => { if (e.ctrlKey || e.metaKey || e.altKey) return; const k = KEY[e.key] || KEY[e.key.toLowerCase()]; if (k) { mine(); keys.add(k); e.preventDefault(); } else if (e.key === " " || e.key === "Enter") { e.preventDefault(); if (!e.repeat) { mine(); land.aim.on = 1; land.hold(true); } } });
    c.addEventListener("keyup", e => { const k = KEY[e.key] || KEY[e.key.toLowerCase()]; if (k) keys.delete(k); else if (e.key === " " || e.key === "Enter") land.hold(false); }); c.addEventListener("blur", () => { keys.clear(); land.hold(false); });
    // the button does the same, and a plain click (a screen reader, a switch) holds for just long enough
    let press = 0; const down = e => { if (e.button) return; mine(); land.aim.on = 1; press = performance.now(); land.hold(true); btn.classList.add("on"); }, up = () => { btn.classList.remove("on"); land.hold(false); };
    btn.addEventListener("pointerdown", e => { down(e); try { btn.setPointerCapture(e.pointerId); } catch { } }); btn.addEventListener("pointerup", up); btn.addEventListener("pointercancel", up); btn.addEventListener("contextmenu", e => e.preventDefault());
    btn.addEventListener("keydown", e => { if ((e.key === " " || e.key === "Enter") && !e.repeat) { down(e); } if (e.key === " " || e.key === "Enter") e.preventDefault(); }); btn.addEventListener("keyup", e => { if (e.key === " " || e.key === "Enter") { e.preventDefault(); up(); } }); btn.addEventListener("blur", up);
    btn.addEventListener("click", e => { if (e.detail === 0 && performance.now() - press > 400) { down({}); setTimeout(up, 1650); } });
    $("#toy-reset").addEventListener("click", () => { touched = true; reset(); milestones(); draw(); wake(); });
    window.toy = { get land() { return land; }, act: a };
  }

  /* ---------- films ---------- */
  const inView = new IntersectionObserver(es => { for (const e of es) { const v = e.target; if (e.isIntersecting) { if (!v.src) v.src = v.dataset.src; if (!still.matches) v.play().catch(() => { }); } else if (!v.paused) v.pause(); } }, { rootMargin: "10% 0px" });
  function films(have) {
    for (const s of $$(".scene[data-video]")) {
      const name = s.dataset.video, poster = s.dataset.poster, c = $("canvas", s), drop = v => { v.remove(); if (c.act) { c.act.done = still.matches; wake(); } }; if (!have(name)) { if (have(poster)) picture(s, poster, c.getAttribute("aria-label") || ""); continue; }
      const v = document.createElement("video"); v.muted = v.loop = v.playsInline = true; v.preload = "none"; v.dataset.src = "media/" + name; if (have(poster)) v.poster = "media/" + poster; if (still.matches) v.controls = true; c.getAttribute("role") ? v.setAttribute("aria-label", c.getAttribute("aria-label")) : v.setAttribute("aria-hidden", "true"); if (!c.getAttribute("role")) v.controls = false;
      const up = () => { v.classList.add("up"); if (c.act) c.act.done = true; c.removeAttribute("role"); c.setAttribute("aria-hidden", "true"); }; v.addEventListener("playing", up, { once: true }); if (still.matches && have(poster)) up(); v.addEventListener("error", () => drop(v)); s.append(v); inView.observe(v);
    }
    if (have("trailer.mp4")) { const v = $("#trailer"); v.src = "media/trailer.mp4"; if (have("trailer.webp")) v.poster = "media/trailer.webp"; const tr = $("track", v); if (have("trailer.vtt")) tr.src = tr.dataset.src; else tr.remove(); v.addEventListener("error", () => { $("#film").hidden = true; $(".trail").hidden = true; }); $("#film").hidden = false; $(".trail").hidden = false; }
  }
  function picture(box, name, alt) { const i = new Image(); i.loading = "lazy"; i.decoding = "async"; i.alt = alt; i.onerror = () => i.remove(); i.onload = () => { const c = $("canvas", box); if (c) { c.removeAttribute("role"); c.removeAttribute("aria-label"); c.setAttribute("aria-hidden", "true"); if (c.act) c.act.done = true; } }; i.src = "media/" + name; box.append(i); }

  /* ---------- before and after ---------- */
  const PROOFS = [["reflection", "Planar reflection", "The island is really in the water, upside down and moving with the waves."], ["caustics", "Water caustics", "Sunlight through ripples, drawn on the black sand below."], ["fog", "Volumetric fog", "Steam and morning haze with sunlight standing in them."], ["bloom", "Emissive bloom", "Hot lava spills light. Nothing else is allowed to."], ["sss", "Subsurface scattering", "Leaves, sails and shallow water lit from behind."], ["ao", "Ambient occlusion", "Dark where two things meet, so everything sits on the ground."], ["shadows", "Soft shadows", "Sharp at the trunk, soft at the tip of the palm."], ["normals", "Normal maps", "Every rope and crack in the cooled lava."], ["roughness", "Roughness map", "Fresh rock is glass. Old rock is not."], ["rim", "Fresnel rim light", "A thin edge of light that lifts you off the sea."], ["noise", "Procedural noise", "No two square metres the same."], ["aces", "ACES tone mapping", "White-hot lava and a dark beach in one picture."]];
  function proofs(have) {
    const got = PROOFS.filter(p => have(`gfx-${p[0]}-on.webp`) && have(`gfx-${p[0]}-off.webp`)); if (!got.length) return; const box = $("#compare"), off = $(".off", box), on = $(".on", box), r = $("input", box), list = $("#proofs");
    const pick = ([id, name, say]) => { off.src = `media/gfx-${id}-off.webp`; on.src = `media/gfx-${id}-on.webp`; off.alt = `Without ${name.toLowerCase()}`; on.alt = `With ${name.toLowerCase()}`; $("#proof-say").textContent = say; r.setAttribute("aria-label", `${name}: move to compare off and on`); };
    const move = () => { box.style.setProperty("--x", r.value + "%"); r.setAttribute("aria-valuetext", `${100 - r.value} percent of the picture has it on`); }; r.addEventListener("input", move);
    got.forEach((p, i) => { const l = document.createElement("label"), n = document.createElement("input"); n.type = "radio"; n.name = "proof"; n.checked = !i; n.addEventListener("change", () => pick(p)); l.append(n, p[1]); list.append(l); }); $("#graphics").hidden = false; move();
    const io = new IntersectionObserver(es => { if (es.some(e => e.isIntersecting)) { io.disconnect(); pick(got[0]); } }, { rootMargin: "500px" }); io.observe(box);
  }

  json("media/media.json").then(m => { const files = m && m.files || {}, have = n => n in files; films(have); proofs(have); for (const p of $$(".pic[data-img]")) if (have(p.dataset.img)) picture(p, p.dataset.img, p.dataset.alt); });

  /* ---------- downloads: true sizes, and the right one first ---------- */
  const ua = navigator.userAgent, ios = /iPhone|iPad|iPod/.test(ua) || /Macintosh/.test(ua) && navigator.maxTouchPoints > 1, os = ios ? "" : /Android/.test(ua) ? "android" : /Windows/.test(ua) ? "windows" : /Macintosh/.test(ua) ? "mac" : /Linux|X11/.test(ua) && !/CrOS/.test(ua) ? "linux" : "";
  if (ios) $("#ios").hidden = false; if (os) { $(`.tags [data-os="${os}"]`).classList.add("yours"); $(`details[data-os="${os}"]`).open = true; }
  json("downloads.json").then(d => { if (!d) return; if (d.version) $("#version").textContent = d.version; for (const [k, f] of Object.entries(d.files || {})) { const li = $(`.tags [data-os="${k}"]`); if (!li || !f) continue; if (f.bytes) $("[data-size]", li).textContent = Math.round(f.bytes / 1e6) + " MB"; if (f.url) $("a", li).href = f.url; } });
})();
