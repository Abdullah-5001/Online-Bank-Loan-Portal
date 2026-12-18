import { useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ChevronLeft, ChevronRight, Search, UserCheck } from 'lucide-react';
import { applicationApi } from '../../api/endpoints';
import type { ApplicationStatus, ApplicationSummary } from '../../api/types';
import { CategoryIcon } from '../../components/brand';
import { EmptyState, PageHeader, PageLoader, Segmented, StatusBadge } from '../../components/ui';
import { AssignOfficersModal } from '../shared/ApplicationDetailPage';
import { useAsync, useDebounced } from '../../lib/hooks';
import { date, money, pct, tenure } from '../../lib/format';

type Filter = 'All' | ApplicationStatus;
const filters: { value: Filter; label: string }[] = [
  { value: 'All', label: 'All' }, { value: 'Pending', label: 'Awaiting assignment' }, { value: 'UnderReview', label: 'Under review' },
  { value: 'RequiresRevision', label: 'Revision' }, { value: 'Approved', label: 'Approved' }, { value: 'Rejected', label: 'Rejected' }, { value: 'Closed', label: 'Closed' },
];

/** UC-08 / UC-09: triage queue and dual-officer assignment. */
export default function AdminApplicationsPage() {
  const [params, setParams] = useSearchParams();
  const status = (params.get('status') as Filter) || 'All';
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const q = useDebounced(search);
  const { data, loading, reload } = useAsync(() => applicationApi.list(status === 'All' ? undefined : status, q, page, 15), [status, q, page]);
  const [assigning, setAssigning] = useState<ApplicationSummary | null>(null);

  return (
    <>
      <PageHeader eyebrow="Bank administrator" title="Applications" subtitle="Route new applications to two independent loan officers and monitor every decision." />
      <div className="toolbar">
        <Segmented value={status} onChange={v => { setPage(1); setParams(v === 'All' ? {} : { status: v }); }} options={filters} />
        <div className="search"><Search size={16} /><input placeholder="Reference, customer or CNIC" value={search} onChange={e => { setPage(1); setSearch(e.target.value); }} /></div>
      </div>
      {loading && !data ? <PageLoader /> : !data || data.items.length === 0 ? <EmptyState title="No applications match" text="Try another status or search." /> : (
        <div className="table-wrap card">
          <table className="table table-hover">
            <thead><tr><th>Application</th><th>Customer</th><th className="num">Amount</th><th className="num">Rate</th><th className="num">DBR</th><th>Submitted</th><th>Status</th><th>Reviewers</th><th /></tr></thead>
            <tbody>
              {data.items.map(a => (
                <tr key={a.id}>
                  <td><div className="cell-with-icon">
                    <span className={`product-icon product-icon-sm cat-${a.category}`}><CategoryIcon category={a.category} size={15} /></span>
                    <div><Link to={`/app/applications/${a.id}`} className="strong">{a.referenceNumber}</Link><small className="cell-sub">{a.productName} · {tenure(a.tenureMonths)}</small></div>
                  </div></td>
                  <td>{a.customerName}</td>
                  <td className="num">{money(a.requestedAmount)}</td>
                  <td className="num">{pct(a.annualInterestRate)}</td>
                  <td className="num">{pct(a.debtBurdenRatio, 1)}</td>
                  <td>{date(a.submittedAt)}</td>
                  <td><StatusBadge status={a.status} /></td>
                  <td className="small">{a.reviewers.length ? a.reviewers.join(', ') : <span className="muted">—</span>}</td>
                  <td>{a.status === 'Pending'
                    ? <button className="btn btn-primary btn-sm" onClick={() => setAssigning(a)}><UserCheck size={14} /> Assign</button>
                    : <Link to={`/app/applications/${a.id}`} className="btn btn-ghost btn-sm">Open</Link>}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="pager">
            <span>{data.totalCount} application{data.totalCount === 1 ? '' : 's'} · page {data.page} of {Math.max(1, data.totalPages)}</span>
            <div>
              <button className="icon-btn" disabled={page <= 1} onClick={() => setPage(p => p - 1)} aria-label="Previous page"><ChevronLeft size={16} /></button>
              <button className="icon-btn" disabled={page >= data.totalPages} onClick={() => setPage(p => p + 1)} aria-label="Next page"><ChevronRight size={16} /></button>
            </div>
          </div>
        </div>
      )}
      {assigning && <AssignOfficersModal app={{ summary: assigning }} onClose={() => setAssigning(null)} onDone={() => { setAssigning(null); void reload(); }} />}
    </>
  );
}
