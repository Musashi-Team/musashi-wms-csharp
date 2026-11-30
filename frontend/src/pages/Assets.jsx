import { useEffect, useMemo, useRef, useState } from 'react';
import { Eye, ImageIcon, Loader2, Pencil, Plus, Trash2 } from 'lucide-react';
import api, { errMsg, fieldErrors, notifyChange } from '../api/client';
import { ConfirmDialog, DataTable, FilterDropdown, FormInput, FormSelect, FormTextarea, Modal, Pagination, SearchInput, Spinner, StatusBadge, Field } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import useList from '../hooks/useList';
import useLookups from '../hooks/useLookups';
import { fmtDate, fmtDateTime } from '../utils/format';
import { can } from '../utils/permissions';

const STATUS = [
  { value: 'operational', label: 'Operational' },
  { value: 'maintenance', label: 'Maintenance' },
  { value: 'offline', label: 'Offline' },
];
const CONDITION = [
  { value: 'excellent', label: 'Excellent' },
  { value: 'good', label: 'Good' },
  { value: 'fair', label: 'Fair' },
  { value: 'poor', label: 'Poor' },
];

const READONLY_OR_SYSTEM_KEYS = new Set([
  'id',
  'created_at',
  'updated_at',
  'createdAt',
  'updatedAt',
  'category_name',
  'warehouse_name',
  'zone_name',
  'condition_display',
  'status_display',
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

function renderAnyValue(key, val, row) {
  if (key === 'status' && typeof val === 'string' && ['operational', 'maintenance', 'offline'].includes(val.toLowerCase())) {
    return <StatusBadge status={val.toLowerCase()} />;
  }
  if (val === null || val === undefined || val === '') {
    return <span className="text-ink-muted dark:text-slate-500">-</span>;
  }
  if (typeof val === 'boolean') {
    return <span className="whitespace-nowrap">{val ? 'True' : 'False'}</span>;
  }
  if (typeof val === 'number') {
    return <span className="whitespace-nowrap font-medium">{val}</span>;
  }
  if (typeof val === 'string') {
    if ((key === 'photo' || key === 'avatar' || key === 'image' || key === 'logo') && /^https?:\/\//i.test(val)) {
      return (
        <span className="inline-flex h-9 w-9 items-center justify-center overflow-hidden rounded bg-page dark:bg-slate-800">
          <img src={val} alt={row?.name || row?.title || ''} className="h-full w-full object-cover" />
        </span>
      );
    }
    if (key === 'purchase_date') {
      return <span className="whitespace-nowrap">{fmtDate(val)}</span>;
    }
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

function AssetForm({ open, asset, sampleItem, apiKeys = [], onClose }) {
  const { warehouseId } = useFacility();
  const toast = useToast();
  const { zones, categories, reloadLookups } = useLookups(warehouseId);
  const [form, setForm] = useState({});
  const [photo, setPhoto] = useState(null);
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  const [newCat, setNewCat] = useState('');

  // Hanya buat input dari field yang memang ada di data API
  const formFields = useMemo(() => {
    const source = asset || sampleItem || {};
    return apiKeys.filter((k) => {
      if (!k || k === '__action_col__' || READONLY_OR_SYSTEM_KEYS.has(k)) return false;
      if (k in source && typeof source[k] === 'object' && source[k] !== null) return false;
      return true;
    });
  }, [asset, sampleItem, apiKeys]);

  const hasPhotoField = useMemo(() => apiKeys.includes('photo'), [apiKeys]);

  useEffect(() => {
    if (!open) return;
    setErrors({});
    setPhoto(null);
    setNewCat('');

    const nextForm = {};
    for (const key of formFields) {
      if (asset && key in asset) {
        nextForm[key] = asset[key] ?? '';
      } else {
        nextForm[key] = '';
      }
    }
    setForm(nextForm);
  }, [open, asset, formFields]);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));

  const addCategory = async () => {
    if (!newCat.trim()) return;
    try {
      const { data } = await api.post('/asset-categories/', { name: newCat.trim() });
      await reloadLookups();
      setForm((f) => ({ ...f, category: data.id }));
      setNewCat('');
      toast.success('Kategori ditambahkan.');
    } catch (e) {
      toast.error(errMsg(e));
    }
  };

  const submit = async (e) => {
    e.preventDefault();
    if ('name' in form && !String(form.name || '').trim()) {
      setErrors({ name: 'Nama aset wajib diisi.' });
      return;
    }

    const fd = new FormData();
    const payloadEntries = { ...form };
    if (!('warehouse' in payloadEntries) && warehouseId) {
      payloadEntries.warehouse = asset ? asset.warehouse : warehouseId;
    }

    Object.entries(payloadEntries).forEach(([k, v]) => {
      if (v !== '' && v !== null && v !== undefined) fd.append(k, v);
    });

    if (asset) {
      ['category', 'zone', 'purchase_date'].forEach((k) => k in form && form[k] === '' && fd.append(k, ''));
    }
    if (photo && hasPhotoField) fd.append('photo', photo);

    setSaving(true);
    try {
      if (asset?.id !== undefined) await api.patch(`/assets/${asset.id}/`, fd);
      else await api.post('/assets/', fd);
      toast.success(asset ? 'Aset diperbarui.' : 'Aset ditambahkan.');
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
    const sampleVal = (asset || sampleItem)?.[key];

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

    if (key === 'category') {
      return (
        <div key={key}>
          <FormSelect
            label={label}
            value={val}
            onChange={set(key)}
            error={errors[key]}
            options={categories.map((c) => ({ value: c.id, label: c.name }))}
          />
          <div className="mt-2 flex gap-2">
            <input
              className="input py-1.5 text-xs"
              placeholder="Kategori baru..."
              value={newCat}
              onChange={(e) => setNewCat(e.target.value)}
            />
            <button type="button" className="btn-outline !py-1.5 text-xs" onClick={addCategory}>
              Tambah
            </button>
          </div>
        </div>
      );
    }

    if (key === 'zone') {
      return (
        <FormSelect
          key={key}
          label={label}
          value={val}
          onChange={set(key)}
          error={errors[key]}
          options={zones.map((z) => ({ value: z.id, label: z.name }))}
        />
      );
    }

    if (key === 'condition') {
      return (
        <FormSelect
          key={key}
          label={label}
          value={val}
          onChange={set(key)}
          options={CONDITION}
        />
      );
    }

    if (key === 'status') {
      return (
        <FormSelect
          key={key}
          label={label}
          value={val}
          onChange={set(key)}
          options={STATUS}
        />
      );
    }

    if (key === 'purchase_date') {
      return (
        <FormInput
          key={key}
          label={label}
          type="date"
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
        />
      );
    }

    const isNum = typeof sampleVal === 'number';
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
    <Modal
      open={open}
      onClose={onClose}
      size="lg"
      title={asset ? `Edit ${asset.asset_id || asset.name || asset.id || ''}` : 'Tambah aset baru'}
      footer={
        <>
          <button className="btn-outline" onClick={onClose}>Batal</button>
          <button type="submit" form="asset-form" className="btn-primary" disabled={saving || formFields.length === 0}>
            {saving && <Loader2 size={16} className="animate-spin" />} Simpan
          </button>
        </>
      }
    >
      {formFields.length === 0 ? (
        <p className="text-sm text-ink-muted">Belum ada field data API yang tersedia untuk form.</p>
      ) : (
        <form id="asset-form" onSubmit={submit} className="grid gap-4 sm:grid-cols-2">
          {formFields.map((key) => renderFieldControl(key))}
          {hasPhotoField && (
            <Field label="Foto aset" error={errors.photo} hint="JPG/PNG">
              <input type="file" accept="image/*" className="input py-1.5" onChange={(e) => setPhoto(e.target.files?.[0] || null)} />
            </Field>
          )}
        </form>
      )}
    </Modal>
  );
}

function AssetDetail({ asset, apiKeys = [], onClose }) {
  const [hist, setHist] = useState(null);
  useEffect(() => {
    setHist(null);
    if (asset?.id) api.get(`/assets/${asset.id}/history/`).then((r) => setHist(r.data)).catch(() => setHist({ maintenance: [], work_orders: [] }));
  }, [asset]);
  if (!asset) return null;

  const keysToShow = apiKeys.length > 0 ? apiKeys : Object.keys(asset);
  const entries = keysToShow
    .filter((k) => {
      const v = asset[k];
      return v !== null && v !== undefined && typeof v !== 'object';
    })
    .map((k) => [formatFieldLabel(k), /_at$|At$/.test(k) ? fmtDateTime(asset[k]) : String(asset[k])]);

  return (
    <Modal open onClose={onClose} size="lg" title={asset.name || asset.title || `Detail #${asset.id ?? ''}`}>
      <div className="space-y-6">
        <div className="flex flex-col gap-5 sm:flex-row">
          {(asset.photo || asset.logo) && (
            <div className="flex h-40 w-full shrink-0 items-center justify-center overflow-hidden rounded-lg bg-page sm:w-48 dark:bg-slate-800">
              <img src={asset.photo || asset.logo} alt={asset.name || ''} className="h-full w-full object-cover" />
            </div>
          )}
          <dl className="grid flex-1 grid-cols-2 gap-x-4 gap-y-3">
            {entries.map(([k, v]) => (
              <div key={k}>
                <dt className="text-[11px] uppercase tracking-wide text-ink-muted dark:text-slate-400">{k}</dt>
                <dd className="text-sm break-all">{v || '-'}</dd>
              </div>
            ))}
          </dl>
        </div>
        {asset.description && <p className="text-sm text-ink-soft dark:text-slate-300">{asset.description}</p>}
        {asset?.id && (
          <div>
            <p className="mb-2 text-sm font-semibold">Riwayat maintenance</p>
            {!hist ? (
              <Spinner />
            ) : !hist.maintenance?.length ? (
              <p className="text-sm text-ink-muted">Belum ada riwayat maintenance.</p>
            ) : (
              <ul className="divide-y divide-ink-line rounded-lg border border-ink-line text-sm dark:divide-slate-800 dark:border-slate-800">
                {hist.maintenance.slice(0, 15).map((h) => (
                  <li key={h.id} className="flex flex-wrap items-center gap-x-4 gap-y-1 px-3 py-2">
                    <span className="w-24 text-ink-muted">{fmtDate(h.date)}</span>
                    <span className="capitalize">{h.type}</span>
                    <span className="flex-1 truncate text-ink-soft">{h.notes}</span>
                    <span className="text-xs text-ink-muted">{h.work_order} {h.performed_by && `- ${h.performed_by}`}</span>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>
    </Modal>
  );
}

export default function Assets() {
  const { user } = useAuth();
  const { warehouseId } = useFacility();
  const { t } = useLanguage();
  const toast = useToast();
  const { categories } = useLookups(warehouseId);
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState('');
  const [category, setCategory] = useState('');
  const [condition, setCondition] = useState('');
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState(undefined);
  const [viewing, setViewing] = useState(null);
  const [deleting, setDeleting] = useState(null);
  const [busy, setBusy] = useState(false);

  const { results, count, loading, error } = useList('/assets/', { warehouse: warehouseId, search, status, category, condition, page, page_size: 10 });
  const canEdit = can(user, 'assets');
  const canDelete = can(user, 'assetDelete');
  const reset = (fn) => (v) => { fn(v); setPage(1); };

  const remove = async () => {
    setBusy(true);
    try {
      await api.delete(`/assets/${deleting.id}/`);
      toast.success('Aset dihapus.');
      setDeleting(null);
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusy(false);
    }
  };

  const apiKeys = useMemo(() => collectApiKeys(results), [results]);

  const columns = useMemo(() => {
    const dynamicCols = apiKeys.map((key, idx) => ({
      key: `col_${idx}_${key}`,
      header: formatFieldLabel(key),
      render: (r) => renderAnyValue(key, r?.[key], r),
    }));

    return [
      ...dynamicCols,
      {
        key: '__action_col__',
        header: 'Action',
        className: 'text-right whitespace-nowrap',
        render: (r) => (
          <div className="flex justify-end gap-1">
            <button className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setViewing(r)} aria-label="Detail"><Eye size={16} /></button>
            {canEdit && r?.id !== undefined && <button className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setEditing(r)} aria-label="Edit"><Pencil size={16} /></button>}
            {canDelete && r?.id !== undefined && <button className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setDeleting(r)} aria-label="Delete"><Trash2 size={16} /></button>}
          </div>
        ),
      },
    ];
  }, [apiKeys, canEdit, canDelete]);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-ink dark:text-slate-100">{t('assetsTitle', 'Assets')}</h1>
          <p className="mt-1 text-sm text-ink-soft dark:text-slate-400">{t('assetsSubtitle', 'Daftar seluruh aset warehouse, kondisi, dan riwayat maintenance.')}</p>
        </div>
        {canEdit && <button className="btn-primary" onClick={() => setEditing(null)}><Plus size={16} /> {t('addAsset', 'Tambah aset')}</button>}
      </div>

      <section className="card">
        <div className="flex flex-wrap items-center gap-2 p-4">
          <SearchInput value={search} onChange={reset(setSearch)} placeholder={t('searchAssets', 'Cari nama, ID, serial number...')} className="w-full sm:w-72" />
          <FilterDropdown value={status} onChange={reset(setStatus)} options={STATUS} placeholder={t('allStatus', 'All status')} />
          <FilterDropdown value={category} onChange={reset(setCategory)} options={categories.map((c) => ({ value: c.id, label: c.name }))} placeholder={t('allCategories', 'All categories')} />
          <FilterDropdown value={condition} onChange={reset(setCondition)} options={CONDITION} placeholder={t('allConditions', 'All conditions')} />
        </div>
        <DragScrollTableWrapper>
          <DataTable columns={columns} rows={results} loading={loading} error={error} empty="Belum ada aset." />
        </DragScrollTableWrapper>
        <Pagination page={page} pageSize={10} count={count} onChange={setPage} />
      </section>

      <AssetForm
        open={editing !== undefined}
        asset={editing}
        sampleItem={results?.[0] || null}
        apiKeys={apiKeys}
        onClose={() => setEditing(undefined)}
      />
      <AssetDetail asset={viewing} apiKeys={apiKeys} onClose={() => setViewing(null)} />
      <ConfirmDialog open={!!deleting} message={`Hapus aset ${deleting?.asset_id || deleting?.name || deleting?.id}? Riwayat maintenance aset ini juga akan terhapus.`} onClose={() => setDeleting(null)} onConfirm={remove} busy={busy} />
    </div>
  );
}