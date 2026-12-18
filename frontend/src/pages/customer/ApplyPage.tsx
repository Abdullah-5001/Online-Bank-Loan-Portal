import { useEffect, useMemo, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { ArrowLeft, ArrowRight, Check, CheckCircle2, ShieldCheck, XCircle } from 'lucide-react';
import { applicationApi, eligibilityApi, productApi } from '../../api/endpoints';
import type { DocumentInfo, EligibilityResult, LoanProduct } from '../../api/types';
import { CategoryIcon } from '../../components/brand';
import { MoneyInput } from '../../components/EligibilityCalculator';
import { AttachmentHint, DocumentUploader } from '../../components/loan';
import { useToast } from '../../components/toast';
import { Alert, Card, Field, KeyValue, PageHeader, PageLoader, Spinner } from '../../components/ui';
import { useDebounced } from '../../lib/hooks';
import { money, pct, tenure } from '../../lib/format';

const steps = ['Product & amount', 'Income & eligibility', 'Documents', 'Review & submit'];

export default function ApplyPage() {
  const [params] = useSearchParams();
  const navigate = useNavigate();
  const toast = useToast();
  const [products, setProducts] = useState<LoanProduct[] | null>(null);
  const [step, setStep] = useState(0);
  const [productId, setProductId] = useState(params.get('product') ?? '');
  const [amount, setAmount] = useState(Number(params.get('amount')) || 0);
  const [months, setMonths] = useState(Number(params.get('tenure')) || 0);
  const [purpose, setPurpose] = useState('');
  const [salary, setSalary] = useState(Number(params.get('salary')) || 0);
  const [business, setBusiness] = useState(Number(params.get('business')) || 0);
  const [obligations, setObligations] = useState(Number(params.get('obligations')) || 0);
  const [docs, setDocs] = useState<DocumentInfo[]>([]);
  const [agreed, setAgreed] = useState(false);
  const [assessment, setAssessment] = useState<EligibilityResult | null>(null);
  const [assessError, setAssessError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);
  const [submitError, setSubmitError] = useState<string | null>(null);

  useEffect(() => { productApi.list().then(setProducts).catch(() => setProducts([])); }, []);
  const product = useMemo(() => products?.find(p => p.id === productId), [products, productId]);

  useEffect(() => {
    if (!product) return;
    setAmount(a => (a >= product.minAmount && a <= product.maxAmount ? a : product.minAmount * 2 <= product.maxAmount ? product.minAmount * 2 : product.minAmount));
    setMonths(m => (m >= product.minTenureMonths && m <= product.maxTenureMonths ? m : Math.min(product.maxTenureMonths, Math.max(product.minTenureMonths, 36))));
  }, [product]);

  const quoteInput = useDebounced({ productId, amount, months, salary, business, obligations }, 350);
  useEffect(() => {
    if (!quoteInput.productId || quoteInput.amount <= 0 || quoteInput.months <= 0 || quoteInput.salary + quoteInput.business <= 0) { setAssessment(null); return; }
    eligibilityApi.assess({ loanProductId: quoteInput.productId, requestedAmount: quoteInput.amount, tenureMonths: quoteInput.months,
      monthlySalary: quoteInput.salary, monthlyBusinessProfit: quoteInput.business, existingMonthlyObligations: quoteInput.obligations })
      .then(r => { setAssessment(r); setAssessError(null); })
      .catch(e => { setAssessment(null); setAssessError((e as Error).message); });
  }, [quoteInput]);

  const hasId = docs.some(d => d.documentType === 'IdentityCard');
  const hasIncome = docs.some(d => d.documentType === 'SalarySlip' || d.documentType === 'FinancialStatement');
  const amountOk = !!product && amount >= product.minAmount && amount <= product.maxAmount && months >= product.minTenureMonths && months <= product.maxTenureMonths;
  const canNext = [amountOk, !!assessment?.isEligible, hasId && hasIncome, agreed][step];

  const submit = async () => {
    setSubmitting(true);
    setSubmitError(null);
    try {
      const app = await applicationApi.submit({ loanProductId: productId, requestedAmount: amount, tenureMonths: months, purpose,
        monthlySalary: salary, monthlyBusinessProfit: business, existingMonthlyObligations: obligations, documentIds: docs.map(d => d.id) });
      toast(`Application ${app.summary.referenceNumber} submitted successfully.`);
      navigate(`/app/applications/${app.summary.id}`, { replace: true });
    } catch (e) {
      setSubmitError((e as Error).message);
    } finally {
      setSubmitting(false);
    }
  };

  if (!products) return <PageLoader />;

  return (
    <>
      <PageHeader eyebrow="New application" title="Apply for financing" subtitle="Your rate is locked to today's KIBOR plus the product spread when you submit." />
      <ol className="wizard-bar">
        {steps.map((s, i) => (
          <li key={s} className={i < step ? 'done' : i === step ? 'current' : ''}><span>{i < step ? <Check size={13} /> : i + 1}</span>{s}</li>
        ))}
      </ol>

      <div className="apply-grid">
        <div className="apply-main">
          {step === 0 && (
            <Card title="Choose a product">
              <div className="product-picker">
                {products.map(p => (
                  <button key={p.id} className={`picker-item ${p.id === productId ? 'active' : ''}`} onClick={() => setProductId(p.id)}>
                    <span className={`product-icon cat-${p.category}`}><CategoryIcon category={p.category} size={18} /></span>
                    <span><b>{p.name}</b><small>{pct(p.annualRate)} p.a. · up to {money(p.maxAmount)}</small></span>
                    {p.id === productId && <CheckCircle2 size={18} className="picker-check" />}
                  </button>
                ))}
              </div>
              {product && (
                <div className="form-grid mt">
                  <MoneyInput label="Amount required" value={amount} onChange={setAmount}
                    error={amount && (amount < product.minAmount || amount > product.maxAmount) ? `Between ${money(product.minAmount)} and ${money(product.maxAmount)}` : undefined}
                    hint={`${money(product.minAmount)} – ${money(product.maxAmount)}`} />
                  <Field label="Tenure (months)" hint={`${product.minTenureMonths} – ${product.maxTenureMonths} months`}
                    error={months && (months < product.minTenureMonths || months > product.maxTenureMonths) ? 'Outside product limits' : undefined}>
                    <input type="number" min={product.minTenureMonths} max={product.maxTenureMonths} value={months || ''} onChange={e => setMonths(Number(e.target.value))} />
                  </Field>
                  <Field label="Purpose of financing" hint="e.g. Toyota Yaris 2025, shop renovation" className="span-2">
                    <input value={purpose} maxLength={300} onChange={e => setPurpose(e.target.value)} />
                  </Field>
                </div>
              )}
            </Card>
          )}

          {step === 1 && (
            <Card title="Income & obligations" subtitle="Declare monthly figures; officers will verify them against your documents.">
              <div className="form-grid">
                <MoneyInput label="Monthly salary (net)" value={salary} onChange={setSalary} />
                <MoneyInput label="Monthly business profit" value={business} onChange={setBusiness} hint="80% is recognised as qualifying income" />
                <MoneyInput label="Existing monthly installments" value={obligations} onChange={setObligations} hint="All other loans, leases and credit cards" />
              </div>
              {assessError && <Alert>{assessError}</Alert>}
              {assessment && (
                <div className={`verdict mt ${assessment.isEligible ? 'ok' : 'err'}`}>
                  {assessment.isEligible ? <CheckCircle2 size={20} /> : <XCircle size={20} />}
                  <div><b>{assessment.isEligible ? 'Eligible for this request' : 'Adjust your request'}</b><p>{assessment.message}</p></div>
                </div>
              )}
              {assessment && !assessment.isEligible && assessment.maxEligibleAmount >= (product?.minAmount ?? 0) && (
                <button className="btn btn-outline mt" onClick={() => { setAmount(Math.floor(assessment.maxEligibleAmount / 1000) * 1000); }}>
                  Use the maximum eligible amount ({money(Math.floor(assessment.maxEligibleAmount / 1000) * 1000)})
                </button>
              )}
            </Card>
          )}

          {step === 2 && (
            <Card title="Supporting documents" subtitle="Files are checked for type, encrypted with AES-256 and stored securely.">
              <AttachmentHint />
              <DocumentUploader value={docs} onChange={setDocs} />
              <ul className="checklist mt">
                <li className={hasId ? 'ok' : ''}>{hasId ? <CheckCircle2 size={16} /> : <span className="dot-empty" />} CNIC / identity card</li>
                <li className={hasIncome ? 'ok' : ''}>{hasIncome ? <CheckCircle2 size={16} /> : <span className="dot-empty" />} Salary slip or bank statement</li>
              </ul>
            </Card>
          )}

          {step === 3 && product && assessment && (
            <Card title="Review your application">
              <KeyValue items={[
                ['Product', product.name], ['Amount', money(amount)], ['Tenure', tenure(months)], ['Purpose', purpose || '—'],
                ['Annual rate', `${pct(assessment.annualRate)} (${assessment.kiborTenor} KIBOR ${pct(assessment.kiborRate)} + ${pct(assessment.spread)})`],
                ['Monthly installment', money(assessment.monthlyInstallment)], ['Total payable', money(assessment.totalPayable)],
                ['Processing fee', money(assessment.processingFee)], ['Debt-burden ratio', pct(assessment.debtBurdenRatioPercent, 1)],
                ['Documents', `${docs.length} attached`],
              ]} />
              <label className="consent">
                <input type="checkbox" checked={agreed} onChange={e => setAgreed(e.target.checked)} />
                <span>I confirm the information provided is accurate and authorise Harbor Bank to verify it. I understand the rate is floating and
                  is fixed to the KIBOR published on the submission date for this application.</span>
              </label>
              {submitError && <Alert>{submitError}</Alert>}
            </Card>
          )}

          <div className="wizard-actions">
            {step > 0 ? <button className="btn btn-ghost" onClick={() => setStep(step - 1)}><ArrowLeft size={16} /> Back</button> : <span />}
            {step < 3
              ? <button className="btn btn-primary" disabled={!canNext} onClick={() => setStep(step + 1)}>Continue <ArrowRight size={16} /></button>
              : <button className="btn btn-primary" disabled={!canNext || submitting} onClick={submit}>{submitting ? <Spinner /> : <ShieldCheck size={16} />} Submit application</button>}
          </div>
        </div>

        <aside className="apply-side">
          <div className="quote-card">
            <small>Estimated installment</small>
            <strong>{assessment ? money(assessment.monthlyInstallment) : '—'}</strong>
            <span>{product ? `${product.name} · ${tenure(months || product.minTenureMonths)}` : 'Select a product'}</span>
            {assessment && (
              <dl>
                <div><dt>Rate</dt><dd>{pct(assessment.annualRate)}</dd></div>
                <div><dt>Total interest</dt><dd>{money(assessment.totalInterest)}</dd></div>
                <div><dt>Total payable</dt><dd>{money(assessment.totalPayable)}</dd></div>
                <div><dt>Max eligible</dt><dd>{money(assessment.maxEligibleAmount)}</dd></div>
              </dl>
            )}
          </div>
          <p className="fineprint"><ShieldCheck size={13} /> Two independent officers review every application. You can follow each step on your dashboard.</p>
        </aside>
      </div>
    </>
  );
}
