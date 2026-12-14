// Felles fetch-hjelper for innloggede sider. Sender brukeren til innlogging ved 401.
export async function call(method, path, body) {
  const res = await fetch(path, {
    method,
    credentials: 'same-origin',
    headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (res.status === 401) {
    window.location.href = `/logg-inn?retur=${encodeURIComponent(location.pathname + location.search)}`;
    throw new Error('Du må logge inn på nytt.');
  }
  if (res.status === 204) return null;
  const data = await res.json().catch(() => ({}));
  if (!res.ok) throw new Error(data.error || `Feil (${res.status})`);
  return data;
}

export function billingText(b) {
  const base = `Du har brukt ${b.usedThisMonth} av ${b.freePerMonth} gratis vurderinger denne måneden.`;
  return b.enforced ? base : `${base} Grensen håndheves ikke i prototypen.`;
}
