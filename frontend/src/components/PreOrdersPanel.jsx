import { useEffect, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { ArrowDown, ArrowUp, ArrowRight, Eye, MoreHorizontal, Pencil, Plus, Trash2 } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import useList from '../hooks/useList';
import { can } from '../utils/permissions';
import { ConfirmDialog, DataTable, FilterDropdown, Pagination, PriorityBadge, SearchInput, StatusBadge } from './ui';
import PreOrderDetail from './PreOrderDetail';
import PreOrderForm, { PRIORITY_OPTIONS, STATUS_OPTIONS } from './PreOrderForm';

function formatDueDate(value, lang) {
  if (!value) return '-';
  const date = new Date(value.length === 10 ? `${value}T00:00:00` : value);
  return Number.isNaN(date.getTime())
    ? '-'
    : date.toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
}

/**
 * Panel tabel Request PO.
 * compact=true  -> versi dashboard ("Priority Request PO", hanya PO aktif, 5 baris)
 * compact=false -> halaman Request PO (semua fitur CRUD)
 */
export default function PreOrdersPanel({ compact = false, counts }) {
  const { user } = useAuth();
  const { warehouseId } = useFacility();
  const { t, lang } = useLanguage();
  const toast = useToast();
  const [searchParams, setSearchParams] = useSearchParams();

  const [search, setSearch] = useState(compact ? '' : searchParams.get('search') || '');
  const [tab, setTab] = useState('all');
  const [status, setStatus] = useState('');
  const [priority, setPriority] = useState('');
  const [ordering, setOrdering] = useState('due_date');
  const [page, setPage] = useState(1);
  const [detailId, setDetailId] = useState(null);
  const [editing, setEditing] = useState(undefined); // undefined = tertutup, null = baru, object = edit
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  // Pencarian dari navbar (?search=...) saat sudah berada di halaman ini
  const urlSearch = searchParams.get('search') || '';
  useEffect(() => {
    if (!compact) {
      setSearch(urlSearch);
      setPage(1);
    }
  }, [urlSearch, compact]);

  const pageSize = compact ? 5 : 10;
  const { results, count, loading, error } = useList('/pre-orders/', {
    pre_order: true,
    warehouse: warehouseId,
    search,
    status: tab === 'overdue' ? 'overdue' : status,
    due_today: tab === 'due_today' ? true : '',
    active: compact && !status && tab === 'all' ? true : '',
    priority,
    ordering,
    page,
    page_size: pageSize,
  });

  const canCreate = can(user, 'preOrderCreate');
  const canManage = can(user, 'preOrderUpdate');
  const statusLabels = {
    open: t('statusOpen', 'Open'),
    pending_approval: t('statusPendingApproval', 'Pending approval'),
    approved: t('statusApproved', 'Approved'),
    scheduled: t('statusScheduled', 'Scheduled'),
    in_progress: t('statusInProgress', 'In progress'),
    completed: t('statusCompleted', 'Completed'),
    overdue: t('statusOverdue', 'Overdue'),
    cancelled: t('statusCancelled', 'Cancelled'),
  };
  const priorityLabels = {
    high: t('priorityHigh', 'High'),
    medium: t('priorityMedium', 'Medium'),
    low: t('priorityLow', 'Low'),
  };

  const reset = (fn) => (v) => {
    fn(v);
    setPage(1);
  };

  const onSearch = (v) => {
    setSearch(v);
    setPage(1);
    if (!compact) setSearchParams(v ? { search: v } : {});
  };

  const confirmDelete = async () => {
    setBusy(true);
    try {
      await api.delete(`/pre-orders/${deleting.id}/`);
      toast.success(t('requestPoDeleted', 'Request PO {number} deleted.').replace('{number}', deleting.po_number));
      setDeleting(null);
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusy(false);
    }
  };

  const dateHeader = (
    <button className="inline-flex items-center gap-1 uppercase" onClick={() => setOrdering((o) => (o === 'due_date' ? '-due_date' : 'due_date'))}>
      {t('dueDate', 'Due date')} {ordering === 'due_date' ? <ArrowUp size={12} /> : <ArrowDown size={12} />}
    </button>
  );

  const columns = [
    { key: 'po_number', header: compact ? t('requestPoAsset', 'Request PO / Asset') : t('poId', 'PO ID'), render: (r) => (
      compact ? (
        <div className="flex items-center gap-3">
          <span className="w-14 shrink-0 text-xs text-ink-muted">{r.po_number}</span>
          <div>
            <p className="font-medium">{r.title}</p>
            <p className="text-xs text-ink-muted">{r.product_sku ? `${r.product_sku} - ${r.product_name}` : r.asset_name || `${t('quantityPrefix', 'Quantity:')} ${r.quantity}`}</p>
          </div>
        </div>
      ) : <span className="text-xs font-medium">{r.po_number}</span>
    ) },
    ...(compact ? [] : [{ key: 'title', header: t('requestPoAsset', 'Request PO / Asset'), render: (r) => (
      <div>
        <p className="font-medium">{r.title}</p>
        <p className="text-xs text-ink-muted">{r.product_sku ? `${r.product_sku} - ${r.product_name}` : r.asset_name || `${t('quantityPrefix', 'Quantity:')} ${r.quantity}`}</p>
      </div>
    ) }]),
    { key: 'plant_name', header: t('plant', 'Plant') },
    { key: 'priority', header: t('priority', 'Priority'), render: (r) => <PriorityBadge priority={r.priority} label={priorityLabels[r.priority]} /> },
    { key: 'status', header: t('status', 'Status'), render: (r) => <StatusBadge status={r.status} label={statusLabels[r.status]} /> },
    { key: 'due_date', header: dateHeader, render: (r) => <span className={r.status === 'overdue' ? 'font-medium text-brand-600' : ''}>{formatDueDate(r.due_date, lang)}</span> },
    { key: 'assigned_to_name', header: t('assignedTo', 'Assigned to') },
    { key: 'action', header: t('action', 'Action'), className: 'text-right', render: (r) => (
      <div className="flex items-center justify-end gap-1">
        {compact ? (
          <button className="rounded p-1.5 text-ink-muted hover:bg-page" onClick={() => setDetailId(r.id)} aria-label={t('viewDetail', 'View detail')}>
            <MoreHorizontal size={18} />
          </button>
        ) : (
          <>
            <button className="rounded p-1.5 text-ink-muted hover:bg-page" onClick={() => setDetailId(r.id)} aria-label={t('viewDetail', 'View detail')}><Eye size={16} /></button>
            {canManage && (
              <>
                <button className="rounded p-1.5 text-ink-muted hover:bg-page" onClick={() => setEditing(r)} aria-label={t('editRequestPo', 'Edit Request PO')}><Pencil size={16} /></button>
                <button className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600" onClick={() => setDeleting(r)} aria-label={t('deleteRequestPo', 'Delete Request PO')}><Trash2 size={16} /></button>
              </>
            )}
          </>
        )}
      </div>
    ) },
  ];

  const tabs = [
    { id: 'all', label: t('allRequestPoTab', 'All Request PO') },
    { id: 'overdue', label: t('overdueTab', 'Overdue'), n: counts?.overdue },
    { id: 'due_today', label: t('dueTodayTab', 'Due today'), n: counts?.due_today },
  ];
  const statusOptions = STATUS_OPTIONS.map((option) => ({ ...option, label: statusLabels[option.value] || option.label }));
  const priorityOptions = PRIORITY_OPTIONS.map((option) => ({ ...option, label: priorityLabels[option.value] || option.label }));
  const confirmDeleteMessage = t('confirmDeleteRequestPo', 'Delete Request PO {number} - {title}? This action cannot be undone.')
    .replace('{number}', deleting?.po_number || '')
    .replace('{title}', deleting?.title || '');

  return (
    <section className="card">
      <div className="flex flex-wrap items-start justify-between gap-3 p-5">
        <div>
          <h3 className="text-base font-semibold">{compact ? t('priorityRequestPo', 'Priority Request PO') : t('allRequestPo', 'All Request PO')}</h3>
          <p className="text-sm text-ink-soft">{compact ? t('priorityRequestPoDesc', 'Keep upcoming and urgent Request PO on track.') : t('allRequestPoDesc', 'Manage, approve, and track all Request PO.')}</p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <div className="flex rounded-lg border border-ink-line bg-page p-0.5 text-xs font-medium">
            {tabs.map((item) => (
              <button key={item.id} onClick={() => { setTab(item.id); setPage(1); }} className={`rounded-md px-3 py-1.5 ${tab === item.id ? 'bg-card text-ink shadow-sm' : 'text-ink-soft'}`}>
                {item.label} {item.n !== undefined && <span className="ml-1 text-ink-muted">{item.n}</span>}
              </button>
            ))}
          </div>
          {compact ? (
            <Link to="/pre-orders" className="inline-flex items-center gap-1 text-sm font-medium text-brand-600 hover:underline">
              {t('viewAllRequestPo', 'View all Request PO')} <ArrowRight size={14} />
            </Link>
          ) : (
            canCreate && (
              <button className="btn-primary" onClick={() => setEditing(null)}>
                <Plus size={16} /> {t('createRequestPo', 'Create Request PO')}
              </button>
            )
          )}
        </div>
      </div>

      <div className="flex flex-wrap items-center gap-2 border-t border-ink-line px-5 py-3">
        <SearchInput value={search} onChange={onSearch} placeholder={t('searchRequestPo', 'Search Request PO...')} className="w-full sm:w-64" />
        {tab === 'all' && <FilterDropdown value={status} onChange={reset(setStatus)} options={statusOptions} placeholder={t('allStatus', 'All status')} />}
        <FilterDropdown value={priority} onChange={reset(setPriority)} options={priorityOptions} placeholder={t('allPriority', 'All priority')} />
      </div>

      <DataTable columns={columns} rows={results} loading={loading} error={error} empty={t('noRequestPoMatch', 'No matching Request PO found.')} />
      <Pagination
        page={page}
        pageSize={pageSize}
        count={count}
        onChange={setPage}
        labels={{
          of: t('of', 'of'),
          previousPage: t('previousPage', 'Previous page'),
          nextPage: t('nextPage', 'Next page'),
        }}
      />

      <PreOrderDetail preOrderId={detailId} onClose={() => setDetailId(null)} />
      <PreOrderForm open={editing !== undefined} preOrder={editing} onClose={() => setEditing(undefined)} />
      <ConfirmDialog
        open={!!deleting}
        title={t('confirm', 'Confirm')}
        message={confirmDeleteMessage}
        confirmLabel={t('delete', 'Delete')}
        cancelLabel={t('cancel', 'Cancel')}
        onClose={() => setDeleting(null)}
        onConfirm={confirmDelete}
        busy={busy}
      />
    </section>
  );
}