import { useState } from 'react';
import { Search, UserPlus } from 'lucide-react';
import { userApi } from '../../api/endpoints';
import type { Role, UserSummary } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { useToast } from '../../components/toast';
import { Alert, Field, Modal, PageHeader, PageLoader, Segmented, Spinner } from '../../components/ui';
import { useAsync, useDebounced, useFormErrors } from '../../lib/hooks';
import { date, initials, relative } from '../../lib/format';

type Filter = 'All' | Role;

/** UC-03: manage staff accounts, activation and roles. */
export default function AdminUsersPage() {
  const { user: me } = useAuth();
  const toast = useToast();
  const [role, setRole] = useState<Filter>('All');
  const [search, setSearch] = useState('');
  const q = useDebounced(search);
  const { data, loading, reload } = useAsync(() => userApi.list(role === 'All' ? undefined : role, q), [role, q]);
  const [creating, setCreating] = useState(false);

  const toggle = async (u: UserSummary) => {
    try {
      await userApi.setStatus(u.id, !u.isActive);
      toast(`${u.fullName} ${u.isActive ? 'deactivated — all sessions revoked' : 'activated'}.`);
      void reload();
    } catch (e) { toast((e as Error).message, 'err'); }
  };

  const changeRole = async (u: UserSummary, r: Role) => {
    if (!window.confirm(`Change ${u.fullName}'s role to ${r}? They will need to sign in again.`)) return;
    try {
      await userApi.setRole(u.id, r);
      toast('Role updated.');
      void reload();
    } catch (e) { toast((e as Error).message, 'err'); }
  };

  return (
    <>
      <PageHeader eyebrow="Bank administrator" title="Users & staff" subtitle="Create loan officer and administrator accounts, deactivate access and manage roles."
        actions={<button className="btn btn-primary" onClick={() => setCreating(true)}><UserPlus size={16} /> Add staff member</button>} />
      <div className="toolbar">
        <Segmented value={role} onChange={setRole} options={[{ value: 'All', label: 'All' }, { value: 'Customer', label: 'Customers' }, { value: 'LoanOfficer', label: 'Loan officers' }, { value: 'Administrator', label: 'Administrators' }]} />
        <div className="search"><Search size={16} /><input placeholder="Name, email or CNIC" value={search} onChange={e => setSearch(e.target.value)} /></div>
      </div>
      {loading && !data ? <PageLoader /> : (
        <div className="table-wrap card">
          <table className="table table-hover">
            <thead><tr><th>User</th><th>CNIC</th><th>Role</th><th>City</th><th>Joined</th><th>Last sign-in</th><th>Status</th><th /></tr></thead>
            <tbody>
              {data?.items.map(u => (
                <tr key={u.id} className={u.isActive ? '' : 'row-muted'}>
                  <td><div className="cell-with-icon"><span className="avatar avatar-sm">{initials(u.fullName)}</span><div><b>{u.fullName}</b><small className="cell-sub">{u.email}</small></div></div></td>
                  <td className="mono">{u.nationalIdNumber}</td>
                  <td>
                    <select className="select-sm" value={u.role} disabled={u.id === me?.id} onChange={e => changeRole(u, e.target.value as Role)} aria-label={`Role for ${u.fullName}`}>
                      <option value="Customer">Customer</option><option value="LoanOfficer">Loan officer</option><option value="Administrator">Administrator</option>
                    </select>
                  </td>
                  <td>{u.city ?? '—'}</td>
                  <td>{date(u.createdAt)}</td>
                  <td>{u.lastLoginAt ? relative(u.lastLoginAt) : <span className="muted">never</span>}</td>
                  <td>{u.isActive ? <span className="badge badge-ok"><i />Active</span> : <span className="badge badge-err"><i />Inactive</span>}</td>
                  <td>{u.id !== me?.id && <button className="btn btn-ghost btn-sm" onClick={() => toggle(u)}>{u.isActive ? 'Deactivate' : 'Activate'}</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="pager"><span>{data?.totalCount ?? 0} users</span></div>
        </div>
      )}
      {creating && <CreateStaffModal onClose={() => setCreating(false)} onDone={() => { setCreating(false); void reload(); }} />}
    </>
  );
}

function CreateStaffModal({ onClose, onDone }: { onClose: () => void; onDone: () => void }) {
  const toast = useToast();
  const { err, formError, capture, clear } = useFormErrors();
  const [busy, setBusy] = useState(false);
  const [f, setF] = useState({ fullName: '', nationalIdNumber: '', email: '', phoneNumber: '', temporaryPassword: '', role: 'LoanOfficer' as Role });
  const set = (k: keyof typeof f) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const save = async () => {
    setBusy(true);
    clear();
    try {
      await userApi.createStaff({ ...f, phoneNumber: f.phoneNumber.replace(/[\s-]/g, '') });
      toast(`${f.fullName} can now sign in with the temporary password.`);
      onDone();
    } catch (e) { capture(e); } finally { setBusy(false); }
  };

  return (
    <Modal title="Add staff member" subtitle="Staff accounts can only be created by an administrator (UC-03)." onClose={onClose}
      footer={<><button className="btn btn-ghost" onClick={onClose}>Cancel</button><button className="btn btn-primary" disabled={busy} onClick={save}>{busy && <Spinner />} Create account</button></>}>
      {formError && <Alert>{formError}</Alert>}
      <div className="form-grid">
        <Field label="Full name" error={err('fullName')} className="span-2"><input value={f.fullName} onChange={set('fullName')} /></Field>
        <Field label="CNIC" error={err('nationalIdNumber')} hint="12345-1234567-1"><input value={f.nationalIdNumber} onChange={set('nationalIdNumber')} /></Field>
        <Field label="Mobile" error={err('phoneNumber')}><input value={f.phoneNumber} onChange={set('phoneNumber')} /></Field>
        <Field label="Email" error={err('email')} className="span-2"><input type="email" value={f.email} onChange={set('email')} /></Field>
        <Field label="Temporary password" error={err('temporaryPassword')}><input type="text" value={f.temporaryPassword} onChange={set('temporaryPassword')} /></Field>
        <Field label="Role" error={err('role')}>
          <select value={f.role} onChange={e => setF({ ...f, role: e.target.value as Role })}><option value="LoanOfficer">Loan officer</option><option value="Administrator">Administrator</option></select>
        </Field>
      </div>
    </Modal>
  );
}
