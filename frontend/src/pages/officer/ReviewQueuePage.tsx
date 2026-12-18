import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, CheckCircle2, ClipboardList, Hourglass } from 'lucide-react';
import { applicationApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import { CategoryIcon } from '../../components/brand';
import { DecisionBadge, EmptyState, PageHeader, PageLoader, Segmented, Stat, StatusBadge } from '../../components/ui';
import { useAsync } from '../../lib/hooks';
import { money, pct, relative, tenure } from '../../lib/format';

type Filter = 'action' | 'decided' | 'all';

export default function ReviewQueuePage() {
  const { user } = useAuth();
  const { data, loading } = useAsync(() => applicationApi.assigned(), []);
  const [filter, setFilter] = useState<Filter>('action');

  const lists = useMemo(() => {
    const all = data ?? [];
    return {
      action: all.filter(a => a.status === 'UnderReview' && a.myDecision === 'Pending'),
      decided: all.filter(a => a.myDecision && a.myDecision !== 'Pending'),
      all,
    };
  }, [data]);

  if (loading) return <PageLoader />;
  const shown = lists[filter];

  return (
    <>
      <PageHeader eyebrow="Loan officer" title="Review queue" subtitle={`Applications assigned to ${user!.fullName} for independent verification.`} />
      <div className="stats">
        <Stat label="Awaiting your decision" value={lists.action.length} icon={<Hourglass size={18} />} tone="gold" />
        <Stat label="Decided by you" value={lists.decided.length} icon={<CheckCircle2 size={18} />} tone="green" />
        <Stat label="Total assigned" value={lists.all.length} icon={<ClipboardList size={18} />} tone="navy" />
      </div>
      <Segmented value={filter} onChange={setFilter} options={[
        { value: 'action', label: 'Needs action', count: lists.action.length },
        { value: 'decided', label: 'Decided', count: lists.decided.length },
        { value: 'all', label: 'All', count: lists.all.length },
      ]} />
      {shown.length === 0 ? (
        <EmptyState title={filter === 'action' ? 'You are all caught up' : 'Nothing here yet'} text="New assignments from the administrator will appear in this queue." />
      ) : (
        <div className="table-wrap card">
          <table className="table table-hover">
            <thead><tr><th>Application</th><th>Customer</th><th className="num">Amount</th><th className="num">Rate</th><th className="num">DBR</th><th>Status</th><th>Your decision</th><th /></tr></thead>
            <tbody>
              {shown.map(a => (
                <tr key={a.id}>
                  <td>
                    <div className="cell-with-icon">
                      <span className={`product-icon product-icon-sm cat-${a.category}`}><CategoryIcon category={a.category} size={15} /></span>
                      <div><Link to={`/app/applications/${a.id}`} className="strong">{a.referenceNumber}</Link><small className="cell-sub">{a.productName} · {tenure(a.tenureMonths)}</small></div>
                    </div>
                  </td>
                  <td>{a.customerName}<small className="cell-sub">updated {relative(a.updatedAt ?? a.submittedAt)}</small></td>
                  <td className="num">{money(a.requestedAmount)}</td>
                  <td className="num">{pct(a.annualInterestRate)}</td>
                  <td className="num">{pct(a.debtBurdenRatio, 1)}</td>
                  <td><StatusBadge status={a.status} /></td>
                  <td>{a.myDecision && <DecisionBadge decision={a.myDecision} label={a.myDecision === 'RequiresRevision' ? 'Revision' : a.myDecision} />}</td>
                  <td><Link to={`/app/applications/${a.id}`} className="btn btn-ghost btn-sm">{a.myDecision === 'Pending' && a.status === 'UnderReview' ? 'Review' : 'Open'} <ArrowRight size={14} /></Link></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </>
  );
}
