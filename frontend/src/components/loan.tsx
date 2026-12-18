import { useEffect, useMemo, useRef, useState } from 'react';
import { Check, Download, Eye, FileText, Image as ImageIcon, Paperclip, Trash2, Upload, X } from 'lucide-react';
import { documentApi } from '../api/endpoints';
import type { ApplicationStatus, DocumentInfo, DocumentType, Review, Schedule, TimelineEvent } from '../api/types';
import { date, dateTime, fileSize, money } from '../lib/format';
import { DecisionBadge, Modal, Spinner } from './ui';
import { useToast } from './toast';

/* ---------------- Status stepper (UC-12) ---------------- */

const steps = ['Submitted', 'Under review', 'Decision', 'Repayment'];

export function StatusStepper({ status }: { status: ApplicationStatus }) {
  const index = { Pending: 0, UnderReview: 1, RequiresRevision: 2, Approved: 3, Rejected: 2, Closed: 4 }[status];
  const decisionLabel = status === 'Rejected' ? 'Declined' : status === 'RequiresRevision' ? 'Revision needed' : 'Decision';
  return (
    <ol className="stepper" aria-label="Application progress">
      {steps.map((s, i) => {
        const done = i < index || (i === index && status === 'Closed');
        const current = i === index && status !== 'Closed';
        const tone = status === 'Rejected' && i === 2 ? 'err' : status === 'RequiresRevision' && i === 2 ? 'warn' : '';
        const label = i === 2 ? decisionLabel : i === 3 && status === 'Closed' ? 'Fully repaid' : s;
        return (
          <li key={s} className={`${done ? 'done' : ''} ${current ? 'current' : ''} ${tone}`}>
            <span className="step-dot">{done ? <Check size={12} /> : i + 1}</span>
            <span className="step-label">{label}</span>
          </li>
        );
      })}
    </ol>
  );
}

/* ---------------- Documents ---------------- */

export const documentTypes: { value: DocumentType; label: string }[] = [
  { value: 'IdentityCard', label: 'CNIC / Identity card' },
  { value: 'SalarySlip', label: 'Salary slip' },
  { value: 'FinancialStatement', label: 'Bank statement' },
  { value: 'BusinessRegistration', label: 'Business registration' },
  { value: 'PropertyDeed', label: 'Property deed / agreement' },
  { value: 'Other', label: 'Other supporting document' },
];

/** Upload with client-side checks; the API re-validates type (magic bytes) and size. */
export function DocumentUploader({ value, onChange, allowedTypes = documentTypes, fixedType }: {
  value: DocumentInfo[]; onChange: (docs: DocumentInfo[]) => void; allowedTypes?: { value: DocumentType; label: string }[]; fixedType?: DocumentType;
}) {
  const toast = useToast();
  const input = useRef<HTMLInputElement>(null);
  const [type, setType] = useState<DocumentType>(fixedType ?? allowedTypes[0].value);
  const [busy, setBusy] = useState(false);
  const [drag, setDrag] = useState(false);

  const upload = async (files: FileList | null) => {
    if (!files?.length) return;
    setBusy(true);
    const added: DocumentInfo[] = [];
    for (const file of Array.from(files)) {
      if (!/\.(pdf|jpe?g|png)$/i.test(file.name)) { toast(`${file.name}: only PDF, JPG or PNG files are accepted.`, 'err'); continue; }
      if (file.size > 5 * 1024 * 1024) { toast(`${file.name} is larger than 5 MB.`, 'err'); continue; }
      try {
        added.push(await documentApi.upload(file, fixedType ?? type));
      } catch (e) {
        toast(`${file.name}: ${(e as Error).message}`, 'err');
      }
    }
    if (added.length) onChange([...value, ...added]);
    setBusy(false);
    if (input.current) input.current.value = '';
  };

  return (
    <div className="uploader">
      {!fixedType && (
        <div className="uploader-type">
          <span>Document type</span>
          <select value={type} onChange={e => setType(e.target.value as DocumentType)}>
            {allowedTypes.map(t => <option key={t.value} value={t.value}>{t.label}</option>)}
          </select>
        </div>
      )}
      <div
        className={`dropzone ${drag ? 'drag' : ''}`}
        onDragOver={e => { e.preventDefault(); setDrag(true); }}
        onDragLeave={() => setDrag(false)}
        onDrop={e => { e.preventDefault(); setDrag(false); void upload(e.dataTransfer.files); }}
        onClick={() => input.current?.click()}
        role="button"
        tabIndex={0}
        onKeyDown={e => (e.key === 'Enter' || e.key === ' ') && input.current?.click()}
      >
        {busy ? <Spinner size={22} /> : <Upload size={22} />}
        <div>
          <b>{busy ? 'Encrypting & uploading…' : 'Drop files here or click to browse'}</b>
          <small>PDF, JPG or PNG · up to 5 MB each · encrypted with AES-256 on upload</small>
        </div>
        <input ref={input} type="file" accept=".pdf,.jpg,.jpeg,.png" multiple hidden onChange={e => void upload(e.target.files)} />
      </div>
      {value.length > 0 && (
        <ul className="file-list">
          {value.map(d => (
            <li key={d.id}>
              <FileGlyph type={d.contentType} />
              <div><b>{d.originalFileName}</b><small>{d.documentTypeLabel} · {fileSize(d.sizeBytes)}</small></div>
              <button className="icon-btn" aria-label={`Remove ${d.originalFileName}`} onClick={() => onChange(value.filter(x => x.id !== d.id))}><Trash2 size={15} /></button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

const FileGlyph = ({ type }: { type: string }) => (
  <span className="file-glyph">{type.startsWith('image') ? <ImageIcon size={16} /> : <FileText size={16} />}</span>
);

export function DocumentList({ documents }: { documents: DocumentInfo[] }) {
  const [viewing, setViewing] = useState<DocumentInfo | null>(null);
  if (!documents.length) return <p className="muted">No documents attached.</p>;
  return (
    <>
      <ul className="file-list">
        {documents.map(d => (
          <li key={d.id}>
            <FileGlyph type={d.contentType} />
            <div><b>{d.originalFileName}</b><small>{d.documentTypeLabel} · {fileSize(d.sizeBytes)} · {date(d.uploadedAt)}</small></div>
            <button className="btn btn-ghost btn-sm" onClick={() => setViewing(d)}><Eye size={15} /> View</button>
          </li>
        ))}
      </ul>
      {viewing && <DocumentViewer doc={viewing} onClose={() => setViewing(null)} />}
    </>
  );
}

/** Fetches with the bearer token, decrypted server-side in memory; shown via a blob URL (never cached). */
export function DocumentViewer({ doc, onClose }: { doc: DocumentInfo; onClose: () => void }) {
  const [url, setUrl] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    let objectUrl: string | null = null;
    documentApi.blob(doc.id)
      .then(b => { objectUrl = URL.createObjectURL(b); setUrl(objectUrl); })
      .catch(e => setError((e as Error).message));
    return () => { if (objectUrl) URL.revokeObjectURL(objectUrl); };
  }, [doc.id]);

  return (
    <Modal title={doc.originalFileName} subtitle={`${doc.documentTypeLabel} · decrypted for viewing`} onClose={onClose} wide
      footer={url ? <a className="btn btn-outline" href={url} download={doc.originalFileName}><Download size={16} /> Download</a> : undefined}>
      <div className="viewer">
        {error ? <p className="muted">{error}</p> : !url ? <Spinner size={24} /> : doc.contentType.startsWith('image')
          ? <img src={url} alt={doc.originalFileName} />
          : <iframe title={doc.originalFileName} src={url} />}
      </div>
    </Modal>
  );
}

/* ---------------- Reviews, timeline, schedule ---------------- */

export function ReviewSlots({ reviews, showNames }: { reviews: Review[]; showNames: boolean }) {
  if (!reviews.length) return <p className="muted">Officers have not been assigned yet. A bank administrator will route this application to two independent loan officers.</p>;
  return (
    <div className="review-slots">
      {reviews.map(r => (
        <div key={r.slot} className={`review-slot ${r.isCurrentUser ? 'is-me' : ''}`}>
          <div className="review-slot-head">
            <span className="slot-tag">Slot {r.slot}</span>
            <DecisionBadge decision={r.decision} label={r.decisionLabel} />
          </div>
          <b>{showNames ? r.officerName : `Reviewing officer ${r.slot}`}{r.isCurrentUser && ' (you)'}</b>
          {r.comments && <p className="review-comment">“{r.comments}”</p>}
          {r.decidedAt && <small>{dateTime(r.decidedAt)}</small>}
        </div>
      ))}
    </div>
  );
}

export function Timeline({ events }: { events: TimelineEvent[] }) {
  return (
    <ol className="timeline">
      {[...events].reverse().map((e, i) => (
        <li key={i} className={`tl-${e.type}`}>
          <span className="tl-dot" />
          <div>
            <p>{e.description}</p>
            <small>{e.actorName} · {dateTime(e.occurredAt)}</small>
          </div>
        </li>
      ))}
    </ol>
  );
}

export function ScheduleTable({ schedule, paidCount = 0, startDate }: { schedule: Schedule; paidCount?: number; startDate?: string | null }) {
  const [expanded, setExpanded] = useState(false);
  const rows = useMemo(() => (expanded ? schedule.rows : schedule.rows.slice(0, 12)), [expanded, schedule.rows]);
  const due = (m: number) => {
    if (!startDate) return null;
    const d = new Date(startDate);
    d.setMonth(d.getMonth() + m);
    return date(d.toISOString());
  };
  return (
    <div>
      <div className="table-wrap">
        <table className="table table-compact">
          <thead><tr><th>#</th>{startDate && <th>Due</th>}<th className="num">Installment</th><th className="num">Interest</th><th className="num">Principal</th><th className="num">Balance</th>{paidCount > 0 && <th />}</tr></thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.month} className={r.month <= paidCount ? 'row-paid' : ''}>
                <td>{r.month}</td>{startDate && <td>{due(r.month)}</td>}
                <td className="num">{money(r.installment, true)}</td><td className="num">{money(r.interest, true)}</td>
                <td className="num">{money(r.principal, true)}</td><td className="num">{money(r.closingBalance, true)}</td>
                {paidCount > 0 && <td>{r.month <= paidCount && <span className="badge badge-ok"><i />Paid</span>}</td>}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      {schedule.rows.length > 12 && (
        <button className="btn btn-ghost btn-sm table-more" onClick={() => setExpanded(x => !x)}>
          {expanded ? 'Show first 12 months' : `Show all ${schedule.rows.length} installments`}
        </button>
      )}
    </div>
  );
}

export const AttachmentHint = () => (
  <p className="hint-line"><Paperclip size={14} /> Required: a CNIC copy and a salary slip or bank statement. Add business or property documents if relevant.</p>
);

export const RemoveChip = ({ onClick }: { onClick: () => void }) => (
  <button className="icon-btn" onClick={onClick} aria-label="Remove"><X size={14} /></button>
);
