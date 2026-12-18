import { Link } from 'react-router-dom';
import { AlertTriangle, ArrowRight, CalendarClock, FilePlus2, Landmark, Wallet } from 'lucide-react';
import { applicationApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import { CategoryIcon } from '../../components/brand';
import { StatusStepper } from '../../components/loan';
import { Alert, EmptyState, PageHeader, PageLoader, Stat, StatusBadge } from '../../components/ui';
import { useAsync } from '../../lib/hooks';
import { date, money, pct, relative, tenure } from '../../lib/format';

export default function CustomerDashboard() {
  const { user } = useAuth();
  const { data: apps, loading, error } = useAsync(() => applicationApi.mine(), []);
  if (loading) return <PageLoader />;
  if (error || !apps) return <Alert>{error}</Alert>;

  const active = apps.filter(a => a.status === 'Approved');
  const inProgress = apps.filter(a => ['Pending', 'UnderReview', 'RequiresRevision'].includes(a.status));
  const revision = apps.filter(a => a.status === 'RequiresRevision');
  const outstanding = active.reduce((s, a) => s + a.outstandingBalance, 0);
  const monthly = active.reduce((s, a) => s + a.monthlyInstallment, 0);
  const firstName = user!.fullName.replace(/^Dr\.?\s+/i, '').split(' ')[0];

  return (
    <>
      <PageHeader eyebrow="Customer overview" title={`Assalam-o-Alaikum, ${firstName}`} subtitle="Here is a summary of your loans and applications."
        actions={<Link to="/app/apply" className="btn btn-primary"><FilePlus2 size={16} /> New application</Link>} />

      {revision.map(a => (
        <Alert key={a.id} tone="warn">
          <b>{a.referenceNumber} needs your attention.</b> A reviewing officer requested updated documents.{' '}
          <Link to={`/app/applications/${a.id}`}>Review the request and resubmit →</Link>
        </Alert>
      ))}

      <div className="stats">
        <Stat label="Active loans" value={active.length} icon={<Landmark size={18} />} tone="navy" sub={`${apps.filter(a => a.status === 'Closed').length} fully repaid`} />
        <Stat label="Outstanding balance" value={money(outstanding)} icon={<Wallet size={18} />} tone="gold" sub="Principal + scheduled interest" />
        <Stat label="Monthly installments" value={money(monthly)} icon={<CalendarClock size={18} />} tone="blue" sub={active.length ? 'Across active loans' : 'No active loans'} />
        <Stat label="In progress" value={inProgress.length} icon={<AlertTriangle size={18} />} tone="green" sub={revision.length ? `${revision.length} awaiting your action` : 'Applications under process'} />
      </div>

      {active.length > 0 && (
        <section className="section-block">
          <h2 className="block-title">Active loans</h2>
          <div className="loan-cards">
            {active.map(a => {
              const paidPct = a.totalPayable ? (a.totalPaid / a.totalPayable) * 100 : 0;
              return (
                <Link key={a.id} to={`/app/applications/${a.id}`} className="loan-card">
                  <div className="loan-card-head">
                    <span className={`product-icon cat-${a.category}`}><CategoryIcon category={a.category} size={18} /></span>
                    <div><b>{a.productName}</b><small>{a.referenceNumber} · {pct(a.annualInterestRate)} · {tenure(a.tenureMonths)}</small></div>
                    <StatusBadge status={a.status} />
                  </div>
                  <div className="loan-card-figures">
                    <div><small>Outstanding</small><b>{money(a.outstandingBalance)}</b></div>
                    <div><small>Installment</small><b>{money(a.monthlyInstallment)}</b></div>
                    <div><small>Paid to date</small><b>{money(a.totalPaid)}</b></div>
                  </div>
                  <div className="progress"><span style={{ width: `${paidPct}%` }} /></div>
                  <small className="muted">{paidPct.toFixed(1)}% of {money(a.totalPayable)} repaid</small>
                </Link>
              );
            })}
          </div>
        </section>
      )}

      <section className="section-block">
        <h2 className="block-title">Your applications</h2>
        {apps.length === 0 ? (
          <EmptyState title="No applications yet" text="Check your eligibility and apply online in a few minutes."
            action={<Link to="/app/apply" className="btn btn-primary">Start an application <ArrowRight size={16} /></Link>} />
        ) : (
          <div className="app-list">
            {apps.map(a => (
              <Link key={a.id} to={`/app/applications/${a.id}`} className="app-row">
                <div className="app-row-main">
                  <span className={`product-icon cat-${a.category}`}><CategoryIcon category={a.category} size={18} /></span>
                  <div>
                    <b>{a.productName} · {money(a.requestedAmount)}</b>
                    <small>{a.referenceNumber} · submitted {date(a.submittedAt)} · updated {relative(a.updatedAt ?? a.submittedAt)}</small>
                  </div>
                </div>
                <StatusStepper status={a.status} />
                <div className="app-row-end"><StatusBadge status={a.status} /><ArrowRight size={16} /></div>
              </Link>
            ))}
          </div>
        )}
      </section>
    </>
  );
}
