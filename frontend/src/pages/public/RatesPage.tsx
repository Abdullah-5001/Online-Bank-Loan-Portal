import { useEffect, useState } from 'react';
import { useOutletContext } from 'react-router-dom';
import { Info } from 'lucide-react';
import { kiborApi, productApi } from '../../api/endpoints';
import type { KiborHistoryPoint, KiborSheet, LoanProduct } from '../../api/types';
import { KiborChart } from '../../components/charts';
import { Card, PageLoader } from '../../components/ui';
import { date, pct } from '../../lib/format';

export function KiborTable({ sheet }: { sheet: KiborSheet }) {
  return (
    <div className="table-wrap">
      <table className="table">
        <thead><tr><th>Tenor</th><th className="num">Bid</th><th className="num">Offer</th><th className="num">Mid</th><th className="num">Change</th></tr></thead>
        <tbody>
          {sheet.rates.map(r => (
            <tr key={r.tenor}>
              <td><b>{r.tenorLabel}</b></td><td className="num">{pct(r.bid)}</td><td className="num strong">{pct(r.offer)}</td><td className="num">{pct(r.mid, 3)}</td>
              <td className={`num ${r.changeBps === null ? '' : r.changeBps < 0 ? 'down' : r.changeBps > 0 ? 'up' : ''}`}>
                {r.changeBps === null ? '—' : `${r.changeBps > 0 ? '+' : ''}${r.changeBps.toFixed(0)} bp`}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

export default function RatesPage() {
  const { sheet } = useOutletContext<{ sheet: KiborSheet | null }>();
  const [history, setHistory] = useState<KiborHistoryPoint[] | null>(null);
  const [products, setProducts] = useState<LoanProduct[]>([]);
  useEffect(() => {
    kiborApi.history(365).then(setHistory).catch(() => setHistory([]));
    productApi.list().then(setProducts).catch(() => undefined);
  }, []);

  return (
    <section className="section">
      <div className="wrap">
        <div className="section-head">
          <div><span className="kicker">Benchmark rates</span><h1 className="h-page">KIBOR rate sheet</h1>
            <p>The Karachi Interbank Offered Rate is the benchmark for all our floating-rate products. We price new loans at the offer rate for each product's tenor plus a fixed spread.</p></div>
        </div>
        {!sheet ? <PageLoader /> : (
          <div className="grid-2-1">
            <Card title={`Rates effective ${date(sheet.effectiveDate)}`} subtitle={sheet.source}><KiborTable sheet={sheet} /></Card>
            <Card title="How your rate is set">
              <div className="formula">
                <div><small>KIBOR (offer)</small><b>benchmark tenor</b></div><span>+</span>
                <div><small>Spread</small><b>per product</b></div><span>=</span>
                <div><small>Annual rate</small><b>locked at submission</b></div>
              </div>
              <ul className="rate-list">
                {products.map(p => <li key={p.id}><span>{p.name}</span><small>{p.kiborTenorLabel} + {pct(p.spread)}</small><b>{pct(p.annualRate)}</b></li>)}
              </ul>
            </Card>
          </div>
        )}
        <Card title="12-month history" subtitle="Offer rates, business days" className="mt">
          {!history ? <PageLoader /> : <KiborChart points={history} />}
        </Card>
        <p className="fineprint mt"><Info size={13} /> Demonstration data. In production an administrator publishes the official daily SBP KIBOR sheet from the admin console.</p>
      </div>
    </section>
  );
}
