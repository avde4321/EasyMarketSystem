const handlers = new Map();

export function attach(frame, id) {
    if (!frame) return;
    detach(id);
    const stage = frame.closest('.hero-stage');
    const waves = [...(stage?.querySelectorAll('.waves path') ?? [])];
    const reduced = matchMedia('(prefers-reduced-motion: reduce)');
    const fine = matchMedia('(pointer: fine)');
    let raf = 0, lastWave = 0, visible = true, pointer = null;
    let x = 0, y = 0;
    const clamp = n => Math.max(-1, Math.min(1, n));

    // Las curvas viajan en fase y se abren en abanico; no se desplaza un SVG rígido.
    function drawWaves(t) {
        const phase = t * .00065;
        for (let i = 0; i < waves.length; i++) {
            const points = [];
            for (let j = 0; j <= 32; j++) {
                const u = j / 32;
                const left = .19 + .025 * Math.sin(phase);
                const right = .82 + .025 * Math.sin(phase * .8 + 1);
                const crest = (center, spread) => Math.exp(-Math.pow((u - center) / spread, 2));
                const fan = .28 + .72 * Math.abs(Math.sin(u * Math.PI * 2.15 + .35 - phase * .35));
                const yy = 270 - 178 * crest(left, .14) - 160 * crest(right, .13)
                    + 23 * Math.sin(u * Math.PI * 4 - phase)
                    + (i - (waves.length - 1) / 2) * 3.5 * fan;
                points.push([u * 1440 - 20, yy]);
            }
            let d = `M${points[0][0]} ${points[0][1].toFixed(1)}`;
            for (let j = 1; j < points.length; j++) {
                const a = points[j - 1], b = points[j], prev = points[j - 2] ?? a, next = points[j + 1] ?? b;
                d += ` C${(a[0] + (b[0] - prev[0]) / 6).toFixed(1)} ${(a[1] + (b[1] - prev[1]) / 6).toFixed(1)} ${ (b[0] - (next[0] - a[0]) / 6).toFixed(1)} ${(b[1] - (next[1] - a[1]) / 6).toFixed(1)} ${b[0].toFixed(1)} ${b[1].toFixed(1)}`;
            }
            waves[i].setAttribute('d', d);
        }
    }

    function tick(t) {
        raf = 0;
        if (!visible || reduced.matches || document.hidden) return;
        if (t - lastWave >= 32) { drawWaves(t); lastWave = t; }
        let tx = 0, ty = 0;
        if (pointer && fine.matches) {
            // Usa la escena estable, no el rectángulo transformado de la tablet.
            const r = stage.getBoundingClientRect();
            const f = frame.offsetWidth;
            const left = r.left + (r.width - f) / 2;
            const dx = pointer.x - (left + f / 2);
            const dy = pointer.y - (r.top + frame.offsetHeight / 2);
            const distance = Math.hypot(Math.max(0, Math.abs(dx) - f / 2),
                Math.max(0, Math.abs(dy) - frame.offsetHeight / 2));
            const strength = Math.max(0, 1 - distance / 300);
            tx = clamp(dx / (f / 2)) * strength;
            ty = clamp(dy / (frame.offsetHeight / 2)) * strength;
        }
        x += (tx - x) * .075;
        y += (ty - y) * .075;
        frame.style.setProperty('--mx', `${x * 18}px`);
        frame.style.setProperty('--my', `${y * 12}px`);
        frame.style.setProperty('--rx', `${-y * 5}deg`);
        frame.style.setProperty('--ry', `${x * 6}deg`);
        frame.style.setProperty('--tilt', `${x * 1.5}deg`);
        raf = requestAnimationFrame(tick);
    }
    const start = () => {
        if (!raf && visible && !reduced.matches && !document.hidden) raf = requestAnimationFrame(tick);
    };
    const reset = () => { pointer = null; };
    const move = e => {
        if (e.pointerType === 'mouse' && fine.matches) pointer = { x: e.clientX, y: e.clientY };
    };
    const clear = () => {
        if (raf) cancelAnimationFrame(raf);
        raf = 0; x = 0; y = 0; reset();
        for (const key of ['--mx', '--my', '--rx', '--ry', '--tilt']) frame.style.removeProperty(key);
    };
    const preference = () => { clear(); if (!reduced.matches) start(); };
    const visibility = () => { if (document.hidden) clear(); else start(); };
    const observer = new IntersectionObserver(entries => {
        visible = entries[0].isIntersecting;
        if (visible) start(); else clear();
    });
    if (stage) observer.observe(stage);
    window.addEventListener('pointermove', move, { passive: true });
    document.documentElement.addEventListener('pointerleave', reset);
    window.addEventListener('blur', reset);
    window.addEventListener('scroll', reset, { passive: true });
    reduced.addEventListener('change', preference);
    document.addEventListener('visibilitychange', visibility);
    start();
    handlers.set(id, () => {
        clear(); observer.disconnect();
        window.removeEventListener('pointermove', move);
        document.documentElement.removeEventListener('pointerleave', reset);
        window.removeEventListener('blur', reset);
        window.removeEventListener('scroll', reset);
        reduced.removeEventListener('change', preference);
        document.removeEventListener('visibilitychange', visibility);
    });
}

export function detach(id) {
    handlers.get(id)?.();
    handlers.delete(id);
}
