const pkr = new Intl.NumberFormat('en-PK', { maximumFractionDigits: 0 });
const pkr2 = new Intl.NumberFormat('en-PK', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

export const money = (v: number | null | undefined, decimals = false) =>
  v === null || v === undefined ? '—' : `PKR ${(decimals ? pkr2 : pkr).format(v)}`;

export const compactMoney = (v: number) => {
  if (v >= 10_000_000) return `PKR ${(v / 10_000_000).toFixed(2)} Cr`;
  if (v >= 100_000) return `PKR ${(v / 100_000).toFixed(1)} Lac`;
  return money(v);
};

export const num = (v: number) => pkr.format(v);
export const pct = (v: number | null | undefined, digits = 2) => (v === null || v === undefined ? '—' : `${v.toFixed(digits)}%`);

export const date = (iso?: string | null) =>
  iso ? new Date(iso.length === 10 ? `${iso}T00:00:00` : iso).toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' }) : '—';

export const dateTime = (iso?: string | null) =>
  iso ? new Date(iso).toLocaleString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—';

export const relative = (iso?: string | null) => {
  if (!iso) return '—';
  const diff = (Date.now() - new Date(iso).getTime()) / 1000;
  if (diff < 60) return 'just now';
  if (diff < 3600) return `${Math.floor(diff / 60)} min ago`;
  if (diff < 86400) return `${Math.floor(diff / 3600)} h ago`;
  if (diff < 86400 * 30) return `${Math.floor(diff / 86400)} d ago`;
  return date(iso);
};

export const tenure = (months: number) =>
  months % 12 === 0 && months >= 24 ? `${months / 12} years` : `${months} months`;

export const fileSize = (bytes: number) =>
  bytes < 1024 ? `${bytes} B` : bytes < 1024 * 1024 ? `${(bytes / 1024).toFixed(0)} KB` : `${(bytes / 1024 / 1024).toFixed(1)} MB`;

/** Today's date in Pakistan (UTC+5) as yyyy-mm-dd — matches the server's business date. */
export const todayPk = () => new Date(Date.now() + 5 * 3600_000).toISOString().slice(0, 10);

export const initials = (name: string) =>
  name.replace(/^Dr\.?\s+/i, '').split(/\s+/).filter(Boolean).slice(0, 2).map(p => p[0]?.toUpperCase()).join('');

/** Client-side EMI preview (same formula as the server; the server remains the source of truth). */
export function emi(principal: number, annualRate: number, months: number) {
  if (principal <= 0 || months <= 0) return 0;
  const r = annualRate / 1200;
  if (r === 0) return principal / months;
  const f = Math.pow(1 + r, months);
  return (principal * r * f) / (f - 1);
}
