import { useEffect, useState } from 'react';
import { Link, NavLink, Outlet, useLocation } from 'react-router-dom';
import { ArrowRight, Lock, Menu, TrendingDown, TrendingUp, X } from 'lucide-react';
import { kiborApi } from '../api/endpoints';
import type { KiborSheet } from '../api/types';
import { homeFor, useAuth } from '../auth/AuthContext';
import { Logo } from '../components/brand';
import { useScrolled } from '../lib/motion';
import { ServiceBanner, useServiceStatus } from '../components/ServiceStatus';
import { date } from '../lib/format';

export function KiborStrip({ sheet }: { sheet: KiborSheet | null }) {
  if (!sheet?.rates.length) return null;
  return (
    <div className="kibor-strip">
      <div className="wrap kibor-strip-inner">
        <span className="kibor-strip-title">KIBOR · {date(sheet.effectiveDate)}</span>
        <div className="kibor-strip-rates">
          {sheet.rates.map(r => (
            <span key={r.tenor} className="kibor-chip">
              {r.tenorLabel} <b>{r.offer.toFixed(2)}%</b>
              {r.changeBps !== null && r.changeBps !== 0 && (
                <em className={r.changeBps < 0 ? 'down' : 'up'}>{r.changeBps < 0 ? <TrendingDown size={12} /> : <TrendingUp size={12} />}{Math.abs(r.changeBps).toFixed(0)}bp</em>
              )}
            </span>
          ))}
        </div>
        <Link to="/rates" className="kibor-strip-link">Rate sheet <ArrowRight size={13} /></Link>
      </div>
    </div>
  );
}

export function PublicLayout() {
  const { user } = useAuth();
  const [sheet, setSheet] = useState<KiborSheet | null>(null);
  const [open, setOpen] = useState(false);
  const location = useLocation();
  const scrolled = useScrolled(24);
  const service = useServiceStatus();
  const onHero = location.pathname === '/';
  const transparent = onHero && !scrolled && !open;

  useEffect(() => { kiborApi.current().then(setSheet).catch(() => setSheet(null)); }, []);
  useEffect(() => { setOpen(false); window.scrollTo(0, 0); }, [location.pathname]);

  return (
    <div className={`public ${onHero ? 'public-hero' : ''}`}>
      {!onHero && <KiborStrip sheet={sheet} />}
      <header className={`site-header ${transparent ? 'is-transparent' : ''} ${scrolled ? 'is-scrolled' : ''}`}>
        <div className="wrap site-header-inner">
          <Link to="/" aria-label="Harbor Bank home"><Logo light={transparent} /></Link>
          <nav className={`site-nav ${open ? 'open' : ''}`}>
            <NavLink to="/" end>Home</NavLink>
            <NavLink to="/products">Loan products</NavLink>
            <NavLink to="/calculator">Eligibility calculator</NavLink>
            <NavLink to="/rates">KIBOR rates</NavLink>
          </nav>
          <div className="site-actions">
            {user ? (
              <Link className="btn btn-primary" to={homeFor(user.role)}>Go to dashboard <ArrowRight size={16} /></Link>
            ) : (
              <>
                <Link className="btn btn-ghost" to="/login"><Lock size={15} /> Sign in</Link>
                <Link className="btn btn-primary" to="/register">Open an account</Link>
              </>
            )}
            <button className="icon-btn nav-toggle" aria-label="Menu" onClick={() => setOpen(o => !o)}>{open ? <X size={20} /> : <Menu size={20} />}</button>
          </div>
        </div>
      </header>
      <main><Outlet context={{ sheet }} /></main>
      <ServiceBanner state={service} onRetry={() => window.location.reload()} />
      <footer className="site-footer">
        <div className="footer-glow" aria-hidden />
        <div className="wrap footer-grid">
          <div>
            <Logo light />
            <p>Transparent, KIBOR-linked financing with independent dual-officer review. Documents are encrypted at rest with AES-256.</p>
          </div>
          <div>
            <h5>Borrow</h5>
            <Link to="/products">Auto & bike finance</Link>
            <Link to="/products">Home & property finance</Link>
            <Link to="/products">Business & personal finance</Link>
          </div>
          <div>
            <h5>Tools</h5>
            <Link to="/calculator">Eligibility calculator</Link>
            <Link to="/rates">KIBOR rate sheet</Link>
            <Link to="/register">Apply online</Link>
          </div>
          <div>
            <h5>Responsible lending</h5>
            <p className="small">Installments are capped at 40% of qualifying income (within the SBP 50% debt-burden limit). Indicative rates change with KIBOR.</p>
          </div>
        </div>
        <div className="wrap footer-bottom">
          <span>© {new Date().getFullYear()} Harbor Bank — Final Year Project demonstration (PTUT). Not a real bank.</span>
          <span>Rates shown are illustrative unless published from the official SBP KIBOR sheet.</span>
        </div>
      </footer>
    </div>
  );
}
