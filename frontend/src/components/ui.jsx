import { useEffect, useState } from 'react';
import { ChevronLeft, ChevronRight, Loader2, Search, X } from 'lucide-react';
import { STATUS_LABEL } from '../utils/format';

/* ---------- Badges ---------- */
const STATUS_STYLE = {
  overdue: 'bg-brand-50 text-brand-600 dark:bg-brand-950/60 dark:text-brand-300',
  in_progress: 'bg-blue-50 text-blue-700 dark:bg-blue-950/60 dark:text-blue-300',
  open: 'bg-gray-100 text-gray-700 dark:bg-slate-800 dark:text-slate-200',
  pending_approval: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  scheduled: 'bg-green-50 text-green-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  completed: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  approved: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  rejected: 'bg-red-50 text-red-700 dark:bg-red-950/60 dark:text-red-300',
  pending_warehouse_admin: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  checking_stock: 'bg-blue-50 text-blue-700 dark:bg-blue-950/60 dark:text-blue-300',
  ready_for_collection: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  partially_available: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  purchase_required: 'bg-orange-50 text-orange-700 dark:bg-orange-950/60 dark:text-orange-300',
  pending_super_admin_approval: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  supplier_email_failed: 'bg-red-50 text-red-700 dark:bg-red-950/60 dark:text-red-300',
  waiting_for_delivery: 'bg-blue-50 text-blue-700 dark:bg-blue-950/60 dark:text-blue-300',
  stock_received: 'bg-emerald-50 text-emerald-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  partially_handed_over: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  cancelled: 'bg-gray-100 text-gray-400 line-through dark:bg-slate-800 dark:text-slate-500',
  operational: 'bg-green-50 text-green-700 dark:bg-emerald-950/60 dark:text-emerald-300',
  maintenance: 'bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300',
  offline: 'bg-brand-50 text-brand-600 dark:bg-brand-950/60 dark:text-brand-300',
};

export function StatusBadge({ status, label }) {
  return (
    <span className={`inline-block whitespace-nowrap rounded px-2 py-0.5 text-xs font-medium ${STATUS_STYLE[status] || 'bg-gray-100 text-gray-700 dark:bg-slate-800 dark:text-slate-200'}`}>
      {label || STATUS_LABEL[status] || status}
    </span>
  );
}

const PRIORITY_DOT = { high: 'bg-brand-500', medium: 'bg-amber-400', low: 'bg-green-500' };
export function PriorityBadge({ priority, label }) {
  return (
    <span className="inline-flex items-center gap-1.5 text-sm">
      <span className={`h-1.5 w-1.5 rounded-full ${PRIORITY_DOT[priority] || 'bg-gray-400'}`} />
      <span className="capitalize">{label || priority}</span>
    </span>
  );
}

const STOCK_STYLE = {
  ok: ['bg-green-50 text-green-700 dark:bg-emerald-950/60 dark:text-emerald-300', 'OK'],
  reorder: ['bg-amber-50 text-amber-700 dark:bg-amber-950/60 dark:text-amber-300', 'Re-order'],
  critical: ['bg-brand-50 text-brand-600 dark:bg-brand-950/60 dark:text-brand-300', 'Critical'],
  out: ['bg-brand-100 text-brand-700 dark:bg-brand-950/80 dark:text-brand-200', 'Out of stock'],
  over: ['bg-blue-50 text-blue-700 dark:bg-blue-950/60 dark:text-blue-300', 'Overstock'],
};
export function StockBadge({ status }) {
  const [cls, label] = STOCK_STYLE[status] || STOCK_STYLE.ok;
  return <span className={`inline-block whitespace-nowrap rounded px-2 py-0.5 text-xs font-medium ${cls}`}>{label}</span>;
}

/* ---------- Search & filter ---------- */
export function SearchInput({ value, onChange, placeholder = 'Search...', className = '' }) {
  const [local, setLocal] = useState(value || '');
  useEffect(() => setLocal(value || ''), [value]);
  useEffect(() => {
    const t = setTimeout(() => local !== (value || '') && onChange(local), 350); // debounce
    return () => clearTimeout(t);
  }, [local]); // eslint-disable-line react-hooks/exhaustive-deps
  return (
    <div className={`relative ${className}`}>
      <Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-ink-muted" />
      <input className="input pl-9" value={local} placeholder={placeholder} onChange={(e) => setLocal(e.target.value)} />
    </div>
  );
}

export function FilterDropdown({ value, onChange, options, placeholder = 'All', className = '' }) {
  return (
    <select className={`input w-auto min-w-[8.5rem] ${className}`} value={value} onChange={(e) => onChange(e.target.value)}>
      <option value="">{placeholder}</option>
      {options.map((o) => (
        <option key={o.value} value={o.value}>
          {o.label}
        </option>
      ))}
    </select>
  );
}

/* ---------- Pagination ---------- */
export function Pagination({ page, pageSize, count, onChange, labels = {} }) {
  const pages = Math.max(1, Math.ceil(count / pageSize));
  const from = count ? (page - 1) * pageSize + 1 : 0;
  const to = Math.min(page * pageSize, count);
  return (
    <div className="flex items-center justify-between gap-3 border-t border-ink-line px-4 py-3 text-sm text-ink-soft">
      <span>
        {from}-{to} {labels.of || 'of'} {count}
      </span>
      <div className="flex items-center gap-2">
        <button className="btn-outline !px-2 !py-1.5" disabled={page <= 1} onClick={() => onChange(page - 1)} aria-label={labels.previousPage || 'Previous page'}>
          <ChevronLeft size={16} />
        </button>
        <span>
          {page} / {pages}
        </span>
        <button className="btn-outline !px-2 !py-1.5" disabled={page >= pages} onClick={() => onChange(page + 1)} aria-label={labels.nextPage || 'Next page'}>
          <ChevronRight size={16} />
        </button>
      </div>
    </div>
  );
}

/* ---------- Data table ---------- */
export function DataTable({ columns, rows, loading, error, empty = 'Tidak ada data.', rowKey = 'id', onRowClick }) {
  return (
    <div className="overflow-x-auto">
      <table className="w-full min-w-[640px]">
        <thead className="border-b border-ink-line bg-page/60">
          <tr>
            {columns.map((c) => (
              <th key={c.key} className={`th ${c.className || ''}`}>
                {c.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-ink-line">
          {loading && (
            <tr>
              <td colSpan={columns.length} className="td py-10 text-center text-ink-muted">
                <Loader2 className="mx-auto animate-spin" size={20} />
              </td>
            </tr>
          )}
          {!loading && error && (
            <tr>
              <td colSpan={columns.length} className="td py-8 text-center text-brand-600">
                {error}
              </td>
            </tr>
          )}
          {!loading && !error && rows.length === 0 && (
            <tr>
              <td colSpan={columns.length} className="td py-10 text-center text-ink-muted">
                {empty}
              </td>
            </tr>
          )}
          {!loading &&
            !error &&
            rows.map((row) => (
              <tr key={row[rowKey]} className={onRowClick ? 'cursor-pointer hover:bg-page/60' : 'hover:bg-page/40'} onClick={() => onRowClick?.(row)}>
                {columns.map((c) => (
                  <td key={c.key} className={`td ${c.className || ''}`}>
                    {c.render ? c.render(row) : row[c.key] ?? '-'}
                  </td>
                ))}
              </tr>
            ))}
        </tbody>
      </table>
    </div>
  );
}

/* ---------- Modal ---------- */
export function Modal({ open, title, onClose, children, size = 'md', footer }) {
  useEffect(() => {
    if (!open) return;
    const onKey = (e) => e.key === 'Escape' && onClose();
    document.addEventListener('keydown', onKey);
    return () => document.removeEventListener('keydown', onKey);
  }, [open, onClose]);
  if (!open) return null;
  const width = { sm: 'max-w-md', md: 'max-w-xl', lg: 'max-w-3xl' }[size];
  return (
    <div className="fixed inset-0 z-50 flex items-end justify-center bg-black/50 p-0 sm:items-center sm:p-4" onMouseDown={(e) => e.target === e.currentTarget && onClose()}>
      <div className={`flex max-h-[92vh] w-full ${width} flex-col rounded-t-xl border border-ink-line bg-card shadow-xl sm:rounded-xl text-ink`}>
        <div className="flex items-center justify-between border-b border-ink-line px-5 py-4">
          <h3 className="text-base font-semibold text-ink">{title}</h3>
          <button onClick={onClose} className="rounded p-1 text-ink-muted hover:bg-page" aria-label="Close">
            <X size={18} />
          </button>
        </div>
        <div className="overflow-y-auto px-5 py-4">{children}</div>
        {footer && <div className="flex justify-end gap-2 border-t border-ink-line px-5 py-3">{footer}</div>}
      </div>
    </div>
  );
}

export function ConfirmDialog({ open, title = 'Konfirmasi', message, confirmLabel = 'Hapus', cancelLabel = 'Batal', onConfirm, onClose, busy }) {
  return (
    <Modal
      open={open}
      title={title}
      onClose={onClose}
      size="sm"
      footer={
        <>
          <button className="btn-outline" onClick={onClose}>
            {cancelLabel}
          </button>
          <button className="btn-primary" onClick={onConfirm} disabled={busy}>
            {busy && <Loader2 size={16} className="animate-spin" />} {confirmLabel}
          </button>
        </>
      }
    >
      <p className="text-sm text-ink-soft">{message}</p>
    </Modal>
  );
}

/* ---------- Form inputs ---------- */
export function Field({ label, error, required, hint, children, className = '' }) {
  return (
    <label className={`block ${className}`}>
      <span className="mb-1 block text-xs font-medium text-ink-soft">
        {label} {required && <span className="text-brand-500">*</span>}
      </span>
      {children}
      {hint && !error && <span className="mt-1 block text-xs text-ink-muted">{hint}</span>}
      {error && <span className="mt-1 block text-xs text-brand-600">{error}</span>}
    </label>
  );
}

export function FormInput({ label, error, required, hint, className, ...props }) {
  return (
    <Field label={label} error={error} required={required} hint={hint} className={className}>
      <input className="input" {...props} />
    </Field>
  );
}

export function FormSelect({ label, error, required, options, placeholder = '- pilih -', className, ...props }) {
  return (
    <Field label={label} error={error} required={required} className={className}>
      <select className="input" {...props}>
        <option value="">{placeholder}</option>
        {options.map((o) => (
          <option key={o.value} value={o.value}>
            {o.label}
          </option>
        ))}
      </select>
    </Field>
  );
}

export function FormTextarea({ label, error, required, className, ...props }) {
  return (
    <Field label={label} error={error} required={required} className={className}>
      <textarea className="input min-h-[80px]" {...props} />
    </Field>
  );
}

export function Spinner({ className = '' }) {
  return <Loader2 className={`animate-spin text-ink-muted ${className}`} size={20} />;
}

export function EmptyState({ children }) {
  return <p className="px-4 py-8 text-center text-sm text-ink-muted">{children}</p>;
}
