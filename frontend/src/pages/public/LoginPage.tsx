import { useState, type FormEvent } from 'react';
import { Link, useLocation, useNavigate, useSearchParams } from 'react-router-dom';
import { ArrowRight, Eye, EyeOff, Lock, ShieldCheck } from 'lucide-react';
import { homeFor, useAuth } from '../../auth/AuthContext';
import { Alert, Field, Spinner } from '../../components/ui';
import { ApiError } from '../../api/client';

const demoAccounts = [
  { role: 'Administrator', email: 'admin@harborbank.pk', password: 'Admin@12345' },
  { role: 'Loan officer', email: 'bilal.ahmed@harborbank.pk', password: 'Officer@12345' },
  { role: 'Loan officer', email: 'fatima.sheikh@harborbank.pk', password: 'Officer@12345' },
  { role: 'Customer', email: 'amina.khan@example.com', password: 'Customer@12345' },
  { role: 'Customer', email: 'omar.farooq@example.com', password: 'Customer@12345' },
];

export default function LoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [params] = useSearchParams();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [show, setShow] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const user = await login(email, password);
      const from = (location.state as { from?: string } | null)?.from ?? params.get('next');
      navigate(from && from.startsWith('/app') ? from : homeFor(user.role), { replace: true });
    } catch (err) {
      setError(err instanceof ApiError && err.status === 423 ? 'Too many failed attempts. Your account is locked for 15 minutes.' : (err as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="auth">
      <div className="auth-card">
        <div className="auth-aside">
          <span className="eyebrow light"><ShieldCheck size={14} /> Secure sign-in</span>
          <h2>Welcome back to Harbor Bank</h2>
          <p>Track applications, upload repayment receipts and review files — all protected by short-lived tokens and encrypted document storage.</p>
          <ul>
            <li>15-minute sessions with silent, rotating refresh</li>
            <li>Account lock after 5 failed attempts</li>
            <li>Role-based workspaces for customers and staff</li>
          </ul>
        </div>
        <form className="auth-form" onSubmit={submit} noValidate>
          <h1>Sign in</h1>
          <p className="muted">Use the email address registered with the bank.</p>
          {error && <Alert>{error}</Alert>}
          <Field label="Email address">
            <input type="email" autoComplete="username" value={email} onChange={e => setEmail(e.target.value)} required autoFocus />
          </Field>
          <Field label="Password">
            <div className="input-affix input-affix-end">
              <input type={show ? 'text' : 'password'} autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required />
              <button type="button" className="icon-btn" onClick={() => setShow(s => !s)} aria-label={show ? 'Hide password' : 'Show password'}>{show ? <EyeOff size={16} /> : <Eye size={16} />}</button>
            </div>
          </Field>
          <button className="btn btn-primary btn-block btn-lg" disabled={busy || !email || !password}>
            {busy ? <Spinner /> : <Lock size={16} />} Sign in
          </button>
          <p className="auth-switch">New to Harbor Bank? <Link to={`/register${params.get('next') ? `?next=${encodeURIComponent(params.get('next')!)}` : ''}`}>Open an account <ArrowRight size={14} /></Link></p>

          {import.meta.env.DEV && (
            <div className="demo-accounts">
              <span>Demo accounts (development seed data)</span>
              {demoAccounts.map(a => (
                <button type="button" key={a.email} onClick={() => { setEmail(a.email); setPassword(a.password); }}>
                  <b>{a.role}</b><small>{a.email}</small>
                </button>
              ))}
            </div>
          )}
        </form>
      </div>
    </section>
  );
}
