import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Receipt, Upload } from 'lucide-react';
import { applicationApi, paymentApi } from '../../api/endpoints';
import type { ApplicationSummary } from '../../api/types';
import { EmptyState, PageHeader, PageLoader, Stat } from '../../components/ui';
import { LedgerTable } from '../shared/PaymentsPage';
import { RecordPaymentModal } from '../shared/ApplicationDetailPage';
import { useAsync } from '../../lib/hooks';
import { money } from '../../lib/format';

export default function RepaymentsPage() {
  const apps = useAsync(() => applicationApi.mine(), []);
  const ledger = useAsync(() => paymentApi.ledger(), []);
  const [paying, setPaying] = useState<ApplicationSummary | null>(null);
  if (apps.loading || ledger.loading) return <PageLoader />;

  const active = (apps.data ?? []).filter(a => a.status === 'Approved');
  return (
    <>
      <PageHeader eyebrow="Repayments" title="Installments & receipts" subtitle="Upload your bank transfer receipt after each installment. Your outstanding balance updates immediately." />
      <div className="stats">
        <Stat label="Total repaid" value={money(ledger.data?.totalAmount ?? 0)} tone="green" icon={<Receipt size={18} />} sub={`${ledger.data?.count ?? 0} receipts recorded`} />
        <Stat label="Outstanding" value={money(active.reduce((s, a) => s + a.outstandingBalance, 0))} tone="gold" sub={`${active.length} active loan(s)`} />
      </div>
      {active.length > 0 && (
        <div className="loan-cards">
          {active.map(a => (
            <div key={a.id} className="loan-card">
              <div className="loan-card-head"><div><b>{a.productName}</b><small>{a.referenceNumber}</small></div></div>
              <div className="loan-card-figures">
                <div><small>Installment</small><b>{money(a.monthlyInstallment)}</b></div>
                <div><small>Outstanding</small><b>{money(a.outstandingBalance)}</b></div>
              </div>
              <button className="btn btn-primary" onClick={() => setPaying(a)}><Upload size={16} /> Log repayment receipt</button>
            </div>
          ))}
        </div>
      )}
      <section className="section-block">
        <h2 className="block-title">Payment history</h2>
        {ledger.data && ledger.data.entries.length ? <LedgerTable entries={ledger.data.entries} showCustomer={false} /> : (
          <EmptyState title="No repayments yet" text={active.length ? 'Your receipts will appear here once recorded.' : 'Repayments become available once a loan is approved.'}
            action={!active.length ? <Link to="/app/dashboard" className="btn btn-outline">Back to overview</Link> : undefined} />
        )}
      </section>
      {paying && (
        <RecordPaymentModal applicationId={paying.id} reference={paying.referenceNumber} suggested={Math.min(paying.monthlyInstallment, paying.outstandingBalance)}
          onClose={() => setPaying(null)} onDone={() => { setPaying(null); void apps.reload(); void ledger.reload(); }} />
      )}
    </>
  );
}
