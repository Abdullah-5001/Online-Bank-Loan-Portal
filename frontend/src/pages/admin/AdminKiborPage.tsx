import { useEffect, useState } from 'react';
import { Send } from 'lucide-react';
import { kiborApi } from '../../api/endpoints';
import type { KiborTenor } from '../../api/types';
import { KiborChart } from '../../components/charts';
import { useToast } from '../../components/toast';
import { Alert, Card, Field, PageHeader, PageLoader, Spinner } from '../../components/ui';
import { KiborTable } from '../public/RatesPage';
import { useAsync, useFormErrors } from '../../lib/hooks';
import { date, todayPk } from '../../lib/format';
import { tenors } from './AdminProductsPage';

/** Publish the daily SBP KIBOR sheet. New applications are priced from the latest sheet. */
export default function AdminKiborPage() {
  const toast = useToast();
  const sheet = useAsync(() => kiborApi.current(), []);
  const history = useAsync(() => kiborApi.history(365), []);
  const { err, formError, capture, clear } = useFormErrors();
  const [effectiveDate, setEffectiveDate] = useState(todayPk());
  const [source, setSource] = useState('State Bank of Pakistan — daily KIBOR');
  const [rates, setRates] = useState<Record<KiborTenor, { bid: string; offer: string }>>({} as never);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    if (!sheet.data) return;
    const init = {} as Record<KiborTenor, { bid: string; offer: string }>;
    tenors.forEach(t => {
      const r = sheet.data!.rates.find(x => x.tenor === t.value);
      init[t.value] = { bid: r ? r.bid.toFixed(2) : '', offer: r ? r.offer.toFixed(2) : '' };
    });
    setRates(init);
  }, [sheet.data]);

  const publish = async () => {
    setBusy(true);
    clear();
    try {
      const result = await kiborApi.publish(effectiveDate, source, tenors.map(t => ({ tenor: t.value, bid: Number(rates[t.value]?.bid), offer: Number(rates[t.value]?.offer) })));
      sheet.setData(result);
      void history.reload();
      toast(`KIBOR sheet for ${date(effectiveDate)} published. New applications now use these rates.`);
    } catch (e) {
      capture(e);
    } finally {
      setBusy(false);
    }
  };

  if (sheet.loading) return <PageLoader />;

  return (
    <>
      <PageHeader eyebrow="Bank administrator" title="KIBOR benchmark rates" subtitle="Enter the daily SBP KIBOR sheet. Existing loans keep the rate snapshot taken at submission." />
      <div className="grid-2-1">
        <Card title={sheet.data?.effectiveDate ? `Current sheet · ${date(sheet.data.effectiveDate)}` : 'No sheet published'} subtitle={sheet.data?.source}>
          {sheet.data?.rates.length ? <KiborTable sheet={sheet.data} /> : <p className="muted">Publish the first sheet to enable pricing.</p>}
        </Card>
        <Card title="Publish a new sheet">
          {formError && <Alert>{formError}</Alert>}
          <div className="form-grid">
            <Field label="Effective date" error={err('effectiveDate')}><input type="date" value={effectiveDate} max={todayPk()} onChange={e => setEffectiveDate(e.target.value)} /></Field>
            <Field label="Source" error={err('source')}><input value={source} onChange={e => setSource(e.target.value)} /></Field>
          </div>
          <div className="rate-entry">
            <div className="rate-entry-head"><span>Tenor</span><span>Bid %</span><span>Offer %</span></div>
            {tenors.map(t => (
              <div key={t.value} className="rate-entry-row">
                <span>{t.label}</span>
                <input type="number" step="0.01" value={rates[t.value]?.bid ?? ''} onChange={e => setRates({ ...rates, [t.value]: { ...rates[t.value], bid: e.target.value } })} aria-label={`${t.label} bid`} />
                <input type="number" step="0.01" value={rates[t.value]?.offer ?? ''} onChange={e => setRates({ ...rates, [t.value]: { ...rates[t.value], offer: e.target.value } })} aria-label={`${t.label} offer`} />
                {(err(`rates.${t.value}.offer`) || err(`rates.${t.value}.bid`)) && <small className="field-error">{err(`rates.${t.value}.offer`) ?? err(`rates.${t.value}.bid`)}</small>}
              </div>
            ))}
            {err('rates') && <small className="field-error">{err('rates')}</small>}
          </div>
          <button className="btn btn-primary btn-block" disabled={busy} onClick={publish}>{busy ? <Spinner /> : <Send size={16} />} Publish sheet</button>
        </Card>
      </div>
      <Card title="History" subtitle="Offer rates · last 12 months" className="mt">
        {history.data ? <KiborChart points={history.data} tenors={['OneMonth', 'ThreeMonths', 'SixMonths', 'OneYear']} /> : <PageLoader />}
      </Card>
    </>
  );
}
