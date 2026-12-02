import { useEffect, useRef, useState } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { Bell, Languages, LogOut, Menu, Moon, Search, Sun, Trash2, User } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useTheme } from '../context/ThemeContext';
import { ROLE_LABELS } from '../utils/permissions';
import { fmtDateTime } from '../utils/format';
import { useToast } from '../context/ToastContext';
import { Modal } from './ui';

const ROUTE_KEYS = {
  '/': 'dashboard',
  '/assets': 'assets',
  '/pre-orders': 'requestPo',
  '/stock-requests': 'stockRequests',
  '/purchase-requests': 'purchaseRequests',
  '/approval': 'approval',
  '/maintenance': 'maintenance',
  '/inventory': 'inventory',
  '/reports': 'reports',
  '/settings': 'settings',
  '/help': 'help',
};

const ROUTE_FALLBACKS = {
  '/pre-orders': 'Request PO',
  '/stock-requests': 'Stock Requests',
  '/purchase-requests': 'Purchase Requests',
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
  const { user } = useAuth();
  const navigate = useNavigate();
  const toast = useToast();
  const [open, setOpen] = useState(false);
  const [items, setItems] = useState([]);
  const [unreadCount, setUnreadCount] = useState(0);
  const [clearAllOpen, setClearAllOpen] = useState(false);
  const [deletingId, setDeletingId] = useState(null);
  const ref = useRef(null);
  useOutsideClose(ref, () => setOpen(false));

  const load = async () => {
    try {
      const params = { warehouse: warehouseId || undefined };
      const [list, unread] = await Promise.all([
        api.get('/notifications/', { params: { ...params, page_size: 10 } }),
        api.get('/notifications/', { params: { ...params, is_read: false, page_size: 1 } }),
      ]);
      setItems(list.data.results || []);
      setUnreadCount(Number(unread.data.count) || 0);
    } catch {
      /* notifikasi tidak kritis */
    }
  };
  useEffect(() => {
    load();
    window.addEventListener('wms:data-changed', load);
    return () => window.removeEventListener('wms:data-changed', load);
  }, [warehouseId]); // eslint-disable-line react-hooks/exhaustive-deps

  const unread = unreadCount;
  const markAll = async () => {
    try {
      await api.post('/notifications/read-all/');
      setItems((current) => current.map((item) => ({ ...item, is_read: true })));
      setUnreadCount(0);
    } catch (error) {
      toast.error(errMsg(error));
    }
  };
  const markOne = async (n) => {
    try {
      if (!n.is_read) await api.post(`/notifications/${n.id}/read/`);
      setItems((current) => current.map((item) => item.id === n.id ? { ...item, is_read: true } : item));
      if (!n.is_read) setUnreadCount((count) => Math.max(0, count - 1));
      const fallbackTarget = n.related_entity_type === 'stock_request' && n.related_entity_id
        ? `/stock-requests?spbId=${n.related_entity_id}`
        : n.related_entity_type === 'purchase_request' && n.related_entity_id
          ? `${user?.role === 'super_admin' ? '/approval' : '/purchase-requests'}?purchaseRequestId=${n.related_entity_id}`
          : null;
      const target = n.target_url || fallbackTarget;
      setOpen(false);
      if (!target) {
        toast.error('Notifikasi ini tidak memiliki transaksi tujuan.');
        return;
      }
      if (!target.startsWith('/') || target.startsWith('//')) {
        toast.error('Tujuan notifikasi tidak valid.');
        return;
      }
      navigate(target);
    } catch (error) {
      toast.error(errMsg(error));
    }
  };

  const deleteOne = async (event, notification) => {
    event.stopPropagation();
    setDeletingId(notification.id);
    try {
      await api.delete(`/notifications/${notification.id}/`);
      setItems((current) => current.filter((item) => item.id !== notification.id));
      if (!notification.is_read) setUnreadCount((count) => Math.max(0, count - 1));
      notifyChange();
      toast.success(t('notificationDeleted', 'Notification deleted.'));
    } catch (error) {
      toast.error(errMsg(error));
    } finally {
      setDeletingId(null);
    }
  };

  const clearAll = async () => {
    setDeletingId('all');
    try {
      const { data } = await api.delete('/notifications/clear-all/');
      setItems((current) => current.filter((item) => !item.can_delete));
      setUnreadCount((count) => Math.max(0, count - Number(data.unread_deleted_count || 0)));
      setClearAllOpen(false);
      notifyChange();
      toast.success(t('notificationsCleared', 'Your notifications were cleared.'));
    } catch (error) {
      toast.error(errMsg(error));
    } finally {
      setDeletingId(null);
    }
  };

  return (
    <div className="relative" ref={ref}>
      <button
        onClick={() => setOpen((o) => !o)}
        className="relative rounded-lg p-2 text-ink-soft hover:bg-page"
        aria-label={`${t('notifications', 'Notifications')}${unread > 0 ? ` (${unread})` : ''}`}
      >
        <Bell size={19} />
        {unread > 0 && <span className="absolute -right-1 -top-1 min-w-4 rounded-full bg-brand-500 px-1 text-center text-[10px] font-semibold leading-4 text-white">{unread > 99 ? '99+' : unread}</span>}
      </button>
      {open && (
        <div className="absolute right-0 z-40 mt-2 w-80 max-w-[calc(100vw-1.5rem)] rounded-xl border border-ink-line bg-card shadow-lg">
          <div className="flex items-center justify-between border-b border-ink-line px-4 py-3">
            <p className="text-sm font-semibold text-ink">{t('notifications', 'Notifications')}</p>
            <div className="flex items-center gap-3">
              {unread > 0 && (
                <button onClick={markAll} className="text-xs font-medium text-brand-600 hover:underline dark:text-brand-400">
                  {t('markAllRead', 'Mark all read')}
                </button>
              )}
              <button onClick={() => setClearAllOpen(true)} className="text-xs font-medium text-brand-600 hover:underline dark:text-brand-400">
                {t('clearAllNotifications', 'Clear all')}
              </button>
            </div>
          </div>
          <ul className="max-h-80 divide-y divide-ink-line overflow-y-auto">
            {items.length === 0 && (
              <li className="px-4 py-6 text-center text-sm text-ink-muted">{t('noNotifications', 'No notifications.')}</li>
            )}
            {items.map((n) => (
              <li key={n.id} className={`flex items-center gap-1 px-2 hover:bg-page ${n.is_read ? 'opacity-60' : ''}`}>
                <button
                  type="button"
                  onClick={() => markOne(n)}
                  className="flex min-w-0 flex-1 cursor-pointer gap-3 px-2 py-3 text-left"
                >
                  <span className={`mt-1.5 h-2 w-2 shrink-0 rounded-full ${n.related_entity_type === 'maintenance_plan' ? 'ring-2 ring-violet-400 ring-offset-1 bg-violet-600' : n.related_entity_type === 'inventory_item' ? 'ring-1 ring-amber-500 bg-amber-400' : LEVEL_DOT[n.level] || 'bg-gray-400'}`} />
                  <span className="min-w-0">
                    <span className="block text-sm font-medium text-ink">{n.title}</span>
                    {n.message && <span className="block break-words text-xs text-ink-soft">{n.message}</span>}
                    <span className="mt-0.5 block text-[11px] text-ink-muted">{fmtDateTime(n.created_at)}</span>
                  </span>
                </button>
                {n.can_delete && (
                  <button
                    type="button"
                    onClick={(event) => deleteOne(event, n)}
                    disabled={deletingId === n.id}
                    className="shrink-0 rounded-md p-2 text-ink-muted hover:bg-brand-50 hover:text-brand-600 disabled:opacity-50"
                    title={t('deleteNotification', 'Delete notification')}
                    aria-label={t('deleteNotification', 'Delete notification')}
                  >
                    <Trash2 size={15} />
                  </button>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
      <Modal open={clearAllOpen} onClose={() => setClearAllOpen(false)} title={t('clearAllNotifications', 'Clear all notifications')}>
        <div className="space-y-4">
          <p className="text-sm text-ink-soft">{t('confirmClearAllNotifications', 'Are you sure you want to clear all your notifications?')}</p>
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setClearAllOpen(false)} disabled={deletingId === 'all'}>
              {t('cancel', 'Cancel')}
            </button>
            <button type="button" className="btn-primary" onClick={clearAll} disabled={deletingId === 'all'}>
              {deletingId === 'all' && <Trash2 size={15} />} {t('clearAllNotifications', 'Clear all')}
            </button>
          </div>
        </div>
      </Modal>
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
    pathname === '/pre-orders'
      ? t('requestPo', 'Request PO')
      : ROUTE_KEYS[pathname]
        ? t(ROUTE_KEYS[pathname], ROUTE_FALLBACKS[pathname])
        : t('brand', 'MUSASHI');

  const submit = (e) => {
    e.preventDefault();
    navigate(`/pre-orders${q.trim() ? `?search=${encodeURIComponent(q.trim())}` : ''}`);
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
