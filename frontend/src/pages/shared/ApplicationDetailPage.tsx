import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { ArrowLeft, CheckCircle2, Gavel, RefreshCcw, ShieldAlert, Upload, UserCheck, XCircle } from 'lucide-react';
import { applicationApi, userApi } from '../../api/endpoints';
import type { ApplicationDetail, DocumentInfo, OfficerDecision, OfficerWorkload, Schedule } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { CategoryIcon } from '../../components/brand';
import { DocumentList, DocumentUploader, ReviewSlots, ScheduleTable, StatusStepper, Timeline } from '../../components/loan';
import { useToast } from '../../components/toast';
import { Alert, Card, Field, KeyValue, Modal, PageLoader, Segmented, Spinner, StatusBadge } from '../../components/ui';
import { MoneyInput } from '../../components/EligibilityCalculator';
import { date, money, pct, tenure, todayPk } from '../../lib/format';
import { useAsync } from '../../lib/hooks';

export default function ApplicationDetailPage() {
  const { id } = useParams();
  const { user } = useAuth();
  const { data: app, setData, loading, error } = useAsync(() => applicationApi.get(id!), [id]);
  const [schedule, setSchedule] = useState<Schedule | null>(null);
  const [tab, setTab] = useState<'overview' | 'schedule' | 'payments'>('overview');
  const [assigning, setAssigning] = useState(false);
  const [paying, setPaying] = useState(false);

  useEffect(() => { if (tab === 'schedule' && !schedule && id) applicationApi.schedule(id).then(setSchedule).catch(() => undefined); }, [tab, schedule, id]);

  if (loading) return <PageLoader />;
  if (error || !app) return <Alert>{error ?? 'Application not found.'}</Alert>;

  const s = app.summary;
  const isStaff = user!.role !== 'Customer';
  const back = user!.role === 'Customer' ? '/app/dashboard' : user!.role === 'LoanOfficer' ? '/app/reviews' : '/app/admin/applications';
  const paidCount = schedule ? schedule.rows.filter((_, i) => schedule.rows.slice(0, i + 1).reduce((t, r) => t + r.installment, 0) <= s.totalPaid + 0.01).length : 0;
  const revisionNote = app.reviews.find(r => r.decision === 'RequiresRevision')?.comments;

  return (
    <>
      <Link to={back} className="back-link"><ArrowLeft size={15} /> Back</Link>
      <div className="detail-head">
        <span className={`product-icon product-icon-lg cat-${s.category}`}><CategoryIcon category={s.category} size={22} /></span>
        <div>
          <div className="eyebrow-sm">{s.referenceNumber}{isStaff && ` · ${s.customerName}`}</div>
          <h1>{s.productName} · {money(s.requestedAmount)}</h1>
          <p className="muted">Submitted {date(s.submittedAt)} · {tenure(s.tenureMonths)} at {pct(s.annualInterestRate)} p.a.</p>
        </div>
        <div className="detail-head-actions">
          <StatusBadge status={s.status} />
          {app.permissions.canAssign && <button className="btn btn-primary" onClick={() => setAssigning(true)}><UserCheck size={16} /> Assign officers</button>}
          {app.permissions.canRecordPayment && <button className="btn btn-primary" onClick={() => setPaying(true)}><Upload size={16} /> Log repayment</button>}
        </div>
      </div>
      <StatusStepper status={s.status} />

      {app.permissions.canResubmit && <ResubmitPanel app={app} note={revisionNote} onDone={setData} />}
      {s.status === 'Rejected' && user!.role === 'Customer' && (
        <Alert>This application was declined after review. {app.reviews.find(r => r.decision === 'Reject')?.comments ?? ''} You may submit a new application at any time.</Alert>
      )}

      <div className="detail-grid">
        <div className="detail-main">
          <Segmented value={tab} onChange={setTab} options={[
            { value: 'overview', label: 'Overview' }, { value: 'schedule', label: 'Repayment schedule' }, { value: 'payments', label: 'Payments', count: app.payments.length },
          ]} />

          {tab === 'overview' && (
            <>
              <Card title="Loan terms">
                <div className="figure-row">
                  <div><small>Monthly installment</small><b>{money(s.monthlyInstallment, true)}</b></div>
                  <div><small>Total payable</small><b>{money(s.totalPayable)}</b></div>
                  <div><small>Total interest</small><b>{money(app.totalInterest)}</b></div>
                  <div><small>{s.status === 'Approved' || s.status === 'Closed' ? 'Outstanding' : 'Processing fee'}</small>
                    <b>{s.status === 'Approved' || s.status === 'Closed' ? money(s.outstandingBalance) : money(app.processingFee)}</b></div>
                </div>
                <KeyValue items={[
                  ['Pricing', `${app.kiborTenor} KIBOR ${pct(app.kiborRate)} + ${pct(app.spread)} spread = ${pct(s.annualInterestRate)}`],
                  ['KIBOR date', date(app.kiborEffectiveDate)],
                  ['Purpose', app.purpose ?? '—'],
                  ['Decision date', date(app.decidedAt)],
                ]} />
              </Card>
              <Card title="Affordability assessment" subtitle="Debt-burden ratio test applied at submission">
                <div className="figure-row">
                  <div><small>Qualifying income</small><b>{money(app.qualifyingMonthlyIncome)}</b></div>
                  <div><small>Existing installments</small><b>{money(app.existingMonthlyObligations)}</b></div>
                  <div><small>Debt-burden ratio</small><b>{pct(s.debtBurdenRatio, 1)}</b></div>
                  <div><small>Max eligible</small><b>{money(app.maxEligibleAmount)}</b></div>
                </div>
                <div className="dbr">
                  <div className="dbr-track">
                    <span className={`dbr-fill ${s.debtBurdenRatio > 40 ? 'over' : ''}`} style={{ width: `${Math.min(100, (s.debtBurdenRatio / 60) * 100)}%` }} />
                    <span className="dbr-limit" style={{ left: `${(40 / 60) * 100}%` }} />
                  </div>
                  <small>Salary {money(app.monthlySalary)} · business profit {money(app.monthlyBusinessProfit)} (80% recognised) · policy limit 40%</small>
                </div>
              </Card>
              <Card title="Documents" subtitle="Encrypted at rest · decrypted in memory for authorised viewers only"><DocumentList documents={app.documents} /></Card>
            </>
          )}

          {tab === 'schedule' && (
            <Card title="Amortization schedule" subtitle="Each installment splits into interest on the remaining balance and principal repayment.">
              {!schedule ? <PageLoader /> : <ScheduleTable schedule={schedule} paidCount={s.status === 'Approved' || s.status === 'Closed' ? paidCount : 0} startDate={app.decidedAt} />}
            </Card>
          )}

          {tab === 'payments' && (
            <Card title="Repayments" actions={app.permissions.canRecordPayment && <button className="btn btn-outline btn-sm" onClick={() => setPaying(true)}><Upload size={14} /> Log repayment</button>}>
              {app.payments.length === 0 ? <p className="muted">No repayments recorded.</p> : (
                <div className="table-wrap">
                  <table className="table">
                    <thead><tr><th>Date</th><th>Transaction ref</th><th className="num">Amount</th></tr></thead>
                    <tbody>{app.payments.map(p => <tr key={p.id}><td>{date(p.paymentDate)}</td><td className="mono">{p.transactionReference}</td><td className="num">{money(p.amountPaid, true)}</td></tr>)}</tbody>
                  </table>
                </div>
              )}
            </Card>
          )}
        </div>

        <aside className="detail-side">
          {app.permissions.canDecide && <DecisionPanel app={app} onDone={setData} />}
          <Card title="Dual verification" subtitle="Two independent officers must both approve">
            <ReviewSlots reviews={app.reviews} showNames={isStaff} />
          </Card>
          {isStaff && app.customer && (
            <Card title="Applicant">
              <KeyValue items={[
                ['Name', app.customer.fullName], ['CNIC', app.customer.nationalIdNumber], ['Email', app.customer.email], ['Mobile', app.customer.phoneNumber],
                ['City', app.customer.city ?? '—'], ['Residence', app.customer.residencyStatus ?? '—'],
                ['Employer', app.customer.employerName ?? '—'], ['Business', app.customer.businessName ? `${app.customer.businessName} (${app.customer.businessType ?? ''})` : '—'],
              ]} />
            </Card>
          )}
          <Card title="Activity"><Timeline events={app.timeline} /></Card>
        </aside>
      </div>

      {assigning && <AssignOfficersModal app={app} onClose={() => setAssigning(false)} onDone={d => { setData(d); setAssigning(false); }} />}
      {paying && (
        <RecordPaymentModal applicationId={s.id} reference={s.referenceNumber} suggested={Math.min(s.monthlyInstallment, s.outstandingBalance)}
          onClose={() => setPaying(false)} onDone={d => { if (d) setData(d); setPaying(false); setSchedule(null); }} />
      )}
    </>
  );
}

/* ---------- Officer decision (UC-10 / UC-11) ---------- */

function DecisionPanel({ app, onDone }: { app: ApplicationDetail; onDone: (d: ApplicationDetail) => void }) {
  const toast = useToast();
  const [decision, setDecision] = useState<OfficerDecision>('Approve');
  const [comments, setComments] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const needsComment = decision !== 'Approve';

  const submit = async () => {
    if (needsComment && !comments.trim()) { setError('Comments are required for a rejection or revision request.'); return; }
    setBusy(true);
    setError(null);
    try {
      const updated = await applicationApi.decide(app.summary.id, decision, comments);
      toast(`Decision recorded. Application is now ${updated.summary.statusLabel}.`);
      onDone(updated);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  const options: { value: OfficerDecision; label: string; icon: React.ReactNode; tone: string }[] = [
    { value: 'Approve', label: 'Approve', icon: <CheckCircle2 size={16} />, tone: 'ok' },
    { value: 'RequiresRevision', label: 'Request revision', icon: <RefreshCcw size={16} />, tone: 'warn' },
    { value: 'Reject', label: 'Reject', icon: <XCircle size={16} />, tone: 'err' },
  ];

  return (
    <Card title={<><Gavel size={17} /> Your decision</>} subtitle="Recorded independently — your peer's vote stays hidden until you decide." className="decision-card">
      <div className="decision-options">
        {options.map(o => (
          <button key={o.value} className={`decision-option ${o.tone} ${decision === o.value ? 'active' : ''}`} onClick={() => setDecision(o.value)}>{o.icon}{o.label}</button>
        ))}
      </div>
      <Field label={needsComment ? 'Comments (required)' : 'Comments (optional)'} hint={decision === 'RequiresRevision' ? 'Tell the customer exactly what to upload or correct.' : undefined}>
        <textarea rows={4} value={comments} maxLength={1000} onChange={e => setComments(e.target.value)} />
      </Field>
      {error && <Alert>{error}</Alert>}
      <button className="btn btn-primary btn-block" disabled={busy} onClick={submit}>{busy && <Spinner />} Submit decision</button>
    </Card>
  );
}

/* ---------- Customer revision response ---------- */

function ResubmitPanel({ app, note, onDone }: { app: ApplicationDetail; note?: string | null; onDone: (d: ApplicationDetail) => void }) {
  const toast = useToast();
  const [docs, setDocs] = useState<DocumentInfo[]>([]);
  const [message, setMessage] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    setBusy(true);
    setError(null);
    try {
      const updated = await applicationApi.resubmit(app.summary.id, docs.map(d => d.id), message);
      toast('Updated documents sent. Both officers will review your application again.');
      onDone(updated);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="revision-panel">
      <div className="revision-head"><ShieldAlert size={20} /><div><b>Action required: revision requested</b>{note && <p>“{note}”</p>}</div></div>
      <DocumentUploader value={docs} onChange={setDocs} />
      <Field label="Message to the reviewers (optional)"><input value={message} maxLength={500} onChange={e => setMessage(e.target.value)} /></Field>
      {error && <Alert>{error}</Alert>}
      <button className="btn btn-primary" disabled={!docs.length || busy} onClick={submit}>{busy && <Spinner />} Resubmit for review</button>
    </div>
  );
}

/* ---------- Admin: assign two officers (UC-09) ---------- */

export function AssignOfficersModal({ app, onClose, onDone }: { app: ApplicationDetail | { summary: { id: string; referenceNumber: string; customerName: string } }; onClose: () => void; onDone: (d: ApplicationDetail) => void }) {
  const toast = useToast();
  const [officers, setOfficers] = useState<OfficerWorkload[] | null>(null);
  const [slot1, setSlot1] = useState('');
  const [slot2, setSlot2] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    userApi.officers().then(list => {
      setOfficers(list);
      if (list.length >= 2) { setSlot1(list[0].id); setSlot2(list[1].id); }
    }).catch(e => setError((e as Error).message));
  }, []);

  const submit = async () => {
    if (slot1 === slot2) { setError('Choose two different officers for dual verification.'); return; }
    setBusy(true);
    setError(null);
    try {
      const updated = await applicationApi.assign(app.summary.id, slot1, slot2);
      toast(`${app.summary.referenceNumber} assigned for dual verification.`);
      onDone(updated);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  const select = (value: string, set: (v: string) => void, other: string) => (
    <select value={value} onChange={e => set(e.target.value)}>
      {officers?.map(o => <option key={o.id} value={o.id} disabled={o.id === other}>{o.fullName} — {o.activeReviews} active review{o.activeReviews === 1 ? '' : 's'}</option>)}
    </select>
  );

  return (
    <Modal title="Assign loan officers" subtitle={`${app.summary.referenceNumber} · ${app.summary.customerName}`} onClose={onClose}
      footer={<><button className="btn btn-ghost" onClick={onClose}>Cancel</button><button className="btn btn-primary" disabled={busy || !officers} onClick={submit}>{busy && <Spinner />} Confirm assignment</button></>}>
      {!officers ? <PageLoader /> : (
        <>
          <p className="muted">Officers are sorted by current workload. The same officer cannot occupy both slots — this is also enforced by the database.</p>
          <div className="form-grid">
            <Field label="Slot 1 officer">{select(slot1, setSlot1, slot2)}</Field>
            <Field label="Slot 2 officer">{select(slot2, setSlot2, slot1)}</Field>
          </div>
          {error && <Alert>{error}</Alert>}
        </>
      )}
    </Modal>
  );
}

/* ---------- Customer: record repayment (UC-13) ---------- */

export function RecordPaymentModal({ applicationId, reference, suggested, onClose, onDone }: {
  applicationId: string; reference: string; suggested: number; onClose: () => void; onDone: (d?: ApplicationDetail) => void;
}) {
  const toast = useToast();
  const [amount, setAmount] = useState(Math.round(suggested * 100) / 100);
  const [paidOn, setPaidOn] = useState(todayPk());
  const [txn, setTxn] = useState('');
  const [receipt, setReceipt] = useState<DocumentInfo[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async () => {
    setBusy(true);
    setError(null);
    try {
      const updated = await applicationApi.pay(applicationId, amount, paidOn, txn, receipt[0].id);
      toast(`Repayment of ${money(amount)} recorded for ${reference}.`);
      onDone(updated);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal title="Log repayment receipt" subtitle={reference} onClose={onClose}
      footer={<><button className="btn btn-ghost" onClick={onClose}>Cancel</button><button className="btn btn-primary" disabled={busy || !receipt.length || !txn.trim() || amount <= 0} onClick={submit}>{busy && <Spinner />} Record payment</button></>}>
      <div className="form-grid">
        <MoneyInput label="Amount paid" value={amount} onChange={setAmount} hint={`Installment ${money(suggested, true)}`} />
        <Field label="Payment date"><input type="date" value={paidOn} max={todayPk()} onChange={e => setPaidOn(e.target.value)} /></Field>
        <Field label="Bank transaction reference" className="span-2" hint="As printed on your transfer receipt"><input value={txn} maxLength={50} onChange={e => setTxn(e.target.value)} /></Field>
      </div>
      <DocumentUploader value={receipt} onChange={d => setReceipt(d.slice(-1))} fixedType="RepaymentReceipt" />
      {error && <Alert>{error}</Alert>}
    </Modal>
  );
}
