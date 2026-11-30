import { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { Bell, Languages, LogOut, Menu, Moon, Search, Sun, User } from 'lucide-react';
import api, { notifyChange } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useTheme } from '../context/ThemeContext';
import { ROLE_LABELS } from '../utils/permissions';
import { fmtDateTime } from '../utils/format';

const ROUTE_KEYS = {
  '/': 'dashboard',
  '/assets': 'assets',
  '/work-orders': 'workOrders',
  '/approval': 'approval',
  '/maintenance': 'maintenance',
  '/inventory': 'inventory',
  '/reports': 'reports',
  '/settings': 'settings',
  '/help': 'help',
};

const ROUTE_FALLBACKS = {
  '/work-orders': 'Request PO',
  '/approval': 'Approval',
};

const LEVEL_DOT = { danger: 'bg-brand-500', warning: 'bg-amber-400', info: 'bg-blue-500' };

function useOutsideClose(ref, onClose) {
  useEffect(() => {
    const h = (e) => ref.current && !ref.current.contains(e.target) && onClose();
    document.addEventListener('mousedown', h);
    return () => document.removeEventListener('mousedown', h);
  }, [ref, onClose]);
}

function Notifications({ t }) {
  const { warehouseId } = useFacility();
  const [open, setOpen] = useState(false);
  const [items, setItems] = useState([]);
  const ref = useRef(null);
  useOutsideClose(ref, () => setOpen(false));

  const load = async () => {
    try {
      const { data } = await api.get('/notifications/', { params: { page_size: 10, warehouse: warehouseId || undefined } });
      setItems(data.results || []);
    } catch {
      /* notifikasi tidak kritis */
    }
  };
  useEffect(() => {
    load();
    window.addEventListener('wms:data-changed', load);
    return () => window.removeEventListener('wms:data-changed', load);
  }, [warehouseId]); // eslint-disable-line react-hooks/exhaustive-deps

  const unread = items.filter((n) => !n.is_read).length;
  const markAll = async () => {
    await api.post('/notifications/read-all/');
    load();
  };
  const markOne = async (n) => {
    if (!n.is_read) {
      await api.post(`/notifications/${n.id}/read/`);
      load();
    }
  };

  return (
    <div className="relative" ref={ref}>
      <button
        onClick={() => setOpen((o) => !o)}
        className="relative rounded-lg p-2 text-ink-soft hover:bg-page"
        aria-label={t('notifications', 'Notifications')}
      >
        <Bell size={19} />
        {unread > 0 && <span className="absolute right-1.5 top-1.5 h-2 w-2 rounded-full bg-brand-500" />}
      </button>
      {open && (
        <div className="absolute right-0 z-40 mt-2 w-80 max-w-[calc(100vw-1.5rem)] rounded-xl border border-ink-line bg-card shadow-lg">
          <div className="flex items-center justify-between border-b border-ink-line px-4 py-3">
            <p className="text-sm font-semibold text-ink">{t('notifications', 'Notifications')}</p>
            {unread > 0 && (
              <button onClick={markAll} className="text-xs font-medium text-brand-600 hover:underline dark:text-brand-400">
                {t('markAllRead', 'Mark all read')}
              </button>
            )}
          </div>
          <ul className="max-h-80 divide-y divide-ink-line overflow-y-auto">
            {items.length === 0 && (
              <li className="px-4 py-6 text-center text-sm text-ink-muted">{t('noNotifications', 'No notifications.')}</li>
            )}
            {items.map((n) => (
              <li
                key={n.id}
                onClick={() => markOne(n)}
                className={`flex cursor-pointer gap-3 px-4 py-3 hover:bg-page ${n.is_read ? 'opacity-60' : ''}`}
              >
                <span className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${LEVEL_DOT[n.level]}`} />
                <div>
                  <p className="text-sm font-medium text-ink">{n.title}</p>
                  {n.message && <p className="text-xs text-ink-soft">{n.message}</p>}
                  <p className="mt-0.5 text-[11px] text-ink-muted">{fmtDateTime(n.created_at)}</p>
                </div>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  );
}

function ProfileMenu({ t }) {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const ref = useRef(null);
  useOutsideClose(ref, () => setOpen(false));

  return (
    <div className="relative" ref={ref}>
      <button onClick={() => setOpen((o) => !o)} className="flex items-center gap-2.5 rounded-lg p-1 hover:bg-page">
        <span className="flex h-9 w-9 items-center justify-center rounded-full bg-brand-500 text-white">
          <User size={18} />
        </span>
        <span className="hidden text-left leading-tight sm:block">
          <span className="block text-sm font-semibold text-ink">{user?.full_name}</span>
          <span className="block text-xs text-ink-muted">{ROLE_LABELS[user?.role] || user?.role}</span>
        </span>
      </button>
      {open && (
        <div className="absolute right-0 z-40 mt-2 w-48 rounded-xl border border-ink-line bg-card py-1 shadow-lg">
          <button
            className="flex w-full items-center gap-2 px-4 py-2 text-sm text-ink hover:bg-page"
            onClick={() => {
              setOpen(false);
              navigate('/settings');
            }}
          >
            <User size={16} /> {t('myProfile', 'My profile')}
          </button>
          <button
            className="flex w-full items-center gap-2 px-4 py-2 text-sm text-brand-600 hover:bg-page dark:text-brand-400"
            onClick={logout}
          >
            <LogOut size={16} /> {t('logout', 'Logout')}
          </button>
        </div>
      )}
    </div>
  );
}

export default function Navbar({ onMenu }) {
  const { pathname } = useLocation();
  const navigate = useNavigate();
  const [q, setQ] = useState('');

  const { lang, toggleLang, t } = useLanguage();
  const { dark, toggleTheme } = useTheme();

  const pageTitle =
    pathname === '/work-orders'
      ? t('requestPo', 'Request PO')
      : ROUTE_KEYS[pathname]
        ? t(ROUTE_KEYS[pathname], ROUTE_FALLBACKS[pathname])
        : t('brand', 'MUSASHI');

  const submit = (e) => {
    e.preventDefault();
    navigate(`/work-orders${q.trim() ? `?search=${encodeURIComponent(q.trim())}` : ''}`);
    notifyChange();
  };

  return (
    <header className="sticky top-0 z-20 flex h-16 items-center gap-3 border-b border-ink-line bg-card px-4 text-ink sm:px-6">
      <button
        className="rounded-lg p-2 text-ink-soft hover:bg-page lg:hidden"
        onClick={onMenu}
        aria-label={t('openMenu', 'Open menu')}
      >
        <Menu size={20} />
      </button>
      <h2 className="text-sm font-semibold text-ink">{pageTitle}</h2>

      <div className="ml-auto flex items-center gap-1.5 sm:gap-3">
        <form onSubmit={submit} className="relative hidden md:block">
          <Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-ink-muted" />
          <input
            className="input w-64 bg-page pl-9"
            placeholder={t('searchPlaceholder', 'Search assets, Request PO...')}
            value={q}
            onChange={(e) => setQ(e.target.value)}
          />
        </form>

        <button
          type="button"
          onClick={toggleLang}
          aria-label={t('toggleLang', 'Switch language')}
          title={t('toggleLang', 'Switch language')}
          className="flex items-center gap-1.5 rounded-lg border border-ink-line px-2.5 py-1.5 text-xs font-semibold text-ink-soft hover:bg-page"
        >
          <Languages size={15} />
          <span>{lang === 'en' ? 'ENG' : 'IND'}</span>
        </button>

        <button
          type="button"
          onClick={toggleTheme}
          aria-label={t('toggleTheme', 'Toggle dark mode')}
          title={t('toggleTheme', 'Toggle dark mode')}
          className="rounded-lg p-2 text-ink-soft hover:bg-page"
        >
          {dark ? <Sun size={19} className="text-amber-400" /> : <Moon size={19} />}
        </button>

        <Notifications t={t} />
        <ProfileMenu t={t} />
      </div>
    </header>
  );
}
