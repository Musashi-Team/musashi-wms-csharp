import { useEffect, useState } from 'react';
import { NavLink } from 'react-router-dom';
import { BarChart3, Box, Building2, CalendarClock, CheckSquare, ChevronDown, ClipboardList, Factory, HelpCircle, LayoutDashboard, Package, Settings, ShoppingCart, Wrench, X } from 'lucide-react';
import Logo from './Logo';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { can } from '../utils/permissions';

const PLANT_STORAGE_KEY = 'musashi_selected_plant_v1';

function Item({ item, badge, onNavigate }) {
  const Icon = item.icon;
  return (
    <NavLink
      to={item.to}
      end={item.end}
      onClick={onNavigate}
      className={({ isActive }) =>
        `flex items-center gap-2.5 rounded-lg px-3 py-1.5 text-sm font-medium transition ${
          isActive
            ? 'bg-brand-50 text-brand-600 dark:bg-brand-950/60 dark:text-brand-400'
            : 'text-ink-soft hover:bg-page hover:text-ink'
        }`
      }
    >
      <Icon size={17} />
      <span className="flex-1">{item.label}</span>
      {item.badge && badge > 0 && (
        <span className="rounded-full bg-ink-line px-2 py-0.5 text-[11px] font-semibold text-ink-soft">{badge}</span>
      )}
    </NavLink>
  );
}

export default function Sidebar({ open, onClose, activePreOrders }) {
  const { user } = useAuth();
  const { warehouses, warehouseId, current, select } = useFacility();
  const { t } = useLanguage();
  const [plantId, setPlantId] = useState(() => {
    try {
      return localStorage.getItem(PLANT_STORAGE_KEY) || '';
    } catch {
      return '';
    }
  });

  const plants = Array.isArray(current?.zones) ? current.zones : [];
  const selectedPlant = plants.find((p) => String(p.id) === String(plantId)) || null;

  useEffect(() => {
    if (!plantId) return;
    const exists = plants.some((p) => String(p.id) === String(plantId));
    if (!exists) {
      setPlantId('');
      try {
        localStorage.removeItem(PLANT_STORAGE_KEY);
      } catch {
        /* abaikan error penyimpanan lokal */
      }
      window.dispatchEvent(new CustomEvent('wms:plant-changed', { detail: { plantId: '', plant: null, warehouseId } }));
    }
  }, [warehouseId, plants, plantId]);

  const handleWarehouseChange = (nextWarehouseId) => {
    setPlantId('');
    try {
      localStorage.removeItem(PLANT_STORAGE_KEY);
    } catch {
      /* abaikan error penyimpanan lokal */
    }
    select(nextWarehouseId);
    window.dispatchEvent(new CustomEvent('wms:plant-changed', { detail: { plantId: '', plant: null, warehouseId: nextWarehouseId } }));
  };

  const handlePlantChange = (nextPlantId) => {
    setPlantId(nextPlantId);
    const matched = plants.find((p) => String(p.id) === String(nextPlantId)) || null;
    try {
      if (nextPlantId) localStorage.setItem(PLANT_STORAGE_KEY, String(nextPlantId));
      else localStorage.removeItem(PLANT_STORAGE_KEY);
    } catch {
      /* abaikan error penyimpanan lokal */
    }
    window.dispatchEvent(
      new CustomEvent('wms:plant-changed', {
        detail: { plantId: nextPlantId, plant: matched, warehouseId },
      })
    );
  };

  const MAIN = [
    { to: '/', label: t('dashboard', 'Dashboard'), icon: LayoutDashboard, end: true },
    { to: '/assets', label: t('assets', 'Assets'), icon: Box },
    ...(user?.role === 'warehouse_staff' ? [{ to: '/stock-requests', label: 'Request Items', icon: ClipboardList }] : []),
    ...(user?.role === 'warehouse_admin' ? [
      { to: '/stock-requests', label: 'Checking Request', icon: ClipboardList },
      { to: '/purchase-requests', label: 'Purchase Requests', icon: ShoppingCart },
    ] : []),
    ...(can(user, 'preOrderApprove') ? [{ to: '/approval', label: 'Purchase Approval', icon: CheckSquare }] : []),
    { to: '/maintenance', label: t('maintenance', 'Maintenance Plan'), icon: CalendarClock },
    { to: '/inventory', label: t('inventory', 'Inventory'), icon: Package },
    { to: '/reports', label: t('reports', 'Reports'), icon: BarChart3 },
  ];

  const SECONDARY = [
    { to: '/settings', label: t('settings', 'Settings'), icon: Settings },
    { to: '/help', label: t('help', 'Help Center'), icon: HelpCircle },
  ];

  return (
    <>
      {open && <div className="fixed inset-0 z-30 bg-black/40 lg:hidden" onClick={onClose} />}
      <aside
        className={`fixed inset-y-0 left-0 z-40 flex w-64 flex-col overflow-hidden border-r border-ink-line bg-card transition-transform lg:translate-x-0 ${
          open ? 'translate-x-0' : '-translate-x-full'
        }`}
      >
        <button
          className="absolute right-3 top-3 rounded p-1 text-ink-muted hover:bg-page lg:hidden"
          onClick={onClose}
          aria-label={t('closeMenu', 'Close menu')}
        >
          <X size={18} />
        </button>
        <div className="border-b border-ink-line px-4 py-4">
          <Logo />
        </div>

        <nav className="flex-1 overflow-y-auto px-3 py-3 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden">
          <p className="mb-1.5 px-3 text-[10px] font-semibold uppercase tracking-wider text-ink-muted">{t('workspace', 'Workspace')}</p>
          <div className="space-y-0.5">
            {MAIN.map((i) => (
              <Item key={i.to} item={i} badge={activePreOrders} onNavigate={onClose} />
            ))}
          </div>
          <div className="my-2.5 border-t border-ink-line" />
          <div className="space-y-0.5">
            {SECONDARY.map((i) => (
              <Item key={i.to} item={i} onNavigate={onClose} />
            ))}
          </div>
        </nav>

        <div className="m-2.5 space-y-2 rounded-lg bg-page p-2.5">
          <div>
            <p className="text-[10px] font-semibold uppercase tracking-wider text-ink-muted">{t('currentFacility', 'Current facility')}</p>
            <div className="mt-1 flex items-center gap-2 text-xs font-semibold text-ink">
              <Building2 size={15} className="text-ink-soft shrink-0" />
              <span className="truncate">{current?.name || t('noWarehouse', 'No warehouse')}</span>
            </div>
            <div className="relative mt-1.5">
              <select
                className="w-full appearance-none rounded-md border border-ink-line bg-card py-1 pl-2 pr-7 text-xs text-ink-soft focus:outline-none focus:ring-2 focus:ring-brand-100 dark:focus:ring-brand-900/40"
                value={warehouseId}
                onChange={(e) => handleWarehouseChange(e.target.value)}
                aria-label={t('selectWarehouse', 'Select warehouse')}
              >
                {warehouses.map((w) => (
                  <option key={w.id} value={w.id}>
                    {w.name} ({w.code})
                  </option>
                ))}
              </select>
              <ChevronDown size={14} className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 text-ink-muted" />
            </div>
          </div>

          <div className="border-t border-ink-line pt-2">
            <p className="text-[10px] font-semibold uppercase tracking-wider text-ink-muted">{t('plantFilter', 'Plant')}</p>
            <div className="mt-1 flex items-center gap-2 text-xs font-medium text-ink-soft">
              <Factory size={14} className="text-ink-muted shrink-0" />
              <span className="truncate">{selectedPlant ? selectedPlant.name : t('allPlants', 'All plants')}</span>
            </div>
            <div className="relative mt-1">
              <select
                className="w-full appearance-none rounded-md border border-ink-line bg-card py-1 pl-2 pr-7 text-xs text-ink-soft focus:outline-none focus:ring-2 focus:ring-brand-100 dark:focus:ring-brand-900/40"
                value={plantId}
                onChange={(e) => handlePlantChange(e.target.value)}
                aria-label={t('selectPlant', 'Select plant')}
              >
                <option value="">{t('allPlants', 'All plants')}</option>
                {plants.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.name} {p.code ? `(${p.code})` : ''}
                  </option>
                ))}
              </select>
              <ChevronDown size={14} className="pointer-events-none absolute right-2 top-1/2 -translate-y-1/2 text-ink-muted" />
            </div>
          </div>
        </div>
      </aside>
    </>
  );
}