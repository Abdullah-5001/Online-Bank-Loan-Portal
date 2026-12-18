import { useState, type FormEvent } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router-dom';
import { ArrowLeft, ArrowRight, Briefcase, Check, Home, UserRound } from 'lucide-react';
import { authApi } from '../../api/endpoints';
import type { RegisterRequest } from '../../api/types';
import { useAuth } from '../../auth/AuthContext';
import { Alert, Field, Spinner } from '../../components/ui';
import { useToast } from '../../components/toast';
import { useFormErrors } from '../../lib/hooks';

const steps = [
  { title: 'Personal details', icon: <UserRound size={16} /> },
  { title: 'Home & residency', icon: <Home size={16} /> },
  { title: 'Employment / business', icon: <Briefcase size={16} /> },
];

const cnicPattern = /^\d{5}-\d{7}-\d$/;
const phonePattern = /^(\+92|0092|0)3\d{9}$/;

function formatCnic(v: string) {
  const d = v.replace(/\D/g, '').slice(0, 13);
  return d.length > 12 ? `${d.slice(0, 5)}-${d.slice(5, 12)}-${d.slice(12)}` : d.length > 5 ? `${d.slice(0, 5)}-${d.slice(5)}` : d;
}

function passwordIssues(p: string) {
  const issues: string[] = [];
  if (p.length < 8) issues.push('8+ characters');
  if (!/[A-Z]/.test(p) || !/[a-z]/.test(p)) issues.push('upper & lower case');
  if (!/\d/.test(p)) issues.push('a number');
  if (!/[^A-Za-z0-9]/.test(p)) issues.push('a symbol');
  return issues;
}

export default function RegisterPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const { login } = useAuth();
  const [params] = useSearchParams();
  const { err, formError, capture, clear, setFieldErrors } = useFormErrors();
  const [step, setStep] = useState(0);
  const [busy, setBusy] = useState(false);
  const [confirm, setConfirm] = useState('');
  const [f, setF] = useState<RegisterRequest>({
    fullName: '', nationalIdNumber: '', email: '', phoneNumber: '', password: '',
    homeAddress: '', city: '', residencyStatus: 'Owned', employerName: '', businessName: '', businessType: '', businessRegistrationNo: '',
  });
  const set = (k: keyof RegisterRequest) => (e: { target: { value: string } }) => setF({ ...f, [k]: e.target.value });

  const validateStep = (i: number) => {
    const e: Record<string, string> = {};
    if (i === 0) {
      if (f.fullName.trim().length < 3) e.fullname = 'Enter your full name as on your CNIC.';
      if (!cnicPattern.test(f.nationalIdNumber)) e.nationalidnumber = 'CNIC must be in the format 12345-1234567-1.';
      if (!/^[^@\s]+@[^@\s]+\.[^@\s]{2,}$/.test(f.email)) e.email = 'Enter a valid email address.';
      if (!phonePattern.test(f.phoneNumber.replace(/[\s-]/g, ''))) e.phonenumber = 'Enter a valid mobile number, e.g. +92 300 1234567.';
      const issues = passwordIssues(f.password);
      if (issues.length) e.password = `Password needs ${issues.join(', ')}.`;
      if (confirm !== f.password) e.confirm = 'Passwords do not match.';
    }
    if (i === 1) {
      if (f.homeAddress.trim().length < 5) e.homeaddress = 'Enter your home address.';
      if (!f.city.trim()) e.city = 'Enter your city.';
    }
    setFieldErrors(e);
    return Object.keys(e).length === 0;
  };

  const next = () => { if (validateStep(step)) { clear(); setStep(step + 1); } };

  const submit = async (e: FormEvent) => {
    e.preventDefault();
    if (step < 2) return next();
    setBusy(true);
    clear();
    try {
      await authApi.register({ ...f, phoneNumber: f.phoneNumber.replace(/[\s-]/g, '') });
      await login(f.email, f.password);
      toast('Your account has been created. Welcome to Harbor Bank!');
      const nextUrl = params.get('next');
      navigate(nextUrl && nextUrl.startsWith('/app') ? nextUrl : '/app/dashboard', { replace: true });
    } catch (ex) {
      capture(ex);
      // jump back to the step that contains the first server-side error
      const keys = ex && typeof ex === 'object' && 'fieldErrors' in ex ? Object.keys((ex as { fieldErrors: object }).fieldErrors).map(k => k.toLowerCase()) : [];
      if (keys.some(k => ['fullname', 'nationalidnumber', 'email', 'phonenumber', 'password'].includes(k))) setStep(0);
      else if (keys.some(k => ['homeaddress', 'city', 'residencystatus'].includes(k))) setStep(1);
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="auth">
      <div className="auth-card auth-card-wide">
        <div className="auth-aside">
          <span className="eyebrow light">Open an account</span>
          <h2>Three short steps to start your application</h2>
          <ol className="wizard-steps">
            {steps.map((s, i) => (
              <li key={s.title} className={i < step ? 'done' : i === step ? 'current' : ''}>
                <span>{i < step ? <Check size={14} /> : i + 1}</span>{s.title}
              </li>
            ))}
          </ol>
          <p className="small">Your CNIC and contact details are used for identity verification only. Passwords are stored as salted bcrypt hashes.</p>
        </div>
        <form className="auth-form" onSubmit={submit} noValidate>
          <span className="step-count">Step {step + 1} of 3</span>
          <h1>{steps[step].title}</h1>
          {formError && <Alert>{formError}</Alert>}

          {step === 0 && (
            <div className="form-grid">
              <Field label="Full name (as on CNIC)" error={err('fullName')} className="span-2"><input value={f.fullName} onChange={set('fullName')} autoComplete="name" /></Field>
              <Field label="CNIC number" error={err('nationalIdNumber')} hint="12345-1234567-1">
                <input value={f.nationalIdNumber} inputMode="numeric" onChange={e => setF({ ...f, nationalIdNumber: formatCnic(e.target.value) })} />
              </Field>
              <Field label="Mobile number" error={err('phoneNumber')} hint="+92 300 1234567"><input value={f.phoneNumber} onChange={set('phoneNumber')} autoComplete="tel" /></Field>
              <Field label="Email address" error={err('email')} className="span-2"><input type="email" value={f.email} onChange={set('email')} autoComplete="email" /></Field>
              <Field label="Password" error={err('password')} hint="8+ characters with upper, lower, number & symbol"><input type="password" value={f.password} onChange={set('password')} autoComplete="new-password" /></Field>
              <Field label="Confirm password" error={err('confirm')}><input type="password" value={confirm} onChange={e => setConfirm(e.target.value)} autoComplete="new-password" /></Field>
            </div>
          )}

          {step === 1 && (
            <div className="form-grid">
              <Field label="Home address" error={err('homeAddress')} className="span-2"><input value={f.homeAddress} onChange={set('homeAddress')} autoComplete="street-address" /></Field>
              <Field label="City" error={err('city')}><input value={f.city} onChange={set('city')} autoComplete="address-level2" /></Field>
              <Field label="Residency status" error={err('residencyStatus')}>
                <select value={f.residencyStatus} onChange={set('residencyStatus')}>
                  <option>Owned</option><option>Rented</option><option>Family</option><option>Company provided</option>
                </select>
              </Field>
            </div>
          )}

          {step === 2 && (
            <div className="form-grid">
              <Field label="Employer (if salaried)" hint="Optional" className="span-2"><input value={f.employerName} onChange={set('employerName')} /></Field>
              <Field label="Business name (if self-employed)" hint="Optional"><input value={f.businessName} onChange={set('businessName')} /></Field>
              <Field label="Business type" hint="Optional"><input value={f.businessType} onChange={set('businessType')} /></Field>
              <Field label="Business registration no." hint="Optional (SECP / NTN)" className="span-2"><input value={f.businessRegistrationNo} onChange={set('businessRegistrationNo')} /></Field>
            </div>
          )}

          <div className="wizard-actions">
            {step > 0 ? <button type="button" className="btn btn-ghost" onClick={() => setStep(step - 1)}><ArrowLeft size={16} /> Back</button> : <Link to="/login" className="btn btn-ghost">I already have an account</Link>}
            <button className="btn btn-primary" disabled={busy}>
              {busy ? <Spinner /> : null}{step < 2 ? <>Continue <ArrowRight size={16} /></> : 'Create account'}
            </button>
          </div>
        </form>
      </div>
    </section>
  );
}
