import { useCallback, useEffect, useMemo, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import {
  ArrowRight, BadgeCheck, CalendarClock, CheckCircle2, ClipboardList, FileText, Info, Lightbulb, Printer, ShieldCheck, Sparkles, XCircle,
} from 'lucide-react';
import { eligibilityApi, productApi } from '../api/endpoints';
import type { EligibilityResult, LoanCategory, LoanProduct } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { useDebounced } from '../lib/hooks';
import { money, num, pct, tenure } from '../lib/format';
import { CategoryIcon } from './brand';
import { LoadError } from './ServiceStatus';
import { Spinner } from './ui';

export interface CalculatorState {
  productId: string;
  amount: number;
  tenureMonths: number;
  salary: number;
  businessProfit: number;
  obligations: number;
}

const documentsFor: Record<LoanCategory, string[]> = {
  Car: ['CNIC (front & back)', 'Latest salary slip or 6-month bank statement', 'Vehicle quotation from the dealer'],
  Bike: ['CNIC (front & back)', 'Latest salary slip or bank statement'],
  House: ['CNIC (front & back)', 'Salary slips or 12-month bank statement', 'Sale agreement or property documents'],
  Property: ['CNIC (front & back)', '12-month bank statement', 'Allotment letter / sale deed'],
  BusinessAssets: ['CNIC (front & back)', '12-month business bank statement', 'Business registration (NTN / SECP)', 'Supplier quotation for the asset'],
  Monetary: ['CNIC (front & back)', 'Latest salary slip', '6-month bank statement'],
};

const clamp = (v: number, min: number, max: number) => Math.min(max, Math.max(min, v));
const roundTo = (v: number, step: number) => Math.round(v / step) * step;

/**
 * Industry-style loan calculator: product → loan details → monthly finances, with a live
 * server-side quote (KIBOR + spread, DBR test), principal/interest split, tenure comparison,
 * yearly breakdown, guided fixes when not eligible, and a clear "apply" path.
 */
export function EligibilityCalculator({ initialProductId }: { initialProductId?: string; compact?: boolean }) {
  const { user } = useAuth();
  const navigate = useNavigate();
  const [products, setProducts] = useState<LoanProduct[] | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [s, setS] = useState<CalculatorState>({ productId: initialProductId ?? '', amount: 1_500_000, tenureMonths: 36, salary: 250_000, businessProfit: 0, obligations: 0 });
  const [result, setResult] = useState<EligibilityResult | null>(null);
  const [quoteError, setQuoteError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [tab, setTab] = useState<'compare' | 'yearly'>('compare');
  const debounced = useDebounced(s, 300);

  const loadProducts = useCallback(() => {
    setLoadError(null);
    setProducts(null);
    productApi.list().then(list => {
      setProducts(list);
      setS(cur => {
        const p = list.find(x => x.id === cur.productId) ?? list.find(x => x.category === 'Car') ?? list[0];
        if (!p) return cur;
        return { ...cur, productId: p.id, amount: clamp(cur.amount, p.minAmount, p.maxAmount), tenureMonths: clamp(cur.tenureMonths, p.minTenureMonths, p.maxTenureMonths) };
      });
    }).catch(e => setLoadError((e as Error).message));
  }, []);
  useEffect(loadProducts, [loadProducts]);

  const product = useMemo(() => products?.find(p => p.id === s.productId), [products, s.productId]);

  useEffect(() => {
    if (!product || debounced.productId !== product.id) return;
    if (debounced.salary + debounced.businessProfit <= 0) { setResult(null); setQuoteError('Enter your monthly salary or business profit to see your quote.'); return; }
    setBusy(true);
    eligibilityApi.assess({
      loanProductId: debounced.productId, requestedAmount: debounced.amount, tenureMonths: debounced.tenureMonths,
      monthlySalary: debounced.salary, monthlyBusinessProfit: debounced.businessProfit, existingMonthlyObligations: debounced.obligations,
    }).then(r => { setResult(r); setQuoteError(null); })
      .catch(e => setQuoteError((e as Error).message))
      .finally(() => setBusy(false));
  }, [debounced, product]);

  const selectProduct = (p: LoanProduct) =>
    setS(cur => ({ ...cur, productId: p.id, amount: clamp(cur.amount, p.minAmount, p.maxAmount), tenureMonths: clamp(cur.tenureMonths, p.minTenureMonths, p.maxTenureMonths) }));

  const apply = () => {
    const params = new URLSearchParams({ product: s.productId, amount: String(s.amount), tenure: String(s.tenureMonths), salary: String(s.salary), business: String(s.businessProfit), obligations: String(s.obligations) });
    const target = `/app/apply?${params}`;
    if (!user) navigate(`/register?next=${encodeURIComponent(target)}`);
    else if (user.role === 'Customer') navigate(target);
  };

  if (loadError) return <LoadError title="We couldn't load loan products" text="The calculator needs live product and KIBOR data. Please check your connection and try again." onRetry={loadProducts} />;
  if (!products) return <div className="calc2 calc2-skeleton" aria-busy="true"><div /><div /></div>;
  if (!products.length) return <LoadError title="No loan products are available" text="Products are being updated. Please check back shortly." onRetry={loadProducts} />;

  const amountStep = product && product.maxAmount > 10_000_000 ? 100_000 : product && product.maxAmount > 1_000_000 ? 50_000 : 10_000;
  const tenureChips = product ? [6, 12, 24, 36, 48, 60, 84, 120, 180, 240, 300].filter(m => m >= product.minTenureMonths && m <= product.maxTenureMonths) : [];
  const amountChips = product ? [0.1, 0.25, 0.5, 1].map(f => roundTo(product.minAmount + (product.maxAmount - product.minAmount) * f, amountStep)).filter((v, i, a) => a.indexOf(v) === i) : [];
  const principalShare = result && result.totalPayable > 0 ? (s.amount / result.totalPayable) * 100 : 0;
  const canApply = !!result?.isEligible && (!user || user.role === 'Customer');

  return (
    <div className="calc2">
      {/* ------------ Inputs ------------ */}
      <div className="calc2-inputs">
        <section className="calc2-step">
          <header><span className="calc2-num">1</span><div><h4>Choose a product</h4><p>Priced at today's KIBOR plus the product spread.</p></div></header>
          <div className="calc2-products">
            {products.map(p => (
              <button key={p.id} type="button" className={`calc2-product ${p.id === s.productId ? 'active' : ''}`} onClick={() => selectProduct(p)} aria-pressed={p.id === s.productId}>
                <span className={`product-icon product-icon-sm cat-${p.category}`}><CategoryIcon category={p.category} size={16} /></span>
                <span className="calc2-product-text"><b>{p.categoryLabel}</b><small>{pct(p.annualRate)} p.a.</small></span>
              </button>
            ))}
          </div>
        </section>

        {product && (
          <section className="calc2-step">
            <header><span className="calc2-num">2</span><div><h4>Loan details</h4><p>{product.name} · {money(product.minAmount)} – {money(product.maxAmount)}</p></div></header>
            <div className="calc2-field">
              <div className="calc2-field-head">
                <label htmlFor="calc-amount">Loan amount</label>
                <div className="calc2-amount-input"><span>PKR</span>
                  <input id="calc-amount" inputMode="numeric" value={num(s.amount)}
                    onChange={e => setS({ ...s, amount: Number(e.target.value.replace(/[^0-9]/g, '')) || 0 })}
                    onBlur={() => setS(cur => ({ ...cur, amount: clamp(cur.amount, product.minAmount, product.maxAmount) }))} />
                </div>
              </div>
              <input type="range" min={product.minAmount} max={product.maxAmount} step={amountStep} value={clamp(s.amount, product.minAmount, product.maxAmount)}
                onChange={e => setS({ ...s, amount: Number(e.target.value) })} aria-label="Loan amount"
                style={{ ['--fill' as string]: `${((clamp(s.amount, product.minAmount, product.maxAmount) - product.minAmount) / (product.maxAmount - product.minAmount || 1)) * 100}%` }} />
              <div className="calc2-chips">
                {amountChips.map(v => <button type="button" key={v} className={s.amount === v ? 'active' : ''} onClick={() => setS({ ...s, amount: v })}>{v >= 1_000_000 ? `${(v / 1_000_000).toFixed(v % 1_000_000 ? 1 : 0)}M` : `${Math.round(v / 1000)}K`}</button>)}
              </div>
              {(s.amount < product.minAmount || s.amount > product.maxAmount) && <span className="field-error">Enter an amount between {money(product.minAmount)} and {money(product.maxAmount)}.</span>}
            </div>
            <div className="calc2-field">
              <div className="calc2-field-head"><label>Repayment period</label><b>{tenure(s.tenureMonths)}</b></div>
              <div className="calc2-chips calc2-chips-tenure">
                {tenureChips.map(m => <button type="button" key={m} className={s.tenureMonths === m ? 'active' : ''} onClick={() => setS({ ...s, tenureMonths: m })}>{m % 12 === 0 ? `${m / 12} yr` : `${m} mo`}</button>)}
              </div>
              <input type="range" min={product.minTenureMonths} max={product.maxTenureMonths} step={product.maxTenureMonths > 120 ? 12 : 6} value={s.tenureMonths}
                onChange={e => setS({ ...s, tenureMonths: Number(e.target.value) })} aria-label="Repayment period in months"
                style={{ ['--fill' as string]: `${((s.tenureMonths - product.minTenureMonths) / (product.maxTenureMonths - product.minTenureMonths || 1)) * 100}%` }} />
            </div>
          </section>
        )}

        <section className="calc2-step">
          <header><span className="calc2-num">3</span><div><h4>Your monthly finances</h4><p>Used for the debt-burden test — nothing is stored.</p></div></header>
          <div className="calc2-money">
            <MoneyInput label="Net monthly salary" value={s.salary} onChange={v => setS({ ...s, salary: v })} />
            <MoneyInput label="Monthly business profit" value={s.businessProfit} onChange={v => setS({ ...s, businessProfit: v })} hint="80% counts as income" />
            <MoneyInput label="Existing monthly installments" value={s.obligations} onChange={v => setS({ ...s, obligations: v })} hint="Other loans & credit cards" />
          </div>
        </section>
      </div>

      {/* ------------ Result ------------ */}
      <aside className="calc2-result" aria-live="polite">
        {!result ? (
          <div className="calc2-empty">{quoteError ? <><Info size={20} /><p>{quoteError}</p></> : <><Spinner /> <p>Preparing your quote…</p></>}</div>
        ) : (
          <>
            <div className={`calc2-verdict ${result.isEligible ? 'ok' : 'err'}`}>
              {result.isEligible ? <BadgeCheck size={20} /> : <XCircle size={20} />}
              <div><b>{result.isEligible ? 'You are likely to qualify' : 'Not eligible as entered'}</b><p>{result.message}</p></div>
              {busy && <Spinner size={14} />}
            </div>

            <div className="calc2-emi">
              <div>
                <small>Monthly installment</small>
                <strong>{money(result.monthlyInstallment)}</strong>
                <span>for {tenure(s.tenureMonths)} at <b>{pct(result.annualRate)}</b> p.a.</span>
              </div>
              <Donut principalShare={principalShare} />
            </div>
            <div className="calc2-legend">
              <span><i className="p" /> Principal {money(s.amount)}</span>
              <span><i className="i" /> Interest {money(result.totalInterest)}</span>
            </div>

            <dl className="calc2-figures">
              <div><dt>Total payable</dt><dd>{money(result.totalPayable)}</dd></div>
              <div><dt>Processing fee</dt><dd>{money(result.processingFee)}</dd></div>
              <div><dt>Rate breakdown</dt><dd>{result.kiborTenor} KIBOR {pct(result.kiborRate)} + {pct(result.spread)}</dd></div>
              <div><dt>You could borrow up to</dt><dd>{money(result.maxEligibleAmount)}</dd></div>
            </dl>

            <div className="dbr">
              <div className="dbr-head"><span>Debt-burden ratio</span><b>{pct(result.debtBurdenRatioPercent, 1)} <small>/ {pct(result.debtBurdenLimitPercent, 0)} limit</small></b></div>
              <div className="dbr-track">
                <span className={`dbr-fill ${result.debtBurdenRatioPercent > result.debtBurdenLimitPercent ? 'over' : ''}`} style={{ width: `${Math.min(100, (result.debtBurdenRatioPercent / 60) * 100)}%` }} />
                <span className="dbr-limit" style={{ left: `${(result.debtBurdenLimitPercent / 60) * 100}%` }} />
              </div>
              <small>All installments ÷ qualifying income of {money(result.qualifyingMonthlyIncome)}</small>
            </div>

            {!result.isEligible && (result.suggestedTenureMonths || result.suggestedAmount) && (
              <div className="calc2-suggest">
                <Lightbulb size={18} />
                <div>
                  <b>Ways to qualify</b>
                  <div className="calc2-suggest-actions">
                    {result.suggestedTenureMonths && <button type="button" className="btn btn-outline btn-sm" onClick={() => setS({ ...s, tenureMonths: result.suggestedTenureMonths! })}>Extend to {tenure(result.suggestedTenureMonths)}</button>}
                    {result.suggestedAmount && <button type="button" className="btn btn-outline btn-sm" onClick={() => setS({ ...s, amount: result.suggestedAmount! })}>Borrow {money(result.suggestedAmount)}</button>}
                  </div>
                </div>
              </div>
            )}

            <div className="calc2-cta">
              {user && user.role !== 'Customer' ? (
                <p className="fineprint"><Info size={13} /> Staff accounts can't apply. Use this quote to advise customers.</p>
              ) : (
                <button type="button" className="btn btn-gold btn-lg btn-block" disabled={!canApply} onClick={apply}>
                  {user ? 'Apply for this loan' : 'Apply now — takes 3 minutes'} <ArrowRight size={18} />
                </button>
              )}
              <button type="button" className="btn btn-ghost btn-sm" onClick={() => window.print()}><Printer size={15} /> Print this quote</button>
            </div>

            <div className="calc2-next">
              <h5><ClipboardList size={15} /> What happens next</h5>
              <ol>
                <li><span>1</span>{user ? 'Confirm your details and upload documents' : 'Create your account (about 2 minutes)'}</li>
                <li><span>2</span>Two officers review your file independently</li>
                <li><span>3</span>Track the decision live on your dashboard</li>
              </ol>
              {product && (
                <>
                  <h5><FileText size={15} /> Documents you'll need</h5>
                  <ul>{documentsFor[product.category].map(d => <li key={d}><CheckCircle2 size={14} />{d}</li>)}</ul>
                </>
              )}
            </div>
            <p className="fineprint"><ShieldCheck size={13} /> Indicative quote using KIBOR dated {result.kiborEffectiveDate}. Your rate is locked when you submit and confirmed after document verification.</p>
          </>
        )}
      </aside>

      {/* ------------ Details ------------ */}
      {result && (
        <section className="calc2-details">
          <div className="calc2-tabs" role="tablist">
            <button role="tab" aria-selected={tab === 'compare'} className={tab === 'compare' ? 'active' : ''} onClick={() => setTab('compare')}><CalendarClock size={15} /> Compare repayment periods</button>
            <button role="tab" aria-selected={tab === 'yearly'} className={tab === 'yearly' ? 'active' : ''} onClick={() => setTab('yearly')}><Sparkles size={15} /> Year-by-year breakdown</button>
          </div>
          {tab === 'compare' ? (
            <div className="table-wrap">
              <table className="table calc2-table">
                <thead><tr><th>Period</th><th className="num">Monthly installment</th><th className="num">Total interest</th><th className="num">Total payable</th><th>Affordability</th><th /></tr></thead>
                <tbody>
                  {result.tenureOptions.map(o => (
                    <tr key={o.months} className={o.isSelected ? 'selected' : ''} onClick={() => setS({ ...s, tenureMonths: o.months })}>
                      <td><b>{tenure(o.months)}</b></td>
                      <td className="num strong">{money(o.monthlyInstallment)}</td>
                      <td className="num">{money(o.totalInterest)}</td>
                      <td className="num">{money(o.totalPayable)}</td>
                      <td>{o.isAffordable ? <span className="badge badge-ok"><i />Within budget</span> : <span className="badge badge-err"><i />Over limit</span>}</td>
                      <td className="num">{o.isSelected ? <span className="calc2-selected">Selected</span> : <button type="button" className="btn btn-ghost btn-sm">Choose</button>}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : (
            <div className="calc2-years">
              {result.yearlyBreakdown.map(y => {
                const total = y.principalPaid + y.interestPaid;
                return (
                  <div key={y.year} className="calc2-year">
                    <span className="calc2-year-label">Year {y.year}</span>
                    <span className="calc2-year-bar"><i className="p" style={{ width: `${(y.principalPaid / total) * 100}%` }} /><i className="i" style={{ width: `${(y.interestPaid / total) * 100}%` }} /></span>
                    <span className="calc2-year-vals"><b>{money(y.principalPaid)}</b> principal · {money(y.interestPaid)} interest</span>
                    <span className="calc2-year-bal">Balance {money(y.closingBalance)}</span>
                  </div>
                );
              })}
            </div>
          )}
        </section>
      )}
    </div>
  );
}

function Donut({ principalShare }: { principalShare: number }) {
  const c = 2 * Math.PI * 38;
  return (
    <svg viewBox="0 0 96 96" className="calc2-donut" aria-hidden>
      <circle cx="48" cy="48" r="38" className="i" />
      <circle cx="48" cy="48" r="38" className="p" strokeDasharray={`${(principalShare / 100) * c} ${c}`} transform="rotate(-90 48 48)" />
      <text x="48" y="46" textAnchor="middle">{Math.round(principalShare)}%</text>
      <text x="48" y="60" textAnchor="middle" className="sub">principal</text>
    </svg>
  );
}

export function MoneyInput({ label, value, onChange, hint, error }: { label: string; value: number; onChange: (v: number) => void; hint?: string; error?: string }) {
  return (
    <label className={`field ${error ? 'has-error' : ''}`}>
      <span className="field-label">{label}</span>
      <div className="input-affix">
        <span>PKR</span>
        <input inputMode="numeric" value={value ? num(value) : ''} placeholder="0"
          onChange={e => onChange(Number(e.target.value.replace(/[^0-9]/g, '')) || 0)} />
      </div>
      {error ? <span className="field-error">{error}</span> : hint ? <span className="field-hint">{hint}</span> : null}
    </label>
  );
}
