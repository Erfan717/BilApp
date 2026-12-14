const money = n => Math.round(n).toLocaleString('nb-NO') + ' kr';

export function mountBid(container, price, [low, high]) {
  const min = Math.floor(Math.min(price, low) * 0.85);
  const max = Math.ceil(Math.max(price, high) * 1.12);
  const position = n => (n - min) / (max - min) * 100 + '%';
  container.innerHTML = `
    <label for="bid">Ditt bud</label>
    <output for="bid"></output>
    <input id="bid" type="range" aria-describedby="bid-info">
    <p id="bid-info">Anslått prisintervall <br><strong>${money(low)} – ${money(high)}</strong></p>
    <p class="bid-note">Prøv ulike beløp. Ingen bud sendes.</p>
    <button type="button" class="btn secondary small">Tilbakestill til annonsepris</button>`;
  const slider = container.querySelector('input');
  slider.min = min;
  slider.max = max;
  slider.style.setProperty('--low', position(low));
  slider.style.setProperty('--high', position(high));
  function update(value) {
    slider.value = value;
    const message = value < low ? money(low - value) + ' under anslaget'
      : value > high ? money(value - high) + ' over anslaget' : 'Innenfor anslaget';
    slider.setAttribute('aria-valuetext', money(value) + ', ' + message);
    container.querySelector('output').textContent = money(value) + ' · ' + message;
  }
  update(price);
  slider.addEventListener('input', () => update(slider.valueAsNumber));
  slider.addEventListener('keydown', event => {
    if (!['ArrowLeft', 'ArrowRight', 'ArrowDown', 'ArrowUp'].includes(event.key)) return;
    event.preventDefault();
    const step = price >= 50000 ? 1000 : 100;
    slider.valueAsNumber += ['ArrowLeft', 'ArrowDown'].includes(event.key) ? -step : step;
    update(slider.valueAsNumber);
  });
  container.querySelector('button').onclick = () => update(price);
  return value => {
    update(value);
    slider.focus();
  };
}
