import { useMemo, useState } from 'react';
import type { KiborHistoryPoint, KiborTenor } from '../api/types';
import { date } from '../lib/format';

const palette: Record<string, string> = {
  OneWeek: '#93a7c9', OneMonth: '#5b7bb5', ThreeMonths: '#2457a6', SixMonths: '#1e3a8a', NineMonths: '#8c6a1f', OneYear: '#c99a3b',
};
const labels: Record<string, string> = { OneWeek: '1W', OneMonth: '1M', ThreeMonths: '3M', SixMonths: '6M', NineMonths: '9M', OneYear: '1Y' };

/** Lightweight SVG line chart of KIBOR offer rates by tenor. */
export function KiborChart({ points, tenors = ['ThreeMonths', 'SixMonths', 'OneYear'] }: { points: KiborHistoryPoint[]; tenors?: KiborTenor[] }) {
  const [hover, setHover] = useState<number | null>(null);
  const W = 720, H = 240, P = { l: 52, r: 16, t: 14, b: 28 };

  const series = useMemo(() => tenors.map(t => ({ tenor: t, pts: points.filter(p => p.tenor === t) })).filter(s => s.pts.length > 1), [points, tenors]);
  if (!series.length) return <p className="muted">No history available.</p>;

  const dates = series[0].pts.map(p => p.date);
  const all = series.flatMap(s => s.pts.map(p => p.offer));
  const lo = Math.min(...all), hi = Math.max(...all);
  const step = hi - lo > 1.2 ? 0.5 : 0.25;
  const min = Math.floor((lo - 0.05) / step) * step, max = Math.ceil((hi + 0.05) / step) * step;
  const x = (i: number) => P.l + (i / (dates.length - 1)) * (W - P.l - P.r);
  const y = (v: number) => P.t + (1 - (v - min) / (max - min)) * (H - P.t - P.b);
  const ticks = Array.from({ length: Math.round((max - min) / step) + 1 }, (_, i) => min + step * i);
  const xTicks = [0, Math.floor(dates.length / 3), Math.floor((2 * dates.length) / 3), dates.length - 1];

  return (
    <div className="chart">
      <div className="chart-legend">
        {series.map(s => <span key={s.tenor}><i style={{ background: palette[s.tenor] }} />{labels[s.tenor]} KIBOR</span>)}
      </div>
      <svg viewBox={`0 0 ${W} ${H}`} role="img" aria-label="KIBOR offer rate history"
        onMouseLeave={() => setHover(null)}
        onMouseMove={e => {
          const r = (e.currentTarget as SVGSVGElement).getBoundingClientRect();
          const px = ((e.clientX - r.left) / r.width) * W;
          setHover(Math.max(0, Math.min(dates.length - 1, Math.round(((px - P.l) / (W - P.l - P.r)) * (dates.length - 1)))));
        }}>
        {ticks.map(t => (
          <g key={t}>
            <line x1={P.l} x2={W - P.r} y1={y(t)} y2={y(t)} className="grid" />
            <text x={P.l - 8} y={y(t) + 4} className="axis" textAnchor="end">{t.toFixed(2)}%</text>
          </g>
        ))}
        {xTicks.map(i => <text key={i} x={x(i)} y={H - 8} className="axis" textAnchor={i === 0 ? 'start' : i === dates.length - 1 ? 'end' : 'middle'}>{date(dates[i])}</text>)}
        <defs>
          <linearGradient id="kibor-area" x1="0" x2="0" y1="0" y2="1">
            <stop offset="0%" stopColor="#cf9d3c" stopOpacity="0.28" />
            <stop offset="100%" stopColor="#cf9d3c" stopOpacity="0" />
          </linearGradient>
        </defs>
        {series.length === 1 && (
          <polygon fill="url(#kibor-area)" points={`${x(0)},${H - P.b} ${series[0].pts.map((p, i) => `${x(i)},${y(p.offer)}`).join(' ')} ${x(series[0].pts.length - 1)},${H - P.b}`} />
        )}
        {series.map(s => (
          <polyline key={s.tenor} className="chart-line" fill="none" stroke={palette[s.tenor]} strokeWidth={2} strokeLinejoin="round"
            points={s.pts.map((p, i) => `${x(i)},${y(p.offer)}`).join(' ')} />
        ))}
        {hover !== null && (
          <g>
            <line x1={x(hover)} x2={x(hover)} y1={P.t} y2={H - P.b} className="cursor" />
            {series.map(s => s.pts[hover] && <circle key={s.tenor} cx={x(hover)} cy={y(s.pts[hover].offer)} r={4} fill={palette[s.tenor]} stroke="#fff" strokeWidth={2} />)}
          </g>
        )}
      </svg>
      {hover !== null && (
        <div className="chart-tip">
          <b>{date(dates[hover])}</b>
          {series.map(s => s.pts[hover] && <span key={s.tenor}><i style={{ background: palette[s.tenor] }} />{labels[s.tenor]} {s.pts[hover].offer.toFixed(2)}%</span>)}
        </div>
      )}
    </div>
  );
}

export function BarList({ items }: { items: { label: string; value: number; tone?: string }[] }) {
  const max = Math.max(1, ...items.map(i => i.value));
  return (
    <ul className="barlist">
      {items.map(i => (
        <li key={i.label}>
          <span className="barlist-label">{i.label}</span>
          <span className="barlist-track"><span className={`barlist-fill ${i.tone ?? ''}`} style={{ width: `${(i.value / max) * 100}%` }} /></span>
          <b>{i.value}</b>
        </li>
      ))}
    </ul>
  );
}

export function Donut({ value, total, label }: { value: number; total: number; label: string }) {
  const pctValue = total > 0 ? value / total : 0;
  const c = 2 * Math.PI * 42;
  return (
    <div className="donut">
      <svg viewBox="0 0 100 100" aria-hidden>
        <circle cx="50" cy="50" r="42" className="donut-track" />
        <circle cx="50" cy="50" r="42" className="donut-fill" strokeDasharray={`${c * pctValue} ${c}`} transform="rotate(-90 50 50)" />
      </svg>
      <div><b>{Math.round(pctValue * 100)}%</b><small>{label}</small></div>
    </div>
  );
}
