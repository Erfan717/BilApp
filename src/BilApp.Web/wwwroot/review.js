const topics = [
  ['service', 'Servicehistorikk', /service|vedlikehold|verksted/i, 'Kan du vise dato og kilometerstand for siste service?'],
  ['damage', 'Skadehistorikk', /skade|kollisjon|omlakk|bulker?|krasj/i, 'Har bilen vært skadet, og finnes det dokumentasjon på reparasjonene?'],
  ['warranty', 'Garanti', /garanti/i, 'Hvilken garanti gjelder fortsatt, og når utløper den?'],
  ['fault', 'Teknisk tilstand', /varsellampe|motorlampe|feilkode|uly[d]|lekkasje|startproblem/i, 'Har et verksted undersøkt dette, og kan jeg få se rapporten?'],
  ['condition', 'Forbehold', /som den (står|er)|småplukk|rep(arasjon)?s?objekt|enkel fiks/i, 'Hvilke konkrete feil og mangler kjenner du til?']
];

function localReview(text) {
  const lines = text.split(/(?<=[.!?])\s+|\n+/).map(s => s.trim());
  return topics.map(([topic, , pattern]) => ({
    topic, quote: lines.find(line => pattern.test(line))
  })).filter(row => row.quote);
}

export function setupReview(form, api) {
  const field = form.elements.description;
  const panel = document.getElementById('ad-findings');
  const message = document.getElementById('ad-message');
  const ai = document.getElementById('check-ai');
  let revision = 0;

  function clear() {
    revision++;
    panel.replaceChildren();
    message.textContent = '';
  }

  function add(tag, text) {
    const el = document.createElement(tag);
    el.textContent = text;
    panel.append(el);
  }

  function show(rows, source) {
    message.textContent = source + ' · Sjekk sitatene mot hele annonsen. Opplysningene er ikke verifisert.';
    const gaps = [];
    for (const [topic, title, , question] of topics) {
      const match = rows.find(row => row.topic === topic);
      if (!match) {
        if (['service', 'damage', 'warranty'].includes(topic)) gaps.push(question);
        continue;
      }
      add('h4', title);
      add('blockquote', '«' + match.quote + '»');
      add('p', question);
    }
    if (gaps.length) {
      add('h4', 'Fant ikke svar på');
      for (const question of gaps) add('p', question);
    }
  }

  async function check(useAI) {
    clear();
    const text = field.value.trim();
    if (!text) {
      message.textContent = 'Skriv inn annonseteksten først.';
      field.focus();
      return;
    }
    if (!useAI) return show(localReview(text), 'Lokalt søk etter nøkkelord');
    if (text.length > 6000) {
      message.textContent = 'Forkort teksten til 6000 tegn for å bruke AI.';
      return;
    }
    const current = revision;
    ai.disabled = true;
    message.textContent = 'Leser annonseteksten …';
    try {
      const rows = await api('/api/ad-review', { description: text });
      if (current === revision) show(rows, 'AI-sjekk');
    } catch (e) {
      if (current === revision) message.textContent = e.message;
    } finally {
      ai.disabled = false;
    }
  }

  field.addEventListener('input', clear);
  form.addEventListener('reset', clear);
  document.getElementById('check-text').addEventListener('click', () => check(false));
  ai.addEventListener('click', () => check(true));
  return clear;
}
