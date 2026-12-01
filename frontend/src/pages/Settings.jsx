import { useEffect, useMemo, useState } from 'react';
import { Loader2, Pencil, Plus, Save, Trash2 } from 'lucide-react';
import api, { errMsg, fieldErrors, notifyChange } from '../api/client';
//import ApiConfigPanel from '../components/ApiConfigPanel';
import { ConfirmDialog, DataTable, FormInput, FormSelect, Modal, Pagination, SearchInput } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useToast } from '../context/ToastContext';
import useList from '../hooks/useList';
import { can, ROLE_LABELS } from '../utils/permissions';
import { fmtDateTime } from '../utils/format';
import CategoryStockRules from '../components/CategoryStockRules';

/* ---------------- Profil ---------------- */
function Profile() {
  const { user, refreshUser } = useAuth();
  const toast = useToast();
  const [form, setForm] = useState({ first_name: user.first_name, last_name: user.last_name, email: user.email, phone: user.phone || '' });
  const [pw, setPw] = useState({ old_password: '', new_password: '' });
  const [errors, setErrors] = useState({});
  const [pwErrors, setPwErrors] = useState({});
  const [busy, setBusy] = useState('');

  const saveProfile = async (e) => {
    e.preventDefault();
    setBusy('profile');
    try {
      await api.patch('/auth/me/', form);
      await refreshUser();
      setErrors({});
      toast.success('Profil diperbarui.');
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setBusy('');
    }
  };

  const changePw = async (e) => {
    e.preventDefault();
    setBusy('pw');
    try {
      await api.post('/auth/change-password/', pw);
      setPw({ old_password: '', new_password: '' });
      setPwErrors({});
      toast.success('Password berhasil diubah.');
    } catch (err) {
      setPwErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setBusy('');
    }
  };

  return (
    <div className="grid gap-6 p-5 lg:grid-cols-2">
      <form onSubmit={saveProfile} className="space-y-4">
        <h3 className="font-semibold">Profil saya</h3>
        <p className="text-sm text-ink-soft dark:text-slate-400">{user.username} - {ROLE_LABELS[user.role]}</p>
        <div className="grid gap-4 sm:grid-cols-2">
          <FormInput label="Nama depan" value={form.first_name} onChange={(e) => setForm({ ...form, first_name: e.target.value })} error={errors.first_name} />
          <FormInput label="Nama belakang" value={form.last_name} onChange={(e) => setForm({ ...form, last_name: e.target.value })} error={errors.last_name} />
          <FormInput label="Email" type="email" value={form.email} onChange={(e) => setForm({ ...form, email: e.target.value })} error={errors.email} />
          <FormInput label="Telepon" value={form.phone} onChange={(e) => setForm({ ...form, phone: e.target.value })} error={errors.phone} />
        </div>
        <button className="btn-primary" disabled={busy === 'profile'}>{busy === 'profile' && <Loader2 size={16} className="animate-spin" />} Simpan profil</button>
      </form>
      <form onSubmit={changePw} className="space-y-4">
        <h3 className="font-semibold">Ubah password</h3>
        <FormInput label="Password lama" type="password" autoComplete="current-password" value={pw.old_password} onChange={(e) => setPw({ ...pw, old_password: e.target.value })} error={pwErrors.old_password} />
        <FormInput label="Password baru" type="password" autoComplete="new-password" value={pw.new_password} onChange={(e) => setPw({ ...pw, new_password: e.target.value })} error={pwErrors.new_password} hint="Minimal 8 karakter, tidak terlalu umum." />
        <button className="btn-primary" disabled={busy === 'pw' || !pw.old_password || !pw.new_password}>{busy === 'pw' && <Loader2 size={16} className="animate-spin" />} Ubah password</button>
      </form>
    </div>
  );
}

/* ---------------- Users ---------------- */
const ROLE_OPTIONS = Object.entries(ROLE_LABELS).map(([value, label]) => ({ value, label }));
const EMPTY_USER = { username: '', first_name: '', last_name: '', email: '', phone: '', role: 'warehouse_staff', warehouse: '', plant: '', password: '', is_active: true };

function UserForm({ open, user, onClose }) {
  const { plants, warehouses } = useFacility();
  const toast = useToast();
  const [form, setForm] = useState(EMPTY_USER);
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setErrors({});
    setForm(user ? { username: user.username, first_name: user.first_name, last_name: user.last_name, email: user.email, phone: user.phone, role: user.role, warehouse: user.warehouse || '', plant: user.plant || '', password: '', is_active: user.is_active } : EMPTY_USER);
  }, [open, user]);

  const set = (k) => (e) => setForm((f) => ({ ...f, [k]: e.target.value }));
  const warehousesForPlant = form.plant
    ? warehouses.filter((w) => String(w.plant) === String(form.plant))
    : warehouses;

  const submit = async (e) => {
    e.preventDefault();
    const errs = {};
    if (!form.username.trim()) errs.username = 'Username wajib diisi.';
    if (!user && !form.password) errs.password = 'Password wajib diisi.';
    setErrors(errs);
    if (Object.keys(errs).length) return;
    const payload = { ...form, warehouse: form.warehouse || null, plant: form.plant || null };
    if (!payload.password) delete payload.password;
    setSaving(true);
    try {
      if (user) await api.patch(`/users/${user.id}/`, payload);
      else await api.post('/users/', payload);
      toast.success(user ? 'User diperbarui.' : 'User ditambahkan.');
      notifyChange();
      onClose();
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal open={open} onClose={onClose} size="lg" title={user ? `Edit ${user.username}` : 'Tambah user'}
      footer={<><button className="btn-outline" onClick={onClose}>Batal</button><button type="submit" form="user-form" className="btn-primary" disabled={saving}>{saving && <Loader2 size={16} className="animate-spin" />} Simpan</button></>}>
      <form id="user-form" onSubmit={submit} className="grid gap-4 sm:grid-cols-2">
        <FormInput label="Username" required value={form.username} onChange={set('username')} error={errors.username} />
        <FormInput label={user ? 'Password baru (opsional)' : 'Password'} required={!user} type="password" autoComplete="new-password" value={form.password} onChange={set('password')} error={errors.password} />
        <FormInput label="Nama depan" value={form.first_name} onChange={set('first_name')} error={errors.first_name} />
        <FormInput label="Nama belakang" value={form.last_name} onChange={set('last_name')} error={errors.last_name} />
        <FormInput label="Email" type="email" value={form.email} onChange={set('email')} error={errors.email} />
        <FormInput label="Telepon" value={form.phone} onChange={set('phone')} />
        <FormSelect label="Role" required value={form.role} onChange={set('role')} placeholder="" options={ROLE_OPTIONS} error={errors.role} />
        <FormSelect label="Plant" value={form.plant} onChange={(e) => setForm({ ...form, plant: e.target.value, warehouse: '' })} options={plants.map((p) => ({ value: p.id, label: `${p.name} (${p.code})` }))} error={errors.plant} />
        <FormSelect label="Warehouse default" value={form.warehouse} onChange={set('warehouse')} options={warehousesForPlant.map((w) => ({ value: w.id, label: w.name }))} error={errors.warehouse} />
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={form.is_active} onChange={(e) => setForm({ ...form, is_active: e.target.checked })} /> Akun aktif</label>
      </form>
    </Modal>
  );
}

function Users() {
  const { user: me } = useAuth();
  const toast = useToast();
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [editing, setEditing] = useState(undefined);
  const [deleting, setDeleting] = useState(null);
  const { results, count, loading, error } = useList('/users/', { search, page, page_size: 10 });

  const remove = async () => {
    try {
      await api.delete(`/users/${deleting.id}/`);
      toast.success('User dihapus.');
      setDeleting(null);
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
      setDeleting(null);
    }
  };

  const columns = [
    { key: 'full_name', header: 'Name', render: (r) => <div><p className="font-medium">{r.full_name}</p><p className="text-xs text-ink-muted">{r.username}</p></div> },
    { key: 'email', header: 'Email' },
    { key: 'role_display', header: 'Role' },
    { key: 'warehouse_name', header: 'Warehouse' },
    { key: 'plant_name', header: 'Plant' },
    { key: 'is_active', header: 'State', render: (r) => <span className={`text-xs font-medium ${r.is_active ? 'text-green-700' : 'text-ink-muted'}`}>{r.is_active ? 'Active' : 'Disabled'}</span> },
    { key: 'action', header: 'Action', className: 'text-right', render: (r) => (
      <div className="flex justify-end gap-1">
        <button className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setEditing(r)} aria-label="Edit"><Pencil size={16} /></button>
        {r.id !== me.id && <button className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setDeleting(r)} aria-label="Delete"><Trash2 size={16} /></button>}
      </div>
    ) },
  ];

  return (
    <>
      <div className="flex flex-wrap items-center gap-2 p-4">
        <SearchInput value={search} onChange={(v) => { setSearch(v); setPage(1); }} placeholder="Cari user..." className="w-full sm:w-64" />
        <button className="btn-primary ml-auto" onClick={() => setEditing(null)}><Plus size={16} /> Tambah user</button>
      </div>
      <DataTable columns={columns} rows={results} loading={loading} error={error} />
      <Pagination page={page} pageSize={10} count={count} onChange={setPage} />
      <UserForm open={editing !== undefined} user={editing} onClose={() => setEditing(undefined)} />
      <ConfirmDialog open={!!deleting} message={`Hapus user ${deleting?.username}?`} onClose={() => setDeleting(null)} onConfirm={remove} />
    </>
  );
}

/* ---------------- Warehouses & plants ---------------- */
function WarehouseForm({ open, warehouse, onClose }) {
  const { plants, reload } = useFacility();
  const toast = useToast();
  const [form, setForm] = useState({ name: '', code: '', plant: '' });
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);
  useEffect(() => {
    if (open) {
      setErrors({});
      setForm(warehouse
        ? { name: warehouse.name, code: warehouse.code, plant: warehouse.plant || '' }
        : { name: '', code: '', plant: plants[0]?.id || '' });
    }
  }, [open, warehouse, plants]);

  const submit = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      if (warehouse) await api.patch(`/warehouses/${warehouse.id}/`, form);
      else await api.post('/warehouses/', form);
      await reload();
      toast.success('Warehouse disimpan.');
      notifyChange();
      onClose();
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal open={open} onClose={onClose} size="sm" title={warehouse ? 'Edit warehouse' : 'Tambah warehouse'}
      footer={<><button className="btn-outline" onClick={onClose}>Batal</button><button type="submit" form="wh-form" className="btn-primary" disabled={saving}>{saving && <Loader2 size={16} className="animate-spin" />} Simpan</button></>}>
      <form id="wh-form" onSubmit={submit} className="space-y-4">
        <FormInput label="Nama" required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} error={errors.name} />
        <FormInput label="Kode" required value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} error={errors.code} />
        <FormSelect label="Plant" required value={form.plant} onChange={(e) => setForm({ ...form, plant: e.target.value })} options={plants.map((p) => ({ value: p.id, label: `${p.name} (${p.code})` }))} error={errors.plant} />
      </form>
    </Modal>
  );
}

function PlantForm({ open, plant, onClose }) {
  const { reload } = useFacility();
  const toast = useToast();
  const [form, setForm] = useState({ name: '', code: '', address: '' });
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);

  useEffect(() => {
    if (!open) return;
    setErrors({});
    setForm(plant
      ? { name: plant.name, code: plant.code, address: plant.address || '' }
      : { name: '', code: '', address: '' });
  }, [open, plant]);

  const submit = async (e) => {
    e.preventDefault();
    setSaving(true);
    try {
      if (plant) await api.patch(`/plants/${plant.id}/`, form);
      else await api.post('/plants/', form);
      await reload();
      notifyChange();
      toast.success('Plant disimpan.');
      onClose();
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal open={open} onClose={onClose} size="sm" title={plant ? 'Edit plant' : 'Tambah plant'}
      footer={<><button className="btn-outline" onClick={onClose}>Batal</button><button type="submit" form="plant-form" className="btn-primary" disabled={saving}>{saving && <Loader2 size={16} className="animate-spin" />} Simpan</button></>}>
      <form id="plant-form" onSubmit={submit} className="space-y-4">
        <FormInput label="Nama plant" required value={form.name} onChange={(e) => setForm({ ...form, name: e.target.value })} error={errors.name} placeholder="Cikarang" />
        <FormInput label="Kode" required value={form.code} onChange={(e) => setForm({ ...form, code: e.target.value })} error={errors.code} placeholder="6410" />
        <FormInput label="Alamat plant" value={form.address} onChange={(e) => setForm({ ...form, address: e.target.value })} error={errors.address} />
      </form>
    </Modal>
  );
}

function Warehouses() {
  const { reload } = useFacility();
  const toast = useToast();
  const { results: warehouses, loading: warehousesLoading, error: warehousesError } = useList('/warehouses/', { page_size: 200 });
  const { results: plants, loading: plantsLoading, error: plantsError } = useList('/plants/', { page_size: 200 });
  const [editing, setEditing] = useState(undefined);
  const [editingPlant, setEditingPlant] = useState(undefined);
  const [deleting, setDeleting] = useState(null);
  const [deletingPlant, setDeletingPlant] = useState(null);
  const remove = async () => {
    try {
      await api.delete(`/warehouses/${deleting.id}/`);
      toast.success('Warehouse dihapus.');
      setDeleting(null);
      await reload();
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
      setDeleting(null);
    }
  };

  const removePlant = async () => {
    try {
      await api.delete(`/plants/${deletingPlant.id}/`);
      toast.success('Plant dihapus.');
      setDeletingPlant(null);
      await reload();
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
      setDeletingPlant(null);
    }
  };

  const plantColumns = [
    { key: 'name', header: 'Nama plant' },
    { key: 'code', header: 'Kode' },
    { key: 'address', header: 'Alamat', render: (p) => p.address || '-' },
    { key: 'action', header: 'Action', className: 'text-right', render: (p) => (
      <div className="flex justify-end gap-1">
        <button className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setEditingPlant(p)} aria-label={`Edit ${p.name}`}><Pencil size={16} /></button>
        <button className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setDeletingPlant(p)} aria-label={`Delete ${p.name}`}><Trash2 size={16} /></button>
      </div>
    ) },
  ];

  const warehouseColumns = [
    { key: 'name', header: 'Nama warehouse' },
    { key: 'code', header: 'Kode' },
    { key: 'plant_name', header: 'Plant' },
    { key: 'action', header: 'Action', className: 'text-right', render: (w) => (
      <div className="flex justify-end gap-1">
        <button className="rounded p-1.5 text-ink-muted hover:bg-page dark:hover:bg-slate-800" onClick={() => setEditing(w)} aria-label={`Edit ${w.name}`}><Pencil size={16} /></button>
        <button className="rounded p-1.5 text-ink-muted hover:bg-page hover:text-brand-600 dark:hover:bg-slate-800" onClick={() => setDeleting(w)} aria-label={`Delete ${w.name}`}><Trash2 size={16} /></button>
      </div>
    ) },
  ];

  return (
    <div className="space-y-8 p-5">
      <section>
        <div className="mb-4 flex items-center justify-between">
          <div><h3 className="font-semibold">Plant</h3><p className="text-sm text-ink-soft">Kelola pabrik, alamat, dan kode plant.</p></div>
          <button className="btn-primary" onClick={() => setEditingPlant(null)}><Plus size={16} /> Tambah plant</button>
        </div>
        <DataTable columns={plantColumns} rows={plants} loading={plantsLoading} error={plantsError} empty="Belum ada plant." />
      </section>
      <section>
        <div className="mb-4 flex items-center justify-between">
          <div><h3 className="font-semibold">Warehouse</h3><p className="text-sm text-ink-soft">Setiap warehouse terhubung ke satu plant.</p></div>
          <button className="btn-primary" onClick={() => setEditing(null)}><Plus size={16} /> Tambah warehouse</button>
        </div>
        <DataTable columns={warehouseColumns} rows={warehouses} loading={warehousesLoading} error={warehousesError} empty="Belum ada warehouse." />
      </section>
      <WarehouseForm open={editing !== undefined} warehouse={editing} onClose={() => setEditing(undefined)} />
      <PlantForm open={editingPlant !== undefined} plant={editingPlant} onClose={() => setEditingPlant(undefined)} />
      <ConfirmDialog open={!!deleting} message={`Hapus warehouse ${deleting?.name}? Semua aset, work order, dan stok di dalamnya ikut terhapus.`} onClose={() => setDeleting(null)} onConfirm={remove} />
      <ConfirmDialog open={!!deletingPlant} message={`Hapus plant ${deletingPlant?.name}? Plant yang masih memiliki warehouse tidak dapat dihapus.`} onClose={() => setDeletingPlant(null)} onConfirm={removePlant} />
    </div>
  );
}

/* ---------------- Stock Rules ---------------- */
const STOCK_RULES_STORAGE_KEY = 'musashi_stock_rules_v1';

function getCategoryLabel(item) {
  const raw = item?.category_name ?? item?.category ?? item?.item_type ?? item?.type ?? '';
  if (typeof raw === 'object' && raw !== null) {
    return raw.name || raw.title || raw.code || 'Uncategorized';
  }
  const str = String(raw || '').trim();
  return str || 'Uncategorized';
}

function getItemName(item) {
  return item?.name || item?.item_name || item?.title || item?.sku || `Item #${item?.id ?? ''}`;
}

function StockRules() {
  const { warehouseId } = useFacility();
  const toast = useToast();
  const [search, setSearch] = useState('');
  const [categoryFilter, setCategoryFilter] = useState('ALL');
  const [rulesById, setRulesById] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(STOCK_RULES_STORAGE_KEY) || '{}');
    } catch {
      return {};
    }
  });
  const [saving, setSaving] = useState(false);
  const [selectedIds, setSelectedIds] = useState([]);
  const [applyScope, setApplyScope] = useState('selected');
  const [previewRules, setPreviewRules] = useState([]);
  const [previewOpen, setPreviewOpen] = useState(false);
  const [audits, setAudits] = useState([]);

  const { results: items, loading, error } = useList('/inventory/items/', {
    page_size: 500,
    ...(warehouseId ? { warehouse: warehouseId } : {}),
  });

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const { data } = await api.get('/stock-rules/', {
          params: { page_size: 500, ...(warehouseId ? { warehouse: warehouseId } : {}) },
        });
        const list = Array.isArray(data) ? data : data?.results;
        if (!active || !Array.isArray(list) || list.length === 0) return;
        const mapped = {};
        for (const row of list) {
          const id = row.id;
          if (id === undefined || id === null) continue;
          mapped[String(id)] = {
            enabled: row.stock_rule_enabled ?? true,
            min: row.min_stock ?? 0,
            normal: row.normal_stock ?? 0,
            max: row.max_stock ?? 0,
            reorderLevel: row.reorder_level ?? 0,
            reorderQuantity: row.reorder_quantity ?? 0,
          };
        }
        setRulesById((prev) => {
          const next = { ...prev, ...mapped };
          localStorage.setItem(STOCK_RULES_STORAGE_KEY, JSON.stringify(next));
          return next;
        });
      } catch {
        toast.error('Aturan stok gagal dimuat dari server.');
      }
    })();
    return () => {
      active = false;
    };
  }, [warehouseId]);

  useEffect(() => {
    api.get('/stock-rules/audits/', { params: { warehouse: warehouseId || undefined, page_size: 20 } })
      .then(({ data }) => setAudits(data.results || []))
      .catch((err) => toast.error(errMsg(err)));
  }, [warehouseId, toast]);

  const categories = useMemo(() => {
    const set = new Set();
    for (const item of items) {
      set.add(getCategoryLabel(item));
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  }, [items]);

  const getRule = (item) => {
    const key = String(item.id);
    const saved = rulesById[key];
    return {
      enabled: saved?.enabled ?? true,
      min: saved?.min ?? item.min_stock ?? 0,
      normal: saved?.normal ?? item.normal_stock ?? 0,
      max: saved?.max ?? item.max_stock ?? 0,
      reorderLevel: saved?.reorderLevel ?? item.reorder_level ?? 0,
      reorderQuantity: saved?.reorderQuantity ?? item.reorder_quantity ?? 0,
    };
  };

  const setItemRule = (item, patch) => {
    const key = String(item.id);
    const current = getRule(item);
    setRulesById((prev) => ({
      ...prev,
      [key]: { ...current, ...patch },
    }));
  };

  const toggleCategory = (cat, checked) => {
    setRulesById((prev) => {
      const next = { ...prev };
      for (const item of items) {
        if (getCategoryLabel(item) === cat) {
          const key = String(item.id);
          const current = next[key] || {
            enabled: true,
            min: item.min_stock ?? 0,
            normal: item.normal_stock ?? 0,
            max: item.max_stock ?? 0,
            reorderLevel: item.reorder_level ?? 0,
            reorderQuantity: item.reorder_quantity ?? 0,
          };
          next[key] = { ...current, enabled: checked };
        }
      }
      return next;
    });
  };

  const filteredItems = useMemo(() => {
    const q = search.trim().toLowerCase();
    return items.filter((item) => {
      const cat = getCategoryLabel(item);
      if (categoryFilter !== 'ALL' && cat !== categoryFilter) return false;
      if (!q) return true;
      const name = getItemName(item).toLowerCase();
      const sku = String(item.sku || item.code || '').toLowerCase();
      return name.includes(q) || sku.includes(q) || cat.toLowerCase().includes(q);
    });
  }, [items, search, categoryFilter]);

  const saveRules = (e) => {
    e.preventDefault();
    const targets = applyScope === 'all'
      ? items
      : applyScope === 'category'
        ? categoryFilter === 'ALL' ? [] : items.filter((item) => getCategoryLabel(item) === categoryFilter)
        : items.filter((item) => selectedIds.includes(item.id));
    if (targets.length === 0) {
      toast.error(applyScope === 'category' && categoryFilter === 'ALL'
        ? 'Pilih kategori terlebih dahulu.'
        : 'Pilih setidaknya satu barang.');
      return;
    }

    const payload = targets.map((item) => {
      const rule = getRule(item);
      return {
        item: item.id,
        enabled: Boolean(rule.enabled),
        min_stock: Number(rule.min) || 0,
        normal_stock: Number(rule.normal) || 0,
        max_stock: Number(rule.max) || 0,
        reorder_level: Number(rule.reorderLevel) || 0,
        reorder_quantity: Number(rule.reorderQuantity) || 0,
      };
    });
    const invalid = payload.some((rule) =>
      rule.min_stock < 0 || rule.normal_stock < 0 || rule.max_stock < 0
      || rule.reorder_level < 0 || rule.reorder_quantity < 0
      || rule.min_stock > rule.normal_stock || rule.normal_stock > rule.max_stock
    );
    if (invalid) {
      toast.error('Aturan harus memenuhi 0 <= Min Stock <= Normal Stock <= Max Stock.');
      return;
    }
    setPreviewRules(payload.map((rule) => ({
      ...rule,
      item_name: getItemName(items.find((item) => item.id === rule.item)),
    })));
    setPreviewOpen(true);
  };

  const applyRules = async () => {
    setSaving(true);
    try {
      const payload = previewRules.map(({ item_name, ...rule }) => rule);
      const { data } = await api.put('/stock-rules/bulk/', {
        rules: payload,
        warehouse: warehouseId || null,
      });
      localStorage.setItem(STOCK_RULES_STORAGE_KEY, JSON.stringify(rulesById));
      const { data: auditData } = await api.get('/stock-rules/audits/', {
        params: { warehouse: warehouseId || undefined, page_size: 20 },
      });
      setAudits(auditData.results || []);
      setPreviewOpen(false);
      notifyChange();
      toast.success(`${data.updated_count} aturan stok berhasil diperbarui.`);
    } catch (err) {
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <form onSubmit={saveRules} className="space-y-5 p-5">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <div>
          <h3 className="font-semibold">Stock rules</h3>
          <p className="text-xs text-ink-soft dark:text-slate-400">
            Pilih kategori atau jenis barang yang aktif, lalu atur batas minimal, normal, dan maksimal stok.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <select className="input" value={applyScope} onChange={(e) => setApplyScope(e.target.value)}>
            <option value="selected">Barang dipilih ({selectedIds.length})</option>
            <option value="category">Kategori terpilih</option>
            <option value="all">Semua barang</option>
          </select>
          <button type="submit" className="btn-primary" disabled={saving || loading}>
          {saving ? <Loader2 size={16} className="animate-spin" /> : <Save size={16} />}
            Preview perubahan
          </button>
        </div>
      </div>

      {loading && <p className="text-sm text-ink-muted">Memuat data barang...</p>}
      {error && <p className="text-sm text-brand-600">{error}</p>}

      {!loading && categories.length > 0 && (
        <div className="rounded-lg border border-ink-line p-3.5 dark:border-slate-800">
          <p className="mb-2.5 text-xs font-semibold uppercase tracking-wide text-ink-muted dark:text-slate-400">
            Ceklis per kategori barang
          </p>
          <div className="flex flex-wrap gap-2">
            {categories.map((cat) => {
              const catItems = items.filter((it) => getCategoryLabel(it) === cat);
              const checkedCount = catItems.filter((it) => getRule(it).enabled).length;
              const allChecked = catItems.length > 0 && checkedCount === catItems.length;
              return (
                <label
                  key={cat}
                  className="inline-flex cursor-pointer items-center gap-2 rounded-lg border border-ink-line bg-page px-3 py-1.5 text-xs font-medium dark:border-slate-700 dark:bg-slate-800"
                >
                  <input
                    type="checkbox"
                    checked={allChecked}
                    onChange={(e) => toggleCategory(cat, e.target.checked)}
                  />
                  <span>{cat}</span>
                  <span className="text-ink-muted dark:text-slate-400">
                    ({checkedCount}/{catItems.length})
                  </span>
                </label>
              );
            })}
          </div>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-2">
        <SearchInput
          value={search}
          onChange={setSearch}
          placeholder="Cari jenis/nama barang atau SKU..."
          className="w-full sm:w-72"
        />
        <select
          className="input w-full sm:w-52"
          value={categoryFilter}
          onChange={(e) => setCategoryFilter(e.target.value)}
        >
          <option value="ALL">Semua kategori</option>
          {categories.map((cat) => (
            <option key={cat} value={cat}>{cat}</option>
          ))}
        </select>
      </div>

      <div className="overflow-x-auto rounded-lg border border-ink-line dark:border-slate-800">
        <table className="w-full border-collapse">
          <thead className="border-b border-ink-line bg-page dark:border-slate-800 dark:bg-slate-800/60">
            <tr>
              <th className="th w-10 text-center">
                <input
                  type="checkbox"
                  checked={filteredItems.length > 0 && filteredItems.every((item) => selectedIds.includes(item.id))}
                  onChange={(e) => setSelectedIds((ids) => e.target.checked
                    ? Array.from(new Set([...ids, ...filteredItems.map((item) => item.id)]))
                    : ids.filter((id) => !filteredItems.some((item) => item.id === id)))}
                  aria-label="Pilih semua barang yang ditampilkan"
                />
              </th>
              <th className="th w-12 text-center">Aktif</th>
              <th className="th">Jenis / Nama Barang</th>
              <th className="th">Kategori</th>
              <th className="th w-32">Min Stock</th>
              <th className="th w-32">Normal Stock</th>
              <th className="th w-32">Max Stock</th>
              <th className="th w-32">Re-Order Level</th>
              <th className="th w-32">Re-Order Qty</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-ink-line dark:divide-slate-800">
            {filteredItems.map((item) => {
              const rule = getRule(item);
              const cat = getCategoryLabel(item);
              return (
                <tr key={item.id} className={rule.enabled ? '' : 'opacity-60'}>
                  <td className="td text-center">
                    <input
                      type="checkbox"
                      checked={selectedIds.includes(item.id)}
                      onChange={(e) => setSelectedIds((ids) => e.target.checked
                        ? [...ids, item.id]
                        : ids.filter((id) => id !== item.id))}
                      aria-label={`Pilih ${getItemName(item)}`}
                    />
                  </td>
                  <td className="td text-center">
                    <input
                      type="checkbox"
                      checked={Boolean(rule.enabled)}
                      onChange={(e) => setItemRule(item, { enabled: e.target.checked })}
                      aria-label={`Aktifkan aturan ${getItemName(item)}`}
                    />
                  </td>
                  <td className="td">
                    <p className="font-medium">{getItemName(item)}</p>
                    {(item.sku || item.code) && (
                      <p className="text-xs text-ink-muted dark:text-slate-400">{item.sku || item.code}</p>
                    )}
                  </td>
                  <td className="td text-ink-soft dark:text-slate-300">{cat}</td>
                  <td className="td">
                    <input
                      type="number"
                      min="0"
                      disabled={!rule.enabled}
                      className="input py-1.5"
                      value={rule.min}
                      onChange={(e) => setItemRule(item, { min: e.target.value })}
                    />
                  </td>
                  <td className="td">
                    <input
                      type="number"
                      min="0"
                      disabled={!rule.enabled}
                      className="input py-1.5"
                      value={rule.normal}
                      onChange={(e) => setItemRule(item, { normal: e.target.value })}
                    />
                  </td>
                  <td className="td">
                    <input
                      type="number"
                      min="0"
                      disabled={!rule.enabled}
                      className="input py-1.5"
                      value={rule.max}
                      onChange={(e) => setItemRule(item, { max: e.target.value })}
                    />
                  </td>
                  <td className="td">
                    <input
                      type="number"
                      min="0"
                      disabled={!rule.enabled}
                      className="input py-1.5"
                      value={rule.reorderLevel}
                      onChange={(e) => setItemRule(item, { reorderLevel: e.target.value })}
                    />
                  </td>
                  <td className="td">
                    <input
                      type="number"
                      min="0"
                      disabled={!rule.enabled}
                      className="input py-1.5"
                      value={rule.reorderQuantity}
                      onChange={(e) => setItemRule(item, { reorderQuantity: e.target.value })}
                    />
                  </td>
                </tr>
              );
            })}
            {!loading && filteredItems.length === 0 && (
              <tr>
                <td colSpan={9} className="td py-8 text-center text-ink-muted dark:text-slate-400">
                  Tidak ada barang yang cocok.
                </td>
              </tr>
            )}
          </tbody>
        </table>
      </div>
      <section className="rounded-lg border border-ink-line p-4 dark:border-slate-800">
        <h4 className="font-semibold">Riwayat perubahan stock rules</h4>
        {audits.length === 0 ? (
          <p className="mt-2 text-sm text-ink-muted">Belum ada perubahan yang tercatat.</p>
        ) : (
          <div className="mt-3 space-y-2">
            {audits.slice(0, 10).map((audit) => (
              <div key={audit.id} className="flex flex-wrap justify-between gap-2 border-t border-ink-line pt-2 text-xs dark:border-slate-800">
                <span>{audit.item_name || `Item #${audit.item_id}`} — {audit.user_name}</span>
                <span>{fmtDateTime(audit.created_at)}</span>
                <span>Min {audit.old_min_stock} → {audit.new_min_stock}, Normal {audit.old_normal_stock} → {audit.new_normal_stock}, Max {audit.old_max_stock} → {audit.new_max_stock}</span>
              </div>
            ))}
          </div>
        )}
      </section>
      <Modal open={previewOpen} onClose={() => setPreviewOpen(false)} title={`Preview stock rules (${previewRules.length} barang)`}>
        <div className="space-y-4">
          <p className="text-sm text-ink-soft">Perubahan akan disimpan ke server dalam satu transaksi dan dicatat pada audit trail.</p>
          <div className="max-h-80 overflow-auto rounded-lg border border-ink-line">
            <table className="w-full text-sm">
              <thead className="sticky top-0 bg-page"><tr>
                <th className="th">Barang</th><th className="th">Min</th><th className="th">Normal</th>
                <th className="th">Max</th><th className="th">Re-order</th><th className="th">Qty</th>
              </tr></thead>
              <tbody>{previewRules.map((rule) => (
                <tr key={rule.item}>
                  <td className="td">{rule.item_name}</td><td className="td">{rule.min_stock}</td>
                  <td className="td">{rule.normal_stock}</td><td className="td">{rule.max_stock}</td>
                  <td className="td">{rule.reorder_level}</td><td className="td">{rule.reorder_quantity}</td>
                </tr>
              ))}</tbody>
            </table>
          </div>
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setPreviewOpen(false)}>Batal</button>
            <button type="button" className="btn-primary" disabled={saving} onClick={applyRules}>
              {saving && <Loader2 size={15} className="animate-spin" />} Terapkan perubahan
            </button>
          </div>
        </div>
      </Modal>
    </form>
  );
}

export default function Settings() {
  const { user } = useAuth();
  const tabs = [
    { id: 'profile', label: 'Profile' },
    ...(can(user, 'users') ? [{ id: 'users', label: 'Users & roles' }] : []),
    ...(can(user, 'warehouses') ? [{ id: 'warehouses', label: 'Warehouses & Plants' }] : []),
    ...(can(user, 'users') ? [{ id: 'stock-rules', label: 'Stock rules' }] : []),
    // { id: 'api', label: 'Koneksi API' },
  ];
  const [tab, setTab] = useState('profile');
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight">Settings</h1>
        <p className="mt-1 text-sm text-ink-soft dark:text-slate-400">Profil, manajemen user & role, warehouse dan plant, stock rules, serta link API.</p>
      </div>
      <section className="card">
        <div className="flex gap-1 border-b border-ink-line px-4 pt-3 dark:border-slate-800">
          {tabs.map((t) => (
            <button key={t.id} onClick={() => setTab(t.id)} className={`-mb-px border-b-2 px-4 py-2 text-sm font-medium ${tab === t.id ? 'border-brand-500 text-brand-600' : 'border-transparent text-ink-soft hover:text-ink dark:text-slate-400 dark:hover:text-slate-100'}`}>{t.label}</button>
          ))}
        </div>
        {tab === 'profile' && <Profile />}
        {tab === 'users' && <Users />}
        {tab === 'warehouses' && <Warehouses />}
        {tab === 'stock-rules' && <CategoryStockRules />}
      </section>
    </div>
  );
}