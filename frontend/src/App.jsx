import { Navigate, Route, Routes } from 'react-router-dom';
import Layout from './components/Layout';
import { Spinner } from './components/ui';
import { useAuth } from './context/AuthContext';
import { FacilityProvider } from './context/FacilityContext';
import { LanguageProvider } from './context/LanguageContext';
import { ThemeProvider } from './context/ThemeContext';
import { can } from './utils/permissions';
import Assets from './pages/Assets';
import Approval from './pages/Approval';
import Dashboard from './pages/Dashboard';
import Help from './pages/Help';
import Inventory from './pages/Inventory';
import Login from './pages/Login';
import Maintenance from './pages/Maintenance';
import Reports from './pages/Reports';
import Settings from './pages/Settings';
import StockRequests from './pages/StockRequests';
import PurchaseRequests from './pages/PurchaseRequests';
import PurchaseOrderVerification from './pages/PurchaseOrderVerification';

function ProtectedRoutes() {
  const { user, loading } = useAuth();
  if (loading) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-page text-ink dark:bg-slate-950 dark:text-slate-100">
        <Spinner />
      </div>
    );
  }
  if (!user) return <Navigate to="/login" replace />;
  return (
    <FacilityProvider>
      <Layout />
    </FacilityProvider>
  );
}

function SuperAdminRoute({ children }) {
  const { user } = useAuth();
  return can(user, 'preOrderApprove') ? children : <Navigate to="/" replace />;
}

function WarehouseAdminRoute({ children }) {
  const { user } = useAuth();
  return user?.role === 'warehouse_admin'
    ? children
    : <Navigate to="/" replace />;
}

export default function App() {
  return (
    <ThemeProvider>
      <LanguageProvider>
        <Routes>
          <Route path="/login" element={<Login />} />
          <Route path="/verify-purchase-order/:token" element={<PurchaseOrderVerification />} />
          <Route element={<ProtectedRoutes />}>
            <Route path="/" element={<Dashboard />} />
            <Route path="/assets" element={<Assets />} />
            <Route path="/stock-requests" element={<StockRequests />} />
            <Route path="/purchase-requests" element={<WarehouseAdminRoute><PurchaseRequests /></WarehouseAdminRoute>} />
            <Route path="/pre-orders" element={<Navigate to="/stock-requests" replace />} />
            <Route path="/work-orders" element={<Navigate to="/maintenance" replace />} />
            <Route path="/approval" element={<SuperAdminRoute><Approval /></SuperAdminRoute>} />
            <Route path="/maintenance" element={<Maintenance />} />
            <Route path="/inventory" element={<Inventory />} />
            <Route path="/reports" element={<Reports />} />
            <Route path="/settings" element={<Settings />} />
            <Route path="/help" element={<Help />} />
          </Route>
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </LanguageProvider>
    </ThemeProvider>
  );
}
