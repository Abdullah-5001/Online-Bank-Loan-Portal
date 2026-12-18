import { useEffect, useState } from 'react';
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom';
import {
  BadgePercent, Banknote, Bell, ClipboardCheck, FilePlus2, FolderKanban, Gauge, LayoutDashboard, LogOut, Menu, Package, Receipt,
  ShieldCheck, Users, X,
} from 'lucide-react';
import { kiborApi } from '../api/endpoints';
import type { KiborSheet, Role } from '../api/types';
import { useAuth } from '../auth/AuthContext';
import { Logo } from '../components/brand';
import { initials } from '../lib/format';
import { ServiceBanner, useServiceStatus } from '../components/ServiceStatus';
import type { ReactNode } from 'react';

const nav: Record<Role, { to: string; label: string; icon: ReactNode }[]> = {
  Customer: [
    { to: '/app/dashboard', label: 'Overview', icon: <LayoutDashboard size={18} /> },
    { to: '/app/apply', label: 'Apply for a loan', icon: <FilePlus2 size={18} /> },
    { to: '/app/repayments', label: 'Repayments', icon: <Receipt size={18} /> },
    { to: '/app/calculator', label: 'Eligibility calculator', icon: <Gauge size={18} /> },
  ],
  LoanOfficer: [
    { to: '/app/reviews', label: 'Review queue', icon: <ClipboardCheck size={18} /> },
    { to: '/app/payments', label: 'Payment log', icon: <Receipt size={18} /> },
    { to: '/app/calculator', label: 'Eligibility calculator', icon: <Gauge size={18} /> },
  ],
  Administrator: [
    { to: '/app/admin', label: 'Overview', icon: <LayoutDashboard size={18} /> },
    { to: '/app/admin/applications', label: 'Applications', icon: <FolderKanban size={18} /> },
    { to: '/app/admin/products', label: 'Loan products', icon: <Package size={18} /> },
    { to: '/app/admin/kibor', label: 'KIBOR rates', icon: <BadgePercent size={18} /> },
    { to: '/app/admin/users', label: 'Users & staff', icon: <Users size={18} /> },
    { to: '/app/payments', label: 'Payment log', icon: <Banknote size={18} /> },
  ],
};

export function AppLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const [open, setOpen] = useState(false);
  const [sheet, setSheet] = useState<KiborSheet | null>(null);
  const service = useServiceStatus();

  useEffect(() => { kiborApi.current().then(setSheet).catch(() => undefined); }, []);
  useEffect(() => setOpen(false), [location.pathname]);
  if (!user) return null;

  const oneYear = sheet?.rates.find(r => r.tenor === 'OneYear');
  const threeMonth = sheet?.rates.find(r => r.tenor === 'ThreeMonths');

  return (
    <div className={`app ${open ? 'nav-open' : ''}`}>
      <aside className="sidebar">
        <div className="sidebar-brand"><Logo light /></div>
        <div className="sidebar-role"><ShieldCheck size={14} /> {user.roleLabel} workspace</div>
        <nav className="sidebar-nav">
          {nav[user.role].map(item => (
            <NavLink key={item.to} to={item.to} end={item.to === '/app/admin'}>{item.icon}<span>{item.label}</span></NavLink>
          ))}
        </nav>
        {sheet?.rates.length ? (
          <div className="sidebar-kibor">
            <span>Today's benchmark</span>
            <div><small>3M KIBOR</small><b>{threeMonth?.offer.toFixed(2)}%</b></div>
            <div><small>1Y KIBOR</small><b>{oneYear?.offer.toFixed(2)}%</b></div>
          </div>
        ) : null}
        <button className="sidebar-logout" onClick={async () => { await logout(); navigate('/login'); }}><LogOut size={17} /> Sign out</button>
      </aside>
      <div className="app-main">
        <header className="topbar">
          <button className="icon-btn nav-toggle" aria-label="Menu" onClick={() => setOpen(o => !o)}>{open ? <X size={20} /> : <Menu size={20} />}</button>
          <div className="topbar-spacer" />
          {user.role === 'Administrator' && <NavLink to="/app/admin/applications?status=Pending" className="icon-btn" aria-label="Pending applications"><Bell size={18} /></NavLink>}
          <NavLink to="/app/profile" className="user-chip">
            <span className="avatar">{initials(user.fullName)}</span>
            <span className="user-chip-text"><b>{user.fullName}</b><small>{user.roleLabel}</small></span>
          </NavLink>
        </header>
        <main className="app-content"><Outlet /></main>
        <ServiceBanner state={service} onRetry={() => window.location.reload()} />
      </div>
      <div className="scrim" onClick={() => setOpen(false)} />
    </div>
  );
}
