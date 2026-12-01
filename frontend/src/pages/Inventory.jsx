import { useEffect, useMemo, useRef, useState } from 'react';
import { AlertTriangle, ArrowDownToLine, ArrowUpFromLine, Loader2, Pencil, Plus, SlidersHorizontal, Trash2 } from 'lucide-react';
import api, { errMsg, fieldErrors, notifyChange } from '../api/client';
import { ConfirmDialog, DataTable, FilterDropdown, FormInput, FormSelect, FormTextarea, Modal, Pagination, SearchInput, StockBadge } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import useList from '../hooks/useList';
import useLookups from '../hooks/useLookups';
import ExternalApiTables from '../components/ExternalApiTables';
import { fmtDateTime } from '../utils/format';
import { can } from '../utils/permissions';

const INBOUND_STORAGE_KEY = 'musashi_inbound_logs_v1';
const PAGE_SIZE_OPTIONS = [10, 20, 50, 100, 150];

function recordInboundArrival(itemId, qty, arrivedAt = new Date().toISOString()) {
  if (!itemId || Number(qty) <= 0) return;
  try {
    const raw = localStorage.getItem(INBOUND_STORAGE_KEY);
    const parsed = raw ? JSON.parse(raw) : {};
    const key = String(itemId);
    const list = Array.isArray(parsed[key]) ? parsed[key] : [];
    parsed[key] = [...list, { qty: Number(qty), arrivedAt }];
    localStorage.setItem(INBOUND_STORAGE_KEY, JSON.stringify(parsed));
  } catch {
    /* abaikan error penyimpanan lokal */
  }
}

const NUMS = ['quantity', 'min_stock', 'normal_stock', 'max_stock', 'reorder_level', 'reorder_quantity'];
const READONLY_OR_SYSTEM_KEYS = new Set([
  'id',
  'created_at',
  'updated_at',
  'createdAt',
  'updatedAt',
  'warehouse_name',
  'plant',
  'plant_name',
  'zone',
  'zone_name',
  'stock_status',
]);

function formatFieldLabel(key) {
  return String(key || '')
    .replace(/([a-z])([A-Z])/g, '$1 $2')
    .replace(/[_-]+/g, ' ')
    .replace(/\b\w/g, (c) => c.toUpperCase());
}

function collectApiKeys(rows) {
  if (!Array.isArray(rows) || rows.length === 0) return [];
  const seen = new Set();
  const keys = [];
  for (const row of rows) {
    if (!row || typeof row !== 'object' || Array.isArray(row)) continue;
    for (const k of Object.keys(row)) {
      if (!seen.has(k)) {
        seen.add(k);
        keys.push(k);
      }
    }
  }
  return keys;
}

function DragScrollTableWrapper({ children }) {
  const containerRef = useRef(null);
  const dragState = useRef({ active: false, startX: 0, scrollLeft: 0, moved: false });

  const onMouseDown = (e) => {
    if (e.button !== 0 || e.target.closest('button, a, input, select, textarea, label')) return;
    const el = containerRef.current;
    if (!el) return;
    dragState.current = {
      active: true,
      startX: e.pageX - el.offsetLeft,
      scrollLeft: el.scrollLeft,
      moved: false,
    };
  };

  const onMouseMove = (e) => {
    if (!dragState.current.active) return;
    const el = containerRef.current;
    if (!el) return;
    const x = e.pageX - el.offsetLeft;
    const walk = x - dragState.current.startX;
    if (Math.abs(walk) > 4) {
      dragState.current.moved = true;
    }
    if (dragState.current.moved) {
      e.preventDefault();
      el.scrollLeft = dragState.current.scrollLeft - walk;
    }
  };

  const stopDrag = () => {
    dragState.current.active = false;
    setTimeout(() => {
      dragState.current.moved = false;
    }, 0);
  };

  const onClickCapture = (e) => {
    if (dragState.current.moved) {
      e.preventDefault();
      e.stopPropagation();
    }
  };

  return (
    <div
      ref={containerRef}
      onMouseDown={onMouseDown}
      onMouseMove={onMouseMove}
      onMouseUp={stopDrag}
      onMouseLeave={stopDrag}
      onClickCapture={onClickCapture}
      className="w-full cursor-grab overflow-x-auto select-none active:cursor-grabbing"
    >
      {children}
    </div>
  );
}

function renderAnyCell(key, val, row) {
  if (key === 'stock_status' && typeof val === 'string') {
    return <StockBadge status={val} />;
  }
  if (key === 'change' && val !== null && val !== undefined && val !== '') {
    const ch = Number(val);
    if (!Number.isNaN(ch)) {
      return (
        <span className={`whitespace-nowrap font-semibold ${ch < 0 ? 'text-brand-600' : 'text-green-700'}`}>
          {ch > 0 ? `+${ch}` : ch}
        </span>
      );
    }
  }
  if (val === null || val === undefined || val === '') {
    return <span className="text-ink-muted dark:text-slate-500">-</span>;
  }
  if (typeof val === 'boolean') {
    return <span className="whitespace-nowrap">{val ? 'True' : 'False'}</span>;
  }
  if (typeof val === 'number') {
    return (
      <span className="whitespace-nowrap font-medium">
        {val} {key === 'quantity' && row?.unit ? <span className="font-normal text-ink-muted dark:text-slate-400">{row.unit}</span> : null}
      </span>
    );
  }
  if (typeof val === 'string') {
    if (key === 'created_at' || key === 'updated_at' || /_at$|At$/.test(key)) {
      const formatted = fmtDateTime(val);
      return <span className="whitespace-nowrap">{formatted && formatted !== 'Invalid Date' ? formatted : val}</span>;
    }
    return <span className="whitespace-nowrap">{val}</span>;
  }
  if (Array.isArray(val)) {
    return <span className="whitespace-nowrap text-xs text-ink-soft dark:text-slate-300">{val.length} item(s)</span>;
  }
  if (typeof val === 'object') {
    const summary = val.name || val.title || val.label || JSON.stringify(val);
    return <span className="max-w-[240px] truncate whitespace-nowrap text-xs">{summary}</span>;
  }
  return <span className="whitespace-nowrap">{String(val)}</span>;
}

function ItemForm({ open, item, sampleItem, apiKeys = [], onClose }) {
  const { warehouseId } = useFacility();
  const toast = useToast();
  const [form, setForm] = useState({});
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);

  // Hanya buat input dari field yang memang ada di data API
  const formFields = useMemo(() => {
    const source = item || sampleItem || {};
    return apiKeys.filter((k) => {
      if (!k || k === '__inv_action__' || READONLY_OR_SYSTEM_KEYS.has(k)) return false;
      if (item && k === 'quantity') return false;
      if (k in source && typeof source[k] === 'object' && source[k] !== null) return false;
      return true;
    });
  }, [item, sampleItem, apiKeys]);

  useEffect(() => {
    if (!open) return;
    setErrors({});

    const nextForm = {};
    for (const key of formFields) {
      if (item && key in item) {
        nextForm[key] = item[key] ?? '';
      } else {
        nextForm[key] = '';
      }
    }
    setForm(nextForm);
  }, [open, item, formFields]);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));

  const submit = async (e) => {
    e.preventDefault();
    if ('name' in form && !String(form.name || '').trim()) {
      setErrors({ name: 'Nama barang wajib diisi.' });
      return;
    }

    const payload = { ...form };
    if (!('warehouse' in payload) && warehouseId) {
      payload.warehouse = item ? item.warehouse : warehouseId;
    }

    NUMS.forEach((k) => {
      if (k in payload && payload[k] !== '') payload[k] = Number(payload[k]) || 0;
    });
    if (item) delete payload.quantity;

    setSaving(true);
    try {
      if (item?.id !== undefined) await api.patch(`/inventory/items/${item.id}/`, payload);
      else await api.post('/inventory/items/', payload);
      toast.success(item ? 'Item diperbarui.' : 'Item ditambahkan.');
      notifyChange();
      onClose();
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  const renderFieldControl = (key) => {
    const label = formatFieldLabel(key);
    const val = form[key] ?? '';
    const sampleVal = (item || sampleItem)?.[key];

    if (key === 'name') {
      return (
        <FormInput
          key={key}
          className="sm:col-span-2"
          label={label}
          required
          value={val}
          onChange={set(key)}
          error={errors[key]}
        />
      );
    }

    if (key === 'description') {
      return (
        <FormTextarea
          key={key}
          className="sm:col-span-2"
          label={label}
          value={val}
          onChange={set(key)}
          error={errors[key]}
        />
      );
    }

    if (typeof sampleVal === 'boolean') {
      return (
        <FormSelect
          key={key}
          label={label}
          value={String(val)}
          onChange={(e) => setForm((current) => ({ ...current, [key]: e.target.value === 'true' }))}
          options={[{ value: 'true', label: 'Aktif' }, { value: 'false', label: 'Nonaktif' }]}
        />
      );
    }

    const isNum = NUMS.includes(key) || typeof sampleVal === 'number';
    return (
      <FormInput
        key={key}
        label={label}
        type={isNum ? 'number' : 'text'}
        value={val}
        onChange={set(key)}
        error={errors[key]}
      />
    );
  };

  return (
    <Modal open={open} onClose={onClose} size="lg" title={item ? `Edit ${item.sku || item.name || item.id || ''}` : 'Tambah barang / spare part'}
      footer={<><button className="btn-outline" onClick={onClose}>Batal</button><button type="submit" form="item-form" className="btn-primary" disabled={saving || formFields.length === 0}>{saving && <Loader2 size={16} className="animate-spin" />} Simpan</button></>}>
      {formFields.length === 0 ? (
        <p className="text-sm text-ink-muted">Belum ada field data API yang tersedia untuk form.</p>
      ) : (
        <form id="item-form" onSubmit={submit} className="grid gap-4 sm:grid-cols-2">
          {formFields.map((key) => renderFieldControl(key))}
        </form>
      )}
    </Modal>
  );
}

const MOVE_META = {
  in: { title: 'Stock In', qtyLabel: 'Jumlah masuk' },
  out: { title: 'Stock Out', qtyLabel: 'Jumlah keluar' },
  adjustment: { title: 'Stock Adjustment', qtyLabel: 'Jumlah stok hasil hitung fisik' },
};

function MovementForm({ item, type, onClose }) {
  const toast = useToast();
  const [qty, setQty] = useState('');
  const [reference, setReference] = useState('');
  const [notes, setNotes] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    setQty(''); setReference(''); setNotes(''); setError('');
  }, [item, type]);
  if (!item || !type) return null;
  const meta = MOVE_META[type];

  const submit = async (e) => {
    e.preventDefault();
    if (qty === '' || Number(qty) < 0 || (type !== 'adjustment' && Number(qty) <= 0)) {
      setError('Masukkan jumlah yang valid.');
      return;
    }
    setSaving(true);
    try {
      await api.post('/inventory/movements/', { item: item.id, movement_type: type, quantity: Number(qty), reference, notes });
      if (type === 'in') {
        recordInboundArrival(item.id, Number(qty), new Date().toISOString());
      }
      toast.success(`${meta.title} berhasil dicatat.`);
      notifyChange();
      onClose();
    } catch (err) {
      setError(fieldErrors(err).quantity || errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal open onClose={onClose} size="sm" title={`${meta.title} - ${item.name || item.id || ''}`}
      footer={<><button className="btn-outline" onClick={onClose}>Batal</button><button type="submit" form="move-form" className="btn-primary" disabled={saving}>{saving && <Loader2 size={16} className="animate-spin" />} Simpan</button></>}>
      <form id="move-form" onSubmit={submit} className="space-y-4">
        <p className="text-sm text-ink-soft dark:text-slate-300">Stok saat ini: <b>{item.quantity ?? '-'} {item.unit || ''}</b></p>
        <FormInput label={meta.qtyLabel} type="number" min="0" autoFocus value={qty} onChange={(e) => setQty(e.target.value)} error={error} />
        <FormInput label="Referensi" value={reference} onChange={(e) => setReference(e.target.value)} placeholder="No. PO / WO / dokumen" />
        <FormTextarea label="Catatan" value={notes} onChange={(e) => setNotes(e.target.value)} />
      </form>
    </Modal>
  );
}

function Items({ pageSize, onPageSizeChange }) {
  const { user } = useAuth();
  const { warehouseId } = useFacility();
  const { t } = useLanguage();
  const toast = useToast();
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const [low, setLow] = useState(false);
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState(undefined);
  const [move, setMove] = useState({ item: null, type: null });
  const [deleting, setDeleting] = useState(null);
  const { results, count, loading, error } = useList('/inventory/items/', { warehouse: warehouseId, search, category, low_stock: low, page, page_size: pageSize });
  const cats = useList('/inventory/items/', { warehouse: warehouseId, page_size: 500 });
  const lowCount = useList('/inventory/items/', { warehouse: warehouseId, low_stock: true, page_size: 1 });
  const canEdit = can(user, 'inventory');
  const categories = [...new Set(cats.results.map((i) => i?.category).filter(Boolean))].sort();

  const remove = async () => {
    try {
      await api.delete(`/inventory/items/${deleting.id}/`);
      toast.success('Item dihapus.');
      setDeleting(null);
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
    }
  };

  const apiKeys = useMemo(() => collectApiKeys(results), [results]);

  const columns = useMemo(() => {
    const dynamicCols = apiKeys.map((key, idx) => ({
      key: `inv_col_${idx}_${key}`,
      header: formatFieldLabel(key),
      render: (r) => renderAnyCell(key, r?.[key], r),
    }));

    return [
      ...dynamicCols,
      ...(canEdit
        ? [
            {
              key: '__inv_action__',
              header: 'Action',
              className: 'text-right whitespace-nowrap',
              render: (r) => (
                <div className="flex justify-end gap-1">
                  {r?.id !== undefined && <button title="Stock In" className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-green-700 dark:hover:bg-slate-800" onClick={() => setMove({ item: r, type: 'in' })}><ArrowDownToLine size={16} /></button>}
                  {r?.id !== undefined && <button title="Stock Out" className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setMove({ item: r, type: 'out' })}><ArrowUpFromLine size={16} /></button>}
                  {r?.id !== undefined && <button title="Adjustment" className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setMove({ item: r, type: 'adjustment' })}><SlidersHorizontal size={16} /></button>}
                  {r?.id !== undefined && <button title="Edit" className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setEditing(r)}><Pencil size={16} /></button>}
                  {r?.id !== undefined && <button title="Delete" className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setDeleting(r)}><Trash2 size={16} /></button>}
                </div>
              ),
            },
          ]
        : []),
    ];
  }, [apiKeys, canEdit]);

  return (
    <>
      {lowCount.count > 0 && (
        <div className="m-4 flex items-center justify-between gap-3 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2.5 text-sm text-amber-900 dark:border-amber-800/60 dark:bg-amber-950/50 dark:text-amber-200">
          <span className="flex items-center gap-2"><AlertTriangle size={16} /> {lowCount.count} item mencapai re-order level.</span>
          <button className="font-semibold underline" onClick={() => { setLow(true); setPage(1); }}>Tampilkan</button>
        </div>
      )}
      <div className="flex flex-wrap items-center gap-2 p-4">
        <SearchInput value={search} onChange={(v) => { setSearch(v); setPage(1); }} placeholder="Cari SKU atau nama..." className="w-full sm:w-64" />
        <FilterDropdown value={category} onChange={(v) => { setCategory(v); setPage(1); }} options={categories.map((c) => ({ value: c, label: c }))} placeholder="All categories" />
        <label className="flex items-center gap-2 text-sm text-ink-soft dark:text-slate-300"><input type="checkbox" checked={low} onChange={(e) => { setLow(e.target.checked); setPage(1); }} /> Low stock only</label>
        <label className="flex items-center gap-2 text-sm text-ink-soft dark:text-slate-300">
          {t('rowsPerPage')}
          <select className="input w-auto py-1.5" value={pageSize} onChange={(e) => { setPage(1); onPageSizeChange(Number(e.target.value)); }}>
            {PAGE_SIZE_OPTIONS.map((size) => <option key={size} value={size}>{size}</option>)}
          </select>
        </label>
        {canEdit && <button className="btn-primary ml-auto" onClick={() => setEditing(null)}><Plus size={16} /> Tambah item</button>}
      </div>
      <DragScrollTableWrapper>
        <DataTable columns={columns} rows={results} loading={loading} error={error} empty="Belum ada item inventory." />
      </DragScrollTableWrapper>
      <Pagination page={page} pageSize={pageSize} count={count} onChange={setPage} />
      <ItemForm
        open={editing !== undefined}
        item={editing}
        sampleItem={results?.[0] || null}
        apiKeys={apiKeys}
        onClose={() => setEditing(undefined)}
      />
      <MovementForm item={move.item} type={move.type} onClose={() => setMove({ item: null, type: null })} />
      <ConfirmDialog open={!!deleting} message={`Hapus ${deleting?.sku || deleting?.name || deleting?.id} beserta riwayat pergerakan stoknya?`} onClose={() => setDeleting(null)} onConfirm={remove} />
    </>
  );
}

function Movements({ pageSize, onPageSizeChange }) {
  const { warehouseId } = useFacility();
  const { t } = useLanguage();
  const [search, setSearch] = useState('');
  const [type, setType] = useState('');
  const [page, setPage] = useState(1);
  const { results, count, loading, error } = useList('/inventory/movements/', { item__warehouse: warehouseId, search, movement_type: type, page, page_size: pageSize });

  const apiKeys = useMemo(() => collectApiKeys(results), [results]);

  const columns = useMemo(() => {
    return apiKeys.map((key, idx) => ({
      key: `mov_col_${idx}_${key}`,
      header: formatFieldLabel(key),
      render: (r) => renderAnyCell(key, r?.[key], r),
    }));
  }, [apiKeys]);

  return (
    <>
      <div className="flex flex-wrap items-center gap-2 p-4">
        <SearchInput value={search} onChange={(v) => { setSearch(v); setPage(1); }} placeholder="Cari item / referensi..." className="w-full sm:w-64" />
        <FilterDropdown value={type} onChange={(v) => { setType(v); setPage(1); }} options={[{ value: 'in', label: 'Stock In' }, { value: 'out', label: 'Stock Out' }, { value: 'adjustment', label: 'Adjustment' }]} placeholder="All types" />
        <label className="flex items-center gap-2 text-sm text-ink-soft dark:text-slate-300">
          {t('rowsPerPage')}
          <select className="input w-auto py-1.5" value={pageSize} onChange={(e) => { setPage(1); onPageSizeChange(Number(e.target.value)); }}>
            {PAGE_SIZE_OPTIONS.map((size) => <option key={size} value={size}>{size}</option>)}
          </select>
        </label>
      </div>
      <DragScrollTableWrapper>
        <DataTable columns={columns} rows={results} loading={loading} error={error} empty="Belum ada pergerakan stok." />
      </DragScrollTableWrapper>
      <Pagination page={page} pageSize={pageSize} count={count} onChange={setPage} />
    </>
  );
}

export default function Inventory() {
  const { t } = useLanguage();
  const [tab, setTab] = useState('items');
  const [pageSize, setPageSize] = useState(10);
  const tabs = [
    { id: 'items', label: t('itemsTab', 'Items') },
    { id: 'movements', label: t('stockMovementsTab', 'Stock movements') },
    { id: 'api', label: 'Data API' },
  ];
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink dark:text-slate-100">{t('inventoryTitle', 'Inventory')}</h1>
        <p className="mt-1 text-sm text-ink-soft dark:text-slate-400">{t('inventorySubtitle', 'Kelola spare part, stok masuk/keluar, dan level re-order.')}</p>
      </div>
      <section className="card">
        <div className="flex gap-1 border-b border-ink-line px-4 pt-3 dark:border-slate-800">
          {tabs.map((tabItem) => (
            <button key={tabItem.id} onClick={() => setTab(tabItem.id)} className={`-mb-px border-b-2 px-4 py-2 text-sm font-medium ${tab === tabItem.id ? 'border-brand-500 text-brand-600' : 'border-transparent text-ink-soft hover:text-ink dark:text-slate-400 dark:hover:text-slate-100'}`}>{tabItem.label}</button>
          ))}
        </div>
        {tab === 'items' ? <Items pageSize={pageSize} onPageSizeChange={setPageSize} /> : tab === 'movements' ? <Movements pageSize={pageSize} onPageSizeChange={setPageSize} /> : (
          <ExternalApiTables title="Data dari External API" />
        )}
      </section>
    </div>
  );
}