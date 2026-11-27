// Відображення часу — завжди за Києвом, незалежно від часового поясу браузера
const ZONE = 'Europe/Kyiv';

const timeFmt = new Intl.DateTimeFormat('uk-UA', { timeZone: ZONE, hour: '2-digit', minute: '2-digit' });
const dayFmt = new Intl.DateTimeFormat('uk-UA', { timeZone: ZONE, day: 'numeric', month: '2-digit' });
const dateFmt = new Intl.DateTimeFormat('en-CA', { timeZone: ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

export const hhmm = (iso: string | Date) => timeFmt.format(typeof iso === 'string' ? new Date(iso) : iso);

/** "12.11" з київської дати "2026-11-12" */
export const shortDate = (date: string) => {
  const [, m, d] = date.split('-');
  return `${Number(d)}.${m}`;
};

export const dayMonth = (iso: string) => dayFmt.format(new Date(iso));

/** Київська дата "YYYY-MM-DD" для моменту */
export const kyivDate = (at: Date = new Date()) => dateFmt.format(at);

export function addDays(date: string, days: number): string {
  const d = new Date(`${date}T12:00:00Z`);
  d.setUTCDate(d.getUTCDate() + days);
  return d.toISOString().slice(0, 10);
}

export const daysBetween = (from: string, to: string) =>
  Math.round((Date.parse(`${to}T12:00:00Z`) - Date.parse(`${from}T12:00:00Z`)) / 86_400_000) + 1;

export const hours = (h: number) => (Number.isInteger(h) ? `${h}` : h.toFixed(1)).replace('.', ',');

export const dsoName = (dsoId: number) => (dsoId === 303 ? 'ЦЕК' : 'ДТЕК');
