// Fyller eksempelet på forsiden med tall fra eksempelrapporten, så de alltid stemmer med rapporten.
const kr = (n) => `${Math.round(n).toLocaleString('nb-NO')} kr`;
const set = (key, text) => { const el = document.querySelector(`[data-ex="${key}"]`); if (el) el.textContent = text; };

try {
  const res = await fetch('/api/example-report');
  if (res.ok) {
    const r = await res.json();
    const c = r.car;
    set('title', `${c.make} ${c.model}`);
    const meta = document.querySelector('[data-ex="meta"]');
    meta.replaceChildren(...[String(c.year), c.km != null && `${c.km.toLocaleString('nb-NO')} km`, c.gearbox && c.gearbox[0].toUpperCase() + c.gearbox.slice(1)]
      .filter(Boolean).map((t) => Object.assign(document.createElement('span'), { textContent: t })));
    set('asking', kr(r.price.askingPrice));
    set('value', kr(r.price.marketValue));
    const diff = r.price.askingPrice - r.price.marketValue;
    set('difflabel', diff >= 0 ? 'Over anslaget' : 'Under anslaget');
    set('diff', kr(Math.abs(diff)));
  }
} catch {
  // Beholder tallene som står i siden.
}
