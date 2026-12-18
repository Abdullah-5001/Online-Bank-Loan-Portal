import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Eye, Search } from 'lucide-react';
import { paymentApi } from '../../api/endpoints';
import type { DocumentInfo, LedgerEntry } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { DocumentViewer } from '../../components/loan';
import { EmptyState, PageHeader, PageLoader, Stat } from '../../components/ui';
import { useAsync, useDebounced } from '../../lib/hooks';
import { date, money } from '../../lib/format';

export function LedgerTable({ entries, showCustomer }: { entries: LedgerEntry[]; showCustomer: boolean }) {
  const [viewing, setViewing] = useState<DocumentInfo | null>(null);
  return (
    <>
      <div className="table-wrap">
        <table className="table">
          <thead><tr><th>Date</th><th>Loan</th>{showCustomer && <th>Customer</th>}<th>Transaction ref</th><th className="num">Amount</th><th>Receipt</th></tr></thead>
          <tbody>
            {entries.map(e => (
              <tr key={e.id}>
                <td>{date(e.paymentDate)}</td>
                <td><Link to={`/app/applications/${e.loanApplicationId}`}>{e.loanReferenceNumber}</Link><small className="cell-sub">{e.productName}</small></td>
                {showCustomer && <td>{e.customerName}</td>}
                <td className="mono">{e.transactionReference}</td>
                <td className="num strong">{money(e.amountPaid, true)}</td>
                <td><button className="btn btn-ghost btn-sm" onClick={() => setViewing({ id: e.receiptDocumentId, originalFileName: e.receiptFileName, contentType: 'application/pdf', sizeBytes: 0, documentType: 'RepaymentReceipt', documentTypeLabel: 'Repayment receipt', uploadedAt: e.recordedAt })}><Eye size={14} /> View</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {viewing && <DocumentViewer doc={viewing} onClose={() => setViewing(null)} />}
    </>
  );
}

/** UC-14: unified payment log, scoped by role on the server (FR-5.4). */
export default function PaymentsPage() {
  const { user } = useAuth();
  const [search, setSearch] = useState('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const q = useDebounced(search);
  const { data, loading } = useAsync(() => paymentApi.ledger({ search: q, from, to }), [q, from, to]);

  return (
    <>
      <PageHeader eyebrow="Payment log" title="Repayment ledger"
        subtitle={user!.role === 'Administrator' ? 'All repayments across the portfolio.' : 'Repayments for customers assigned to you.'} />
      <div className="stats">
        <Stat label="Receipts" value={data?.count ?? '—'} tone="navy" />
        <Stat label="Total collected" value={money(data?.totalAmount ?? 0)} tone="green" />
      </div>
      <div className="toolbar">
        <div className="search"><Search size={16} /><input placeholder="Search reference, customer or transaction" value={search} onChange={e => setSearch(e.target.value)} /></div>
        <label className="inline-field">From <input type="date" value={from} onChange={e => setFrom(e.target.value)} /></label>
        <label className="inline-field">To <input type="date" value={to} onChange={e => setTo(e.target.value)} /></label>
      </div>
      {loading ? <PageLoader /> : data && data.entries.length ? <LedgerTable entries={data.entries} showCustomer /> : <EmptyState title="No repayments found" text="Try a different search or date range." />}
    </>
  );
}
