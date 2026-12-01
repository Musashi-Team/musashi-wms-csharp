import { useCallback, useEffect, useState } from 'react';
import { Outlet } from 'react-router-dom';
import api, { notifyChange } from '../api/client';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import Navbar from './Navbar';
import Sidebar from './Sidebar';
import { Spinner } from './ui';

const REFRESH_INTERVAL_MS = 5 * 60 * 1000; // 15 menit

export default function Layout() {
  const { warehouseId, current, ready } = useFacility();
  const { t, lang } = useLanguage();
  const [menuOpen, setMenuOpen] = useState(false);
  const [activePreOrders, setActivePreOrders] = useState(0);
  const [lastSynced, setLastSynced] = useState(() => new Date());
  const [nextRefresh, setNextRefresh] = useState(() => new Date(Date.now() + REFRESH_INTERVAL_MS));

  const locale = lang === 'id' ? 'id-ID' : 'en-GB';

  const fetchStats = useCallback(() => {
    if (!warehouseId) return Promise.resolve();
    return api
      .get('/dashboard/stats/', { params: { warehouse: warehouseId } })
      .then((r) => setActivePreOrders(r.data.pre_orders.active))
      .catch(() => {});
  }, [warehouseId]);

  const syncNow = useCallback(async ({ broadcastChange = false } = {}) => {
    const now = new Date();
    await fetchStats();
    if (broadcastChange) {
      notifyChange();
    }
    setLastSynced(now);
    setNextRefresh(new Date(now.getTime() + REFRESH_INTERVAL_MS));
  }, [fetchStats]);

  // Badge jumlah Request PO aktif di sidebar + listener perubahan data
  useEffect(() => {
    if (!warehouseId) return undefined;
    syncNow({ broadcastChange: false });

    const onDataChanged = () => {
      fetchStats();
      setLastSynced(new Date());
    };

    window.addEventListener('wms:data-changed', onDataChanged);
    return () => window.removeEventListener('wms:data-changed', onDataChanged);
  }, [warehouseId, syncNow, fetchStats]);

  // Auto refresh setiap 15 menit
  useEffect(() => {
    if (!warehouseId) return undefined;
    const initialNext = new Date(Date.now() + REFRESH_INTERVAL_MS);
    setNextRefresh(initialNext);

    const timer = window.setInterval(() => {
      syncNow({ broadcastChange: true });
    }, REFRESH_INTERVAL_MS);

    return () => window.clearInterval(timer);
  }, [warehouseId, syncNow]);

  return (
    <div className="min-h-screen bg-page text-ink transition-colors duration-50">
      <Sidebar open={menuOpen} onClose={() => setMenuOpen(false)} activePreOrders={activePreOrders} />
      <div className="lg:pl-64">
        <Navbar onMenu={() => setMenuOpen(true)} />
        <main className="mx-auto max-w-[1400px] px-4 py-6 sm:px-6">
          {!ready ? (
            <div className="flex justify-center py-20">
              <Spinner />
            </div>
          ) : !current ? (
            <div className="card p-8 text-center text-sm text-ink-soft">
              {t('noWarehouseNotice', 'Belum ada warehouse. Buat warehouse terlebih dahulu di menu Settings.')}
            </div>
          ) : (
            <Outlet />
          )}
        </main>
        <footer className="flex flex-wrap items-center justify-between gap-2 px-6 pb-6 text-[11px] text-ink-muted">
          <div className="flex flex-wrap items-center gap-x-3 gap-y-1">
            <span>
              {t('lastSynced', 'Last synced')}: {lastSynced.toLocaleString(locale)}
            </span>
            <span>•</span>
            <span>
              {t('nextRefresh', 'Next refresh')}: {nextRefresh.toLocaleString(locale)}
            </span>
          </div>
          <span>Musashi - Warehouse Maintenance System</span>
        </footer>
      </div>
    </div>
  );
}