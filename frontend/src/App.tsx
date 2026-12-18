import { lazy, Suspense } from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, homeFor, useAuth } from './auth/AuthContext';
import { RequireRole } from './auth/RequireRole';
import { ToastProvider } from './components/toast';
import { PageLoader } from './components/ui';
import { AppLayout } from './layouts/AppLayout';
import { PublicLayout } from './layouts/PublicLayout';
import { EligibilityCalculator } from './components/EligibilityCalculator';
import { PageHeader } from './components/ui';

const LandingPage = lazy(() => import('./pages/public/LandingPage'));
const ProductsPage = lazy(() => import('./pages/public/ProductsPage'));
const CalculatorPage = lazy(() => import('./pages/public/CalculatorPage'));
const RatesPage = lazy(() => import('./pages/public/RatesPage'));
const LoginPage = lazy(() => import('./pages/public/LoginPage'));
const RegisterPage = lazy(() => import('./pages/public/RegisterPage'));
const CustomerDashboard = lazy(() => import('./pages/customer/CustomerDashboard'));
const ApplyPage = lazy(() => import('./pages/customer/ApplyPage'));
const RepaymentsPage = lazy(() => import('./pages/customer/RepaymentsPage'));
const ReviewQueuePage = lazy(() => import('./pages/officer/ReviewQueuePage'));
const AdminOverviewPage = lazy(() => import('./pages/admin/AdminOverviewPage'));
const AdminApplicationsPage = lazy(() => import('./pages/admin/AdminApplicationsPage'));
const AdminProductsPage = lazy(() => import('./pages/admin/AdminProductsPage'));
const AdminKiborPage = lazy(() => import('./pages/admin/AdminKiborPage'));
const AdminUsersPage = lazy(() => import('./pages/admin/AdminUsersPage'));
const ApplicationDetailPage = lazy(() => import('./pages/shared/ApplicationDetailPage'));
const PaymentsPage = lazy(() => import('./pages/shared/PaymentsPage'));
const ProfilePage = lazy(() => import('./pages/shared/ProfilePage'));
const NotFoundPage = lazy(() => import('./pages/shared/NotFoundPage'));

const RoleHome = () => {
  const { user } = useAuth();
  return <Navigate to={user ? homeFor(user.role) : '/login'} replace />;
};

const AppCalculator = () => (
  <>
    <PageHeader eyebrow="Tools" title="Eligibility calculator" subtitle="Today's KIBOR + spread pricing with the 40% debt-burden test." />
    <EligibilityCalculator />
  </>
);

export default function App() {
  return (
    <BrowserRouter>
      <ToastProvider>
        <AuthProvider>
          <Suspense fallback={<PageLoader />}>
            <Routes>
              <Route element={<PublicLayout />}>
                <Route index element={<LandingPage />} />
                <Route path="products" element={<ProductsPage />} />
                <Route path="calculator" element={<CalculatorPage />} />
                <Route path="rates" element={<RatesPage />} />
                <Route path="login" element={<LoginPage />} />
                <Route path="register" element={<RegisterPage />} />
              </Route>

              <Route path="app" element={<RequireRole><AppLayout /></RequireRole>}>
                <Route path="dashboard" element={<RequireRole roles={['Customer']}><CustomerDashboard /></RequireRole>} />
                <Route path="apply" element={<RequireRole roles={['Customer']}><ApplyPage /></RequireRole>} />
                <Route path="repayments" element={<RequireRole roles={['Customer']}><RepaymentsPage /></RequireRole>} />
                <Route path="reviews" element={<RequireRole roles={['LoanOfficer']}><ReviewQueuePage /></RequireRole>} />
                <Route path="admin" element={<RequireRole roles={['Administrator']}><AdminOverviewPage /></RequireRole>} />
                <Route path="admin/applications" element={<RequireRole roles={['Administrator']}><AdminApplicationsPage /></RequireRole>} />
                <Route path="admin/products" element={<RequireRole roles={['Administrator']}><AdminProductsPage /></RequireRole>} />
                <Route path="admin/kibor" element={<RequireRole roles={['Administrator']}><AdminKiborPage /></RequireRole>} />
                <Route path="admin/users" element={<RequireRole roles={['Administrator']}><AdminUsersPage /></RequireRole>} />
                <Route path="applications/:id" element={<ApplicationDetailPage />} />
                <Route path="payments" element={<RequireRole roles={['LoanOfficer', 'Administrator']}><PaymentsPage /></RequireRole>} />
                <Route path="calculator" element={<AppCalculator />} />
                <Route path="profile" element={<ProfilePage />} />
                <Route index element={<RoleHome />} />
              </Route>

              <Route path="*" element={<NotFoundPage />} />
            </Routes>
          </Suspense>
        </AuthProvider>
      </ToastProvider>
    </BrowserRouter>
  );
}
