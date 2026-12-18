import { useEffect, type ReactNode } from 'react';
import { AlertCircle, Inbox, Loader2, X } from 'lucide-react';
import type { ApplicationStatus, OfficerDecision } from '../api/types';

export const Spinner = ({ size = 18 }: { size?: number }) => <Loader2 className="spin" size={size} aria-hidden />;

export const PageLoader = ({ label = 'Loading…' }: { label?: string }) => (
  <div className="page-loader" role="status"><Spinner size={22} /><span>{label}</span></div>
);

const statusTone: Record<ApplicationStatus, string> = {
  Pending: 'warn', UnderReview: 'info', Approved: 'ok', Rejected: 'err', RequiresRevision: 'warn', Closed: 'muted',
};
const statusText: Record<ApplicationStatus, string> = {
  Pending: 'Pending', UnderReview: 'Under review', Approved: 'Approved', Rejected: 'Rejected', RequiresRevision: 'Needs revision', Closed: 'Closed',
};

export const StatusBadge = ({ status }: { status: ApplicationStatus }) => (
  <span className={`badge badge-${statusTone[status]}`}><i />{statusText[status]}</span>
);

export const DecisionBadge = ({ decision, label }: { decision: OfficerDecision | 'Submitted'; label?: string }) => {
  const tone = decision === 'Approve' ? 'ok' : decision === 'Reject' ? 'err' : decision === 'RequiresRevision' ? 'warn' : decision === 'Submitted' ? 'info' : 'muted';
  return <span className={`badge badge-${tone}`}><i />{label ?? decision}</span>;
};

export function Modal({ title, subtitle, onClose, children, footer, wide }: {
  title: string; subtitle?: string; onClose: () => void; children: ReactNode; footer?: ReactNode; wide?: boolean;
}) {
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    document.addEventListener('keydown', onKey);
    document.body.style.overflow = 'hidden';
    return () => {
      document.removeEventListener('keydown', onKey);
      document.body.style.overflow = '';
    };
  }, [onClose]);

  return (
    <div className="modal-backdrop" onMouseDown={e => e.target === e.currentTarget && onClose()}>
      <div className={`modal ${wide ? 'modal-wide' : ''}`} role="dialog" aria-modal="true" aria-labelledby="modal-title">
        <header className="modal-head">
          <div>
            <h3 id="modal-title">{title}</h3>
            {subtitle && <p>{subtitle}</p>}
          </div>
          <button className="icon-btn" onClick={onClose} aria-label="Close"><X size={18} /></button>
        </header>
        <div className="modal-body">{children}</div>
        {footer && <footer className="modal-foot">{footer}</footer>}
      </div>
    </div>
  );
}

export function Field({ label, hint, error, children, className }: { label: string; hint?: string; error?: string; children: ReactNode; className?: string }) {
  return (
    <label className={`field ${error ? 'has-error' : ''} ${className ?? ''}`}>
      <span className="field-label">{label}</span>
      {children}
      {error ? <span className="field-error">{error}</span> : hint ? <span className="field-hint">{hint}</span> : null}
    </label>
  );
}

export const Alert = ({ tone = 'err', children }: { tone?: 'err' | 'ok' | 'warn' | 'info'; children: ReactNode }) => (
  <div className={`alert alert-${tone}`} role={tone === 'err' ? 'alert' : 'status'}><AlertCircle size={17} /><div>{children}</div></div>
);

export const EmptyState = ({ title, text, action, icon }: { title: string; text?: string; action?: ReactNode; icon?: ReactNode }) => (
  <div className="empty">
    <div className="empty-icon">{icon ?? <Inbox size={22} />}</div>
    <h4>{title}</h4>
    {text && <p>{text}</p>}
    {action}
  </div>
);

export const PageHeader = ({ title, subtitle, actions, eyebrow }: { title: string; subtitle?: ReactNode; actions?: ReactNode; eyebrow?: string }) => (
  <div className="page-header">
    <div>
      {eyebrow && <div className="eyebrow-sm">{eyebrow}</div>}
      <h1>{title}</h1>
      {subtitle && <p>{subtitle}</p>}
    </div>
    {actions && <div className="page-actions">{actions}</div>}
  </div>
);

export const Stat = ({ label, value, sub, icon, tone }: { label: string; value: ReactNode; sub?: ReactNode; icon?: ReactNode; tone?: 'navy' | 'gold' | 'green' | 'blue' }) => (
  <div className={`stat ${tone ? `stat-${tone}` : ''}`}>
    <div className="stat-top"><span>{label}</span>{icon && <span className="stat-icon">{icon}</span>}</div>
    <div className="stat-value">{value}</div>
    {sub && <div className="stat-sub">{sub}</div>}
  </div>
);

export const Card = ({ title, actions, children, className, subtitle }: { title?: ReactNode; subtitle?: ReactNode; actions?: ReactNode; children: ReactNode; className?: string }) => (
  <section className={`card ${className ?? ''}`}>
    {(title || actions) && (
      <header className="card-head">
        <div>{title && <h3>{title}</h3>}{subtitle && <p>{subtitle}</p>}</div>
        {actions}
      </header>
    )}
    {children}
  </section>
);

export const KeyValue = ({ items }: { items: [string, ReactNode][] }) => (
  <dl className="kv">
    {items.map(([k, v]) => (
      <div key={k}><dt>{k}</dt><dd>{v}</dd></div>
    ))}
  </dl>
);

export function Segmented<T extends string>({ value, options, onChange }: { value: T; options: { value: T; label: string; count?: number }[]; onChange: (v: T) => void }) {
  return (
    <div className="segmented" role="tablist">
      {options.map(o => (
        <button key={o.value} role="tab" aria-selected={value === o.value} className={value === o.value ? 'active' : ''} onClick={() => onChange(o.value)}>
          {o.label}{o.count !== undefined && <span className="seg-count">{o.count}</span>}
        </button>
      ))}
    </div>
  );
}
