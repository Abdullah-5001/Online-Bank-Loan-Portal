import { Link } from 'react-router-dom';
import { AlertCircle, ArrowRight, Banknote, Briefcase, FileStack, PiggyBank, TrendingUp } from 'lucide-react';
import { dashboardApi, kiborApi } from '../../api/endpoints';
import { BarList, Donut, KiborChart } from '../../components/charts';
import { Alert, Card, PageHeader, PageLoader, Stat } from '../../components/ui';
import { useAsync } from '../../lib/hooks';
import { compactMoney, date, pct, relative } from '../../lib/format';

const tones: Record<string, string> = { Pending: 'warn', UnderReview: 'info', Approved: 'ok', Rejected: 'err', RequiresRevision: 'warn', Closed: 'muted' };

export default function AdminOverviewPage() {
  const { data: d, loading, error } = useAsync(() => dashboardApi.admin(), []);
  const history = useAsync(() => kiborApi.history(120), []);
  if (loading) return <PageLoader />;
  if (error || !d) return <Alert>{error}</Alert>;

  return (
    <>
      <PageHeader eyebrow="Bank administrator" title="Portfolio overview" subtitle={`KIBOR sheet dated ${date(d.kibor.effectiveDate)} · ${d.totalApplications} applications on file`}
        actions={<Link to="/app/admin/kibor" className="btn btn-outline">Publish KIBOR sheet</Link>} />

      {d.awaitingAssignment > 0 && (
        <div className="alert-banner">
          <AlertCircle size={20} />
          <div><b>{d.awaitingAssignment} new application{d.awaitingAssignment > 1 ? 's' : ''} awaiting officer assignment</b><p>Assign two independent loan officers to start dual verification.</p></div>
          <Link to="/app/admin/applications?status=Pending" className="btn btn-primary">Assign now <ArrowRight size={16} /></Link>
        </div>
      )}

      <div className="stats stats-4">
        <Stat label="Approved principal" value={compactMoney(d.approvedPrincipal)} icon={<Banknote size={18} />} tone="navy" sub="Approved + closed loans" />
        <Stat label="Outstanding portfolio" value={compactMoney(d.outstandingPortfolio)} icon={<PiggyBank size={18} />} tone="gold" sub={`${d.activeLoans} active loans`} />
        <Stat label="Collected this month" value={compactMoney(d.collectedThisMonth)} icon={<TrendingUp size={18} />} tone="green" sub="Recorded repayments" />
        <Stat label="In review" value={d.underReview} icon={<Briefcase size={18} />} tone="blue" sub={`${d.awaitingAssignment} awaiting assignment`} />
      </div>

      <div className="grid-2-1">
        <Card title="KIBOR trend" subtitle="Offer rates · last 4 months" actions={<Link to="/app/admin/kibor" className="btn btn-ghost btn-sm">Manage <ArrowRight size={14} /></Link>}>
          {history.data ? <KiborChart points={history.data} /> : <PageLoader />}
        </Card>
        <Card title="Pipeline">
          <Donut value={d.statusBreakdown.filter(s => s.status === 'Approved' || s.status === 'Closed').reduce((t, s) => t + s.count, 0)}
            total={d.statusBreakdown.filter(s => ['Approved', 'Closed', 'Rejected'].includes(s.status)).reduce((t, s) => t + s.count, 0)} label="approval rate" />
          <BarList items={d.statusBreakdown.map(s => ({ label: s.label, value: s.count, tone: tones[s.status] }))} />
        </Card>
      </div>

      <div className="grid-2-1">
        <Card title="Recent activity" actions={<Link to="/app/admin/applications" className="btn btn-ghost btn-sm">All applications <ArrowRight size={14} /></Link>}>
          <ul className="activity">
            {d.recentActivity.map((a, i) => (
              <li key={i}>
                <span className={`activity-dot t-${a.type}`} />
                <div><Link to={`/app/applications/${a.applicationId}`}>{a.description}</Link><small>{a.actorName} · {relative(a.occurredAt)}</small></div>
              </li>
            ))}
          </ul>
        </Card>
        <Card title="Today's KIBOR" subtitle={d.kibor.source}>
          <ul className="rate-list">
            {d.kibor.rates.map(r => <li key={r.tenor}><span>{r.tenorLabel}</span><small>bid {pct(r.bid)}</small><b>{pct(r.offer)}</b></li>)}
          </ul>
          <Link to="/app/admin/applications" className="btn btn-outline btn-block mt"><FileStack size={16} /> Review applications</Link>
        </Card>
      </div>
    </>
  );
}
