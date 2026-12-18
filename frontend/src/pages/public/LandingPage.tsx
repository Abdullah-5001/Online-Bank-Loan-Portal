import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { Link, useOutletContext } from 'react-router-dom';
import {
  ArrowRight, ArrowUpRight, BadgeCheck, CheckCircle2, ChevronDown, Eye, FileLock2, Fingerprint, Gauge, Landmark,
  LineChart, Lock, ShieldCheck, Sparkles, TrendingDown, UserCheck, Users2,
} from 'lucide-react';
import { kiborApi, productApi } from '../../api/endpoints';
import type { KiborHistoryPoint, KiborSheet, LoanProduct } from '../../api/types';
import { CategoryIcon } from '../../components/brand';
import { EligibilityCalculator } from '../../components/EligibilityCalculator';
import { LoadError } from '../../components/ServiceStatus';
import { KiborChart } from '../../components/charts';
import { CountUp, Reveal, RotatingWords, useParallax } from '../../lib/motion';
import { date, emi, money, pct, tenure } from '../../lib/format';

export default function LandingPage() {
  const { sheet } = useOutletContext<{ sheet: KiborSheet | null }>();
  const [products, setProducts] = useState<LoanProduct[]>([]);
  const [productsState, setProductsState] = useState<'loading' | 'ready' | 'error'>('loading');
  const [history, setHistory] = useState<KiborHistoryPoint[]>([]);
  const loadProducts = useCallback(() => {
    setProductsState('loading');
    productApi.list().then(list => { setProducts(list); setProductsState('ready'); }).catch(() => setProductsState('error'));
  }, []);
  useEffect(() => {
    loadProducts();
    kiborApi.history(365, 'OneYear').then(setHistory).catch(() => undefined);
  }, [loadProducts]);

  const lowest = products.length ? Math.min(...products.map(p => p.annualRate)) : 0;
  const maxAmount = products.length ? Math.max(...products.map(p => p.maxAmount)) : 0;
  const longest = products.length ? Math.max(...products.map(p => p.maxTenureMonths)) : 0;
  const home = products.find(p => p.category === 'House') ?? products[0];

  return (
    <div className="lp">
      <Hero sheet={sheet} lowest={lowest} home={home} history={history} />
      <KiborMarquee sheet={sheet} />

      <section className="lp-stats">
        <div className="wrap lp-stats-grid">
          <Stat label="Rates from, per annum" value={<CountUp value={lowest} decimals={2} suffix="%" />} />
          <Stat label="Maximum financing" value={<CountUp value={maxAmount / 1_000_000} prefix="PKR " suffix="M" />} />
          <Stat label="Longest tenure" value={<CountUp value={longest / 12} suffix=" yrs" />} />
          <Stat label="Independent reviewers per file" value={<CountUp value={2} />} />
        </div>
      </section>

      <ProductsSection products={products} state={productsState} onRetry={loadProducts} />
      <HowItWorks />

      <section className="lp-section lp-calc" id="calculator">
        <div className="lp-calc-glow" aria-hidden />
        <div className="wrap">
          <Reveal className="lp-head lp-head-light">
            <span className="lp-kicker"><Gauge size={14} /> Eligibility in real time</span>
            <h2>Know your numbers <em>before</em> you apply.</h2>
            <p>Move the sliders and watch the quote update live — priced on today's KIBOR and tested against the same 40% debt-burden rule our officers use.</p>
          </Reveal>
          <Reveal variant="scale" delay={120}><EligibilityCalculator /></Reveal>
        </div>
      </section>

      <WhyHarbor sheet={sheet} />

      <section className="lp-section">
        <div className="wrap lp-rates">
          <Reveal className="lp-rates-copy" variant="left">
            <span className="lp-kicker"><LineChart size={14} /> Benchmark-linked pricing</span>
            <h2>Rates move. <em>Yours doesn't.</em></h2>
            <p>Every product is priced as KIBOR plus a published spread. The moment you submit, we lock that day's benchmark into your application — later market moves never change your installment.</p>
            <ul className="lp-checks">
              <li><CheckCircle2 size={18} /> Daily KIBOR sheet published by the bank</li>
              <li><CheckCircle2 size={18} /> Spread shown on every product, no hidden margins</li>
              <li><CheckCircle2 size={18} /> Rate, date and spread recorded on your loan</li>
            </ul>
            <Link to="/rates" className="btn btn-outline btn-lg">See the full rate sheet <ArrowRight size={17} /></Link>
          </Reveal>
          <Reveal className="lp-rates-chart" variant="right" delay={100}>
            <div className="lp-chart-card">
              <div className="lp-chart-head">
                <div><small>1-Year KIBOR · offer</small><b>{sheet?.rates.find(r => r.tenor === 'OneYear') ? pct(sheet.rates.find(r => r.tenor === 'OneYear')!.offer) : '—'}</b></div>
                <span className="lp-pill-down"><TrendingDown size={14} /> 12-month trend</span>
              </div>
              {history.length > 1 ? <KiborChart points={history} tenors={['OneYear']} /> : <div className="lp-chart-skeleton" />}
            </div>
          </Reveal>
        </div>
      </section>

      <Faq />

      <section className="lp-cta">
        <div className="wrap">
          <Reveal variant="scale" className="lp-cta-card">
            <div className="lp-cta-orb" aria-hidden />
            <div>
              <h2>Your next chapter, <em>financed with clarity.</em></h2>
              <p>Open an account in under three minutes. Check eligibility, upload documents securely and follow every step of your review.</p>
            </div>
            <div className="lp-cta-actions">
              <Link to="/register" className="btn btn-gold btn-lg">Open an account <ArrowRight size={18} /></Link>
              <Link to="/calculator" className="btn btn-glass btn-lg">Try the calculator</Link>
            </div>
          </Reveal>
        </div>
      </section>
    </div>
  );
}

/* ---------------- Hero ---------------- */

function Hero({ sheet, lowest, home, history }: { sheet: KiborSheet | null; lowest: number; home?: LoanProduct; history: KiborHistoryPoint[] }) {
  const ref = useParallax<HTMLElement>();
  const oneYear = sheet?.rates.find(r => r.tenor === 'OneYear');
  const amount = 15_000_000, months = 240;
  const installment = home ? emi(amount, home.annualRate, months) : 0;
  const spark = useMemo(() => {
    const pts = history.slice(-60).map(h => h.offer);
    if (pts.length < 2) return '';
    const min = Math.min(...pts), max = Math.max(...pts);
    return pts.map((v, i) => `${(i / (pts.length - 1)) * 120},${36 - ((v - min) / (max - min || 1)) * 32}`).join(' ');
  }, [history]);

  return (
    <section className="lp-hero" ref={ref}>
      <div className="lp-hero-bg" aria-hidden>
        <span className="aurora a1" /><span className="aurora a2" /><span className="aurora a3" />
        <span className="lp-grid" />
      </div>
      <div className="wrap lp-hero-grid">
        <div className="lp-hero-copy">
          <span className="lp-badge"><span className="lp-badge-dot" /> Live KIBOR pricing{sheet?.effectiveDate ? ` · ${date(sheet.effectiveDate)}` : ''}</span>
          <h1>
            Your next <RotatingWords words={['home', 'car', 'business', 'property', 'bike']} />
            <br />financed with <em>total clarity.</em>
          </h1>
          <p className="lp-lead">
            Transparent KIBOR-linked loans with an instant eligibility check, encrypted document upload and an independent
            two-officer review you can follow in real time.
          </p>
          <div className="lp-hero-actions">
            <Link to="/calculator" className="btn btn-gold btn-xl">Check eligibility in 60 seconds <ArrowRight size={18} /></Link>
            <Link to="/products" className="btn btn-glass btn-xl">Explore products</Link>
          </div>
          <ul className="lp-hero-facts">
            <li><Sparkles size={16} /> From <b>{lowest ? pct(lowest) : '—'}</b> p.a.</li>
            <li><Users2 size={16} /> Two-officer approval</li>
            <li><Lock size={16} /> AES-256 encrypted</li>
          </ul>
        </div>

        <div className="lp-hero-visual" aria-label="Example loan offer">
          <div className="lp-card lp-offer">
            <div className="lp-offer-head">
              <span className="lp-offer-icon"><CategoryIcon category="House" size={20} /></span>
              <div><small>Your offer</small><b>{home?.name ?? 'Harbor Home Finance'}</b></div>
              <span className="lp-status"><CheckCircle2 size={14} /> Approved</span>
            </div>
            <div className="lp-offer-amount">
              <small>Financing amount</small>
              <strong>{money(amount)}</strong>
              <div className="lp-offer-bar"><span /></div>
            </div>
            <div className="lp-offer-grid">
              <div><small>Monthly installment</small><b>{installment ? money(installment) : '—'}</b></div>
              <div><small>Rate · locked</small><b>{home ? pct(home.annualRate) : '—'}</b></div>
              <div><small>Tenure</small><b>{tenure(months)}</b></div>
              <div><small>Benchmark</small><b>1Y KIBOR + {home ? pct(home.spread) : '—'}</b></div>
            </div>
            <div className="lp-offer-officers">
              <span className="lp-officer"><UserCheck size={14} /> Officer 1 approved</span>
              <span className="lp-officer d2"><UserCheck size={14} /> Officer 2 approved</span>
            </div>
          </div>

          <div className="lp-card lp-float lp-float-kibor">
            <div className="lp-float-row"><small>1Y KIBOR</small><span className="lp-down"><TrendingDown size={12} /> easing</span></div>
            <b>{oneYear ? pct(oneYear.offer) : '—'}</b>
            {spark && <svg viewBox="0 0 120 38" className="lp-spark"><polyline points={spark} /></svg>}
          </div>

          <div className="lp-card lp-float lp-float-lock">
            <span className="lp-lock-icon"><FileLock2 size={18} /></span>
            <div><b>CNIC_Front.pdf</b><small>Encrypted · AES-256-GCM</small></div>
          </div>

          <div className="lp-card lp-float lp-float-dbr">
            <svg viewBox="0 0 44 44" className="lp-ring"><circle cx="22" cy="22" r="18" /><circle cx="22" cy="22" r="18" className="fill" /></svg>
            <div><small>Debt-burden</small><b>32% <span>of 40%</span></b></div>
          </div>
        </div>
      </div>
      <a href="#products" className="lp-scroll-cue" aria-label="Scroll to products"><ChevronDown size={18} /></a>
    </section>
  );
}

function KiborMarquee({ sheet }: { sheet: KiborSheet | null }) {
  if (!sheet?.rates.length) return (
    <div className="lp-marquee lp-marquee-empty"><span><Landmark size={14} /> Live KIBOR rates are temporarily unavailable — <Link to="/rates">view the rate sheet</Link></span></div>
  );
  const items = [...sheet.rates, ...sheet.rates];
  return (
    <div className="lp-marquee" aria-label="Current KIBOR rates">
      <div className="lp-marquee-track">
        {[0, 1].map(k => (
          <div className="lp-marquee-group" key={k} aria-hidden={k === 1}>
            <span className="lp-marquee-title"><Landmark size={14} /> KIBOR {date(sheet.effectiveDate)}</span>
            {items.map((r, i) => (
              <span key={`${r.tenor}-${i}`} className="lp-marquee-item">
                {r.tenorLabel} <b>{r.offer.toFixed(2)}%</b>
                {r.changeBps ? <em className={r.changeBps < 0 ? 'down' : 'up'}>{r.changeBps > 0 ? '▲' : '▼'} {Math.abs(r.changeBps).toFixed(0)}bp</em> : null}
              </span>
            ))}
          </div>
        ))}
      </div>
    </div>
  );
}

const Stat = ({ label, value }: { label: string; value: ReactNode }) => (
  <Reveal className="lp-stat"><strong>{value}</strong><span className="lp-stat-label">{label}</span></Reveal>
);

/* ---------------- Products ---------------- */

function ProductsSection({ products, state, onRetry }: { products: LoanProduct[]; state: 'loading' | 'ready' | 'error'; onRetry: () => void }) {
  return (
    <section className="lp-section" id="products">
      <div className="wrap">
        <Reveal className="lp-head">
          <span className="lp-kicker"><Sparkles size={14} /> Loan products</span>
          <h2>Financing for <em>every chapter</em> of life.</h2>
          <p>Six products, one honest pricing model. Pick what fits and see your exact installment instantly.</p>
        </Reveal>
        {state === 'error' || (state === 'ready' && !products.length) ? (
          <LoadError title={state === 'error' ? "We couldn't load our loan products" : 'No products are published right now'}
            text={state === 'error' ? 'Our rates service did not respond. This usually resolves in a few seconds.' : 'Our product team is updating pricing. Please check back shortly.'}
            onRetry={onRetry} />
        ) : (
        <div className="lp-products">
          {(products.length ? products : Array.from({ length: 6 }, () => null)).map((p, i) => (
            <Reveal key={p?.id ?? i} delay={i * 70} className={`lp-product ${i === 0 ? 'lp-product-feature' : ''}`}>
              {p ? (
                <Link to={`/calculator?product=${p.id}`} className={`lp-product-inner tone-${p.category}`}>
                  <div className="lp-product-top">
                    <span className="lp-product-icon"><CategoryIcon category={p.category} size={22} /></span>
                    <span className="lp-product-cat">{p.categoryLabel}</span>
                  </div>
                  <h3>{p.name}</h3>
                  <p>{p.description}</p>
                  <div className="lp-product-rate"><strong>{pct(p.annualRate)}</strong><span>p.a. · {p.kiborTenorLabel} KIBOR + {pct(p.spread)}</span></div>
                  <div className="lp-product-meta">
                    <span>Up to <b>{money(p.maxAmount)}</b></span>
                    <span><b>{tenure(p.maxTenureMonths)}</b> max</span>
                  </div>
                  <span className="lp-product-go">Check eligibility <ArrowUpRight size={16} /></span>
                </Link>
              ) : <div className="lp-product-inner lp-skeleton" />}
            </Reveal>
          ))}
        </div>
        )}
      </div>
    </section>
  );
}

/* ---------------- How it works ---------------- */

const steps = [
  { icon: <Gauge size={22} />, title: 'Check eligibility', text: 'Instant quote using today\'s KIBOR and the 40% debt-burden test — no paperwork.' },
  { icon: <Fingerprint size={22} />, title: 'Apply & upload', text: 'A 4-step application. CNIC and income documents are encrypted the moment they arrive.' },
  { icon: <Users2 size={22} />, title: 'Dual review', text: 'Two officers assess your file independently. Both must approve — no single point of failure.' },
  { icon: <BadgeCheck size={22} />, title: 'Track & repay', text: 'Live status timeline, a full amortization schedule and receipt-backed repayments.' },
];

function HowItWorks() {
  return (
    <section className="lp-section lp-how">
      <div className="wrap">
        <Reveal className="lp-head lp-head-center">
          <span className="lp-kicker"><Sparkles size={14} /> How it works</span>
          <h2>From first quote to final installment.</h2>
          <p>A clear, four-step journey with no surprises along the way.</p>
        </Reveal>
        <ol className="lp-steps">
          {steps.map((s, i) => (
            <Reveal as="li" key={s.title} delay={i * 120} className="lp-step">
              <span className="lp-step-num">0{i + 1}</span>
              <span className="lp-step-icon">{s.icon}</span>
              <h3>{s.title}</h3>
              <p>{s.text}</p>
            </Reveal>
          ))}
        </ol>
      </div>
    </section>
  );
}

/* ---------------- Why Harbor (bento) ---------------- */

function WhyHarbor({ sheet }: { sheet: KiborSheet | null }) {
  const oneYear = sheet?.rates.find(r => r.tenor === 'OneYear');
  return (
    <section className="lp-section">
      <div className="wrap">
        <Reveal className="lp-head">
          <span className="lp-kicker"><ShieldCheck size={14} /> Why Harbor</span>
          <h2>Built like a bank. <em>Designed for people.</em></h2>
          <p>Every safeguard a regulator expects — presented in a way that's easy to understand.</p>
        </Reveal>
        <div className="lp-bento">
          <Reveal className="lp-tile lp-tile-wide lp-tile-dark" delay={0}>
            <span className="lp-tile-icon"><Users2 size={20} /></span>
            <h3>Four-eyes approval on every loan</h3>
            <p>Two officers review independently and can't see each other's decision until both have voted. Any rejection stops the loan; a revision request tells you exactly what to fix.</p>
            <div className="lp-vote">
              <div className="lp-vote-card"><span className="lp-avatar">O1</span><div><b>Officer · Slot 1</b><small>Income verified</small></div><CheckCircle2 size={18} /></div>
              <div className="lp-vote-plus">+</div>
              <div className="lp-vote-card"><span className="lp-avatar g">O2</span><div><b>Officer · Slot 2</b><small>Documents verified</small></div><CheckCircle2 size={18} /></div>
              <div className="lp-vote-eq">=</div>
              <div className="lp-vote-result"><BadgeCheck size={18} /> Approved</div>
            </div>
          </Reveal>
          <Reveal className="lp-tile" delay={80}>
            <span className="lp-tile-icon"><Lock size={20} /></span>
            <h3>Bank-grade privacy</h3>
            <p>AES-256-GCM encryption at rest, integrity checks on every read, short-lived sessions and automatic lockout.</p>
            <div className="lp-cipher" aria-hidden>9f3a·c1e8·77b0·4d2f·a91c·e6b3·05d7·8f4a</div>
          </Reveal>
          <Reveal className="lp-tile" delay={120}>
            <span className="lp-tile-icon"><Landmark size={20} /></span>
            <h3>Transparent pricing</h3>
            <p>One formula for every product — nothing hidden.</p>
            <div className="lp-formula">
              <span><small>KIBOR</small><b>{oneYear ? pct(oneYear.offer) : '—'}</b></span><i>+</i>
              <span><small>Spread</small><b>2.75%</b></span><i>=</i>
              <span className="hl"><small>Your rate</small><b>{oneYear ? pct(oneYear.offer + 2.75) : '—'}</b></span>
            </div>
          </Reveal>
          <Reveal className="lp-tile" delay={160}>
            <span className="lp-tile-icon"><Eye size={20} /></span>
            <h3>Track every step</h3>
            <p>A live timeline shows when your file was submitted, assigned, reviewed and approved.</p>
            <div className="lp-mini-steps"><span className="done" /><span className="done" /><span className="cur" /><span /></div>
          </Reveal>
          <Reveal className="lp-tile" delay={200}>
            <span className="lp-tile-icon"><Gauge size={20} /></span>
            <h3>Responsible lending</h3>
            <p>Installments stay within 40% of qualifying income — inside the SBP 50% debt-burden cap.</p>
            <div className="lp-gauge"><span style={{ width: '64%' }} /><i style={{ left: '80%' }} /></div>
          </Reveal>
        </div>
      </div>
    </section>
  );
}

/* ---------------- FAQ ---------------- */

const faqs = [
  { q: 'How is my interest rate calculated?', a: 'Each product is priced as the KIBOR offer rate for its benchmark tenor plus a published bank spread. The rate on the day you submit is locked into your application.' },
  { q: 'How much can I borrow?', a: 'Your total monthly installments (including existing loans) can be up to 40% of your qualifying income — salary plus 80% of declared business profit — subject to each product\'s limits.' },
  { q: 'What documents do I need?', a: 'A copy of your CNIC and either a recent salary slip or a bank statement. Business or property documents help for business and property finance.' },
  { q: 'Who reviews my application?', a: 'An administrator assigns two independent loan officers. Both must approve. If either requests a revision you\'ll see their note and can upload updated documents.' },
  { q: 'How are my documents protected?', a: 'Files are type-checked, encrypted with AES-256-GCM, stored under random names and only decrypted in memory for you and the officers assigned to your file.' },
];

function Faq() {
  const [open, setOpen] = useState<number | null>(0);
  return (
    <section className="lp-section lp-faq-section">
      <div className="wrap lp-faq">
        <Reveal className="lp-head" variant="left">
          <span className="lp-kicker"><Sparkles size={14} /> FAQ</span>
          <h2>Questions, <em>answered.</em></h2>
          <p>Still curious? The eligibility calculator shows exactly how each rule applies to you.</p>
          <Link to="/calculator" className="btn btn-primary btn-lg">Open the calculator <ArrowRight size={17} /></Link>
        </Reveal>
        <div className="lp-faq-list">
          {faqs.map((f, i) => (
            <Reveal key={f.q} delay={i * 60} className={`lp-faq-item ${open === i ? 'open' : ''}`}>
              <button onClick={() => setOpen(open === i ? null : i)} aria-expanded={open === i}>
                <span>{f.q}</span><ChevronDown size={18} />
              </button>
              <div className="lp-faq-answer"><p>{f.a}</p></div>
            </Reveal>
          ))}
        </div>
      </div>
    </section>
  );
}
