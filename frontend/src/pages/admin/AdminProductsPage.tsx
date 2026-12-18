import { useState } from 'react';
import { Pencil, Plus, Power } from 'lucide-react';
import { productApi } from '../../api/endpoints';
import type { KiborTenor, LoanCategory, LoanProduct, SaveProductRequest } from '../../api/types';
import { CategoryIcon } from '../../components/brand';
import { useToast } from '../../components/toast';
import { Alert, Field, Modal, PageHeader, PageLoader, Spinner } from '../../components/ui';
import { useAsync, useFormErrors } from '../../lib/hooks';
import { money, pct, tenure } from '../../lib/format';

export const categories: { value: LoanCategory; label: string }[] = [
  { value: 'Car', label: 'Car' }, { value: 'Bike', label: 'Bike' }, { value: 'House', label: 'House' },
  { value: 'Property', label: 'Property' }, { value: 'BusinessAssets', label: 'Business assets' }, { value: 'Monetary', label: 'Personal / monetary' },
];
export const tenors: { value: KiborTenor; label: string }[] = [
  { value: 'OneWeek', label: '1 Week' }, { value: 'OneMonth', label: '1 Month' }, { value: 'ThreeMonths', label: '3 Months' },
  { value: 'SixMonths', label: '6 Months' }, { value: 'NineMonths', label: '9 Months' }, { value: 'OneYear', label: '1 Year' },
];

/** UC-04: product catalog management. */
export default function AdminProductsPage() {
  const toast = useToast();
  const { data, loading, reload } = useAsync(() => productApi.list(true), []);
  const [editing, setEditing] = useState<LoanProduct | 'new' | null>(null);

  const remove = async (p: LoanProduct) => {
    if (!window.confirm(`Remove ${p.name}? Products with existing applications are deactivated instead of deleted.`)) return;
    try {
      const r = await productApi.remove(p.id);
      toast(r.message);
      void reload();
    } catch (e) {
      toast((e as Error).message, 'err');
    }
  };

  return (
    <>
      <PageHeader eyebrow="Bank administrator" title="Loan products" subtitle="Each product is priced as KIBOR (benchmark tenor) + spread. Changes apply to new applications only."
        actions={<button className="btn btn-primary" onClick={() => setEditing('new')}><Plus size={16} /> New product</button>} />
      {loading ? <PageLoader /> : (
        <div className="table-wrap card">
          <table className="table table-hover">
            <thead><tr><th>Product</th><th>Benchmark</th><th className="num">Spread</th><th className="num">Rate today</th><th>Amount range</th><th>Tenure</th><th className="num">Fee</th><th>Status</th><th /></tr></thead>
            <tbody>
              {data?.map(p => (
                <tr key={p.id} className={p.isActive ? '' : 'row-muted'}>
                  <td><div className="cell-with-icon"><span className={`product-icon product-icon-sm cat-${p.category}`}><CategoryIcon category={p.category} size={15} /></span>
                    <div><b>{p.name}</b><small className="cell-sub">{p.categoryLabel}</small></div></div></td>
                  <td>{p.kiborTenorLabel} KIBOR<small className="cell-sub">{pct(p.kiborRate)}</small></td>
                  <td className="num">{pct(p.spread)}</td>
                  <td className="num strong">{pct(p.annualRate)}</td>
                  <td>{money(p.minAmount)} – {money(p.maxAmount)}</td>
                  <td>{tenure(p.minTenureMonths)} – {tenure(p.maxTenureMonths)}</td>
                  <td className="num">{pct(p.processingFeePercent)}</td>
                  <td>{p.isActive ? <span className="badge badge-ok"><i />Active</span> : <span className="badge badge-muted"><i />Inactive</span>}</td>
                  <td className="actions">
                    <button className="icon-btn" aria-label={`Edit ${p.name}`} onClick={() => setEditing(p)}><Pencil size={15} /></button>
                    {p.isActive && <button className="icon-btn danger" aria-label={`Remove ${p.name}`} onClick={() => remove(p)}><Power size={15} /></button>}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {editing && <ProductForm product={editing === 'new' ? null : editing} onClose={() => setEditing(null)} onSaved={() => { setEditing(null); void reload(); }} />}
    </>
  );
}

function ProductForm({ product, onClose, onSaved }: { product: LoanProduct | null; onClose: () => void; onSaved: () => void }) {
  const toast = useToast();
  const { err, formError, capture, clear } = useFormErrors();
  const [busy, setBusy] = useState(false);
  const [f, setF] = useState<SaveProductRequest>(product ? {
    name: product.name, description: product.description, category: product.category, kiborTenor: product.kiborTenor, spread: product.spread,
    minAmount: product.minAmount, maxAmount: product.maxAmount, minTenureMonths: product.minTenureMonths, maxTenureMonths: product.maxTenureMonths,
    processingFeePercent: product.processingFeePercent, isActive: product.isActive,
  } : { name: '', description: '', category: 'Car', kiborTenor: 'OneYear', spread: 3, minAmount: 100000, maxAmount: 5000000, minTenureMonths: 12, maxTenureMonths: 60, processingFeePercent: 1, isActive: true });
  const num = (k: keyof SaveProductRequest) => (e: { target: { value: string } }) => setF({ ...f, [k]: Number(e.target.value) });

  const save = async () => {
    setBusy(true);
    clear();
    try {
      if (product) await productApi.update(product.id, f); else await productApi.create(f);
      toast(`${f.name} saved.`);
      onSaved();
    } catch (e) {
      capture(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Modal title={product ? `Edit ${product.name}` : 'New loan product'} onClose={onClose} wide
      footer={<><button className="btn btn-ghost" onClick={onClose}>Cancel</button><button className="btn btn-primary" disabled={busy} onClick={save}>{busy && <Spinner />} Save product</button></>}>
      {formError && <Alert>{formError}</Alert>}
      <div className="form-grid form-grid-3">
        <Field label="Name" error={err('name')} className="span-2"><input value={f.name} onChange={e => setF({ ...f, name: e.target.value })} /></Field>
        <Field label="Category" error={err('category')}>
          <select value={f.category} onChange={e => setF({ ...f, category: e.target.value as LoanCategory })}>{categories.map(c => <option key={c.value} value={c.value}>{c.label}</option>)}</select>
        </Field>
        <Field label="Description" error={err('description')} className="span-3"><textarea rows={2} value={f.description} onChange={e => setF({ ...f, description: e.target.value })} /></Field>
        <Field label="KIBOR tenor" error={err('kiborTenor')}>
          <select value={f.kiborTenor} onChange={e => setF({ ...f, kiborTenor: e.target.value as KiborTenor })}>{tenors.map(t => <option key={t.value} value={t.value}>{t.label}</option>)}</select>
        </Field>
        <Field label="Spread (% points)" error={err('spread')}><input type="number" step="0.05" value={f.spread} onChange={num('spread')} /></Field>
        <Field label="Processing fee (%)" error={err('processingFeePercent')}><input type="number" step="0.05" value={f.processingFeePercent} onChange={num('processingFeePercent')} /></Field>
        <Field label="Minimum amount (PKR)" error={err('minAmount')}><input type="number" value={f.minAmount} onChange={num('minAmount')} /></Field>
        <Field label="Maximum amount (PKR)" error={err('maxAmount')}><input type="number" value={f.maxAmount} onChange={num('maxAmount')} /></Field>
        <Field label="Status">
          <select value={f.isActive ? '1' : '0'} onChange={e => setF({ ...f, isActive: e.target.value === '1' })}><option value="1">Active</option><option value="0">Inactive</option></select>
        </Field>
        <Field label="Minimum tenure (months)" error={err('minTenureMonths')}><input type="number" value={f.minTenureMonths} onChange={num('minTenureMonths')} /></Field>
        <Field label="Maximum tenure (months)" error={err('maxTenureMonths')}><input type="number" value={f.maxTenureMonths} onChange={num('maxTenureMonths')} /></Field>
      </div>
    </Modal>
  );
}
