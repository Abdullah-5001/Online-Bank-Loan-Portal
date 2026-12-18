import { Bike, Building2, BriefcaseBusiness, CarFront, Home, WalletCards } from 'lucide-react';
import type { LoanCategory } from '../api/types';

export const Logo = ({ light }: { light?: boolean }) => (
  <span className={`logo ${light ? 'logo-light' : ''}`}>
    <svg viewBox="0 0 64 64" width="32" height="32" aria-hidden>
      <rect width="64" height="64" rx="14" fill={light ? '#ffffff' : '#14295f'} />
      <path d="M18 46V18h6v11h16V18h6v28h-6V35H24v11z" fill="#c99a3b" />
    </svg>
    <span className="logo-text">Harbor<b>Bank</b></span>
  </span>
);

export const CategoryIcon = ({ category, size = 20 }: { category: LoanCategory; size?: number }) => {
  const props = { size, strokeWidth: 1.8 };
  switch (category) {
    case 'Car': return <CarFront {...props} />;
    case 'Bike': return <Bike {...props} />;
    case 'House': return <Home {...props} />;
    case 'Property': return <Building2 {...props} />;
    case 'BusinessAssets': return <BriefcaseBusiness {...props} />;
    default: return <WalletCards {...props} />;
  }
};
