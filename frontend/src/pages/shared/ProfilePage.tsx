import { useState, type FormEvent } from 'react';
import { KeyRound } from 'lucide-react';
import { authApi } from '../../api/endpoints';
import { useAuth } from '../../auth/AuthContext';
import { useToast } from '../../components/toast';
import { Alert, Card, Field, KeyValue, PageHeader, Spinner } from '../../components/ui';
import { dateTime } from '../../lib/format';
import { useFormErrors } from '../../lib/hooks';
import { useNavigate } from 'react-router-dom';

export default function ProfilePage() {
  const { user, logout } = useAuth();
  const toast = useToast();
  const navigate = useNavigate();
  const { err, formError, capture, clear } = useFormErrors();
  const [current, setCurrent] = useState('');
  const [next, setNext] = useState('');
  const [busy, setBusy] = useState(false);
  if (!user) return null;

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    clear();
    try {
      await authApi.changePassword(current, next);
      toast('Password changed. Please sign in again on all devices.');
      await logout();
      navigate('/login');
    } catch (ex) {
      capture(ex);
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      <PageHeader eyebrow="Account" title="Your profile" />
      <div className="grid-2">
        <Card title="Personal information">
          <KeyValue items={[
            ['Name', user.fullName], ['Role', user.roleLabel], ['Email', user.email], ['Mobile', user.phoneNumber], ['CNIC', user.nationalIdNumber],
            ['City', user.city ?? '—'], ['Address', user.homeAddress ?? '—'], ['Employer', user.employerName ?? '—'], ['Business', user.businessName ?? '—'],
            ['Last sign-in', dateTime(user.lastLoginAt)],
          ]} />
        </Card>
        <Card title={<><KeyRound size={17} /> Change password</>} subtitle="Changing your password signs you out everywhere.">
          <form onSubmit={submit} className="stack">
            {formError && <Alert>{formError}</Alert>}
            <Field label="Current password" error={err('currentPassword')}><input type="password" value={current} onChange={e => setCurrent(e.target.value)} autoComplete="current-password" /></Field>
            <Field label="New password" error={err('newPassword')} hint="8+ characters with upper, lower, number & symbol"><input type="password" value={next} onChange={e => setNext(e.target.value)} autoComplete="new-password" /></Field>
            <button className="btn btn-primary" disabled={busy || !current || !next}>{busy && <Spinner />} Update password</button>
          </form>
        </Card>
      </div>
    </>
  );
}
