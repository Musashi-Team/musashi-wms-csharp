import { useCallback, useEffect, useState } from 'react';
import { useNavigate, useSearchParams } from 'react-router-dom';
import { Eye, Mail, PackageCheck, Plus, RefreshCw, Trash2 } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useToast } from '../context/ToastContext';
import { DataTable, FormInput, FormTextarea, Modal, StatusBadge } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { fmtDateTime } from '../utils/format';

const statusNames = {
  pending_approval: 'Menunggu approval',
  approved: 'Disetujui',
  rejected: 'Ditolak',
  received: 'Diterima',
};

const requestTypeNames = {
  spb_based: 'SPB-Based',
  stock_reorder: 'Stock Reorder',
};

function formatAmount(amount) {
  return amount == null ? '-' : Number(amount).toLocaleString('id-ID', { maximumFractionDigits: 2 });
}

export default function PurchaseRequests() {
  const toast = useToast();
  const navigate = useNavigate();
  const { user } = useAuth();
  const [searchParams, setSearchParams] = useSearchParams();
  const [requests, setRequests] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [busyId, setBusyId] = useState(null);
  const [selectedRequest, setSelectedRequest] = useState(null);
  const [createOpen, setCreateOpen] = useState(false);
  const [requestType, setRequestType] = useState('stock_reorder');
  const [candidates, setCandidates] = useState([]);
  const [candidateId, setCandidateId] = useState('');
  const [selectedItems, setSelectedItems] = useState([]);
  const [loadingCandidates, setLoadingCandidates] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [form, setForm] = useState({ supplierName: '', supplierEmail: '', reason: '', notes: '' });

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const { data } = await api.get('/purchase-requests/');
      setRequests(Array.isArray(data) ? data : []);
    } catch (e) {
      setError(errMsg(e));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
    const handleChange = () => load();
    window.addEventListener('wms:data-changed', handleChange);
    return () => window.removeEventListener('wms:data-changed', handleChange);
  }, [load]);

  useEffect(() => {
    if (!createOpen || requestType !== 'stock_reorder') return undefined;
    let active = true;
    setLoadingCandidates(true);
    api.get('/purchase-requests/reorder/items/')
      .then(({ data }) => {
        if (!active) return;
        const available = Array.isArray(data) ? data : [];
        setCandidates(available);
        setCandidateId((current) => current && available.some((item) => String(item.id) === current)
          ? current
          : String(available[0]?.id || ''));
      })
      .catch((e) => {
        if (active) toast.error(errMsg(e));
      })
      .finally(() => {
        if (active) setLoadingCandidates(false);
      });
    return () => { active = false; };
  }, [createOpen, requestType, toast]);

  useEffect(() => {
    const requestId = searchParams.get('purchaseRequestId');
    if (!requestId) return;
    api.get(`/purchase-requests/${requestId}/`)
      .then(({ data }) => setSelectedRequest(data))
      .catch((e) => toast.error(errMsg(e)))
      .finally(() => {
        const next = new URLSearchParams(searchParams);
        next.delete('purchaseRequestId');
        setSearchParams(next, { replace: true });
      });
  }, [searchParams, setSearchParams, toast]);

  const closeDetails = () => {
    setSelectedRequest(null);
    if (searchParams.has('purchaseRequestId')) {
      const next = new URLSearchParams(searchParams);
      next.delete('purchaseRequestId');
      setSearchParams(next, { replace: true });
    }
  };

  const closeCreate = () => {
    setCreateOpen(false);
    setSelectedItems([]);
    setForm({ supplierName: '', supplierEmail: '', reason: '', notes: '' });
  };

  const addItem = () => {
    const candidate = candidates.find((item) => String(item.id) === candidateId);
    if (!candidate || selectedItems.some((item) => item.id === candidate.id)) return;
    setSelectedItems((current) => [...current, {
      ...candidate,
      requested_quantity: candidate.recommended_quantity,
      estimated_unit_price: '',
    }]);
    const next = candidates.find((item) => item.id !== candidate.id && !selectedItems.some((selected) => selected.id === item.id));
    setCandidateId(String(next?.id || ''));
  };

  const updateItem = (id, field, value) => {
    setSelectedItems((current) => current.map((item) => item.id === id ? { ...item, [field]: value } : item));
  };

  const action = async (request, endpoint, success) => {
    setBusyId(request.id);
    try {
      await api.post(`/purchase-requests/${request.id}/${endpoint}/`);
      toast.success(success);
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusyId(null);
    }
  };

  const submitReorderRequest = async (event) => {
    event.preventDefault();
    if (selectedItems.length === 0) {
      toast.error('Tambahkan minimal satu barang reorder.');
      return;
    }
    if (selectedItems.some((item) => !Number.isInteger(Number(item.requested_quantity)) || Number(item.requested_quantity) <= 0)) {
      toast.error('Jumlah pembelian setiap barang harus bilangan bulat positif.');
      return;
    }
    setSubmitting(true);
    try {
      await api.post('/purchase-requests/reorder/', {
        supplier_name: form.supplierName.trim(),
        supplier_email: form.supplierEmail.trim(),
        reason: form.reason.trim(),
        notes: form.notes.trim(),
        items: selectedItems.map((item) => ({
          item: item.id,
          requested_quantity: Number(item.requested_quantity),
          estimated_unit_price: item.estimated_unit_price === '' ? null : Number(item.estimated_unit_price),
        })),
      });
      toast.success('Purchase Request reorder berhasil diajukan untuk approval Super Admin.');
      closeCreate();
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setSubmitting(false);
    }
  };

  const columns = [
    { key: 'request_number', header: 'PR Number', render: (r) => <span className="font-semibold">{r.request_number}</span> },
    { key: 'request_date', header: 'Tanggal', render: (r) => fmtDateTime(r.request_date || r.created_at) },
    { key: 'requested_by_name', header: 'Diajukan oleh' },
    { key: 'warehouse_name', header: 'Warehouse' },
    { key: 'item_count', header: 'Jumlah jenis barang', render: (r) => r.item_count || 1 },
    { key: 'supplier_name', header: 'Supplier', render: (r) => <div>{r.supplier_name}<p className="text-xs text-ink-muted">{r.supplier_email}</p></div> },
    { key: 'request_type', header: 'Sumber', render: (r) => requestTypeNames[r.request_type] || r.request_type },
    { key: 'total_estimated_amount', header: 'Estimasi total', render: (r) => formatAmount(r.total_estimated_amount) },
    { key: 'status', header: 'Status', render: (r) => <StatusBadge status={r.status} label={statusNames[r.status] || r.status} /> },
    {
      key: 'email_status',
      header: 'Email supplier',
      render: (r) => (
        <div>
          <StatusBadge status={r.email_status === 'sent' ? 'approved' : r.email_status === 'failed' ? 'rejected' : 'pending_approval'} label={r.email_status} />
          {r.email_error && <p className="mt-1 max-w-48 text-xs text-brand-600">{r.email_error}</p>}
        </div>
      ),
    },
    {
      key: 'actions',
      header: 'Tindakan',
      className: 'text-right',
      render: (r) => (
        <div className="flex justify-end gap-2">
          <button type="button" className="btn-outline !px-3 !py-1.5" onClick={() => setSelectedRequest(r)}><Eye size={14} /> Detail</button>
          {r.status === 'approved' && r.email_status === 'failed' && (
            <button className="btn-outline !px-3 !py-1.5" disabled={busyId === r.id} onClick={() => action(r, 'retry-email', 'Email PO berhasil dikirim ulang.')}>
              <Mail size={15} /> Kirim ulang
            </button>
          )}
          {r.status === 'approved' && r.email_status === 'sent' && (
            <button className="btn-primary !px-3 !py-1.5" disabled={busyId === r.id} onClick={() => action(r, 'receive', 'Penerimaan barang dan stok berhasil dicatat.')}>
              <PackageCheck size={15} /> Terima barang
            </button>
          )}
          {r.status === 'rejected' && <span className="text-xs text-ink-muted">{r.decision_reason}</span>}
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-ink">Purchase Requests</h1>
          <p className="mt-1 text-sm text-ink-soft">Pantau approval, komunikasi supplier, dan penerimaan barang.</p>
        </div>
        <div className="flex gap-2">
          <button type="button" className="btn-outline" onClick={load} disabled={loading}><RefreshCw size={16} /> Muat ulang</button>
          <button type="button" className="btn-primary" onClick={() => { setRequestType('stock_reorder'); setCreateOpen(true); }}><Plus size={16} /> Add Purchase Request</button>
        </div>
      </div>
      <section className="card">
        <div className="border-b border-ink-line p-5"><h2 className="font-semibold">Daftar Purchase Request</h2><p className="mt-1 text-sm text-ink-soft">{requests.length} permintaan</p></div>
        <DataTable columns={columns} rows={requests} loading={loading} error={error} empty="Belum ada Purchase Request." />
      </section>

      <Modal open={createOpen} onClose={closeCreate} size="lg" title="Add Purchase Request">
        <div className="space-y-4">
          <label className="block text-sm">
            <span className="mb-1 block font-medium">Jenis pengajuan</span>
            <select className="input w-full" value={requestType} onChange={(event) => setRequestType(event.target.value)}>
              <option value="spb_based">SPB-Based Purchase Request</option>
              <option value="stock_reorder">Stock Reorder Purchase Request</option>
            </select>
          </label>
          {requestType === 'spb_based' ? (
            <div className="space-y-3 rounded-lg border border-ink-line p-4 text-sm">
              <p>Pengajuan SPB menggunakan alur yang tersedia pada halaman Stock Requests. Pilih barang yang kekurangan stok dari transaksi SPB terkait.</p>
              <button type="button" className="btn-primary" onClick={() => { closeCreate(); navigate('/stock-requests'); }}>Buka Stock Requests</button>
            </div>
          ) : (
            <form className="space-y-4" onSubmit={submitReorderRequest}>
              <section className="rounded-lg border border-ink-line p-4">
                <h3 className="font-semibold">Purchase Request Information</h3>
                <div className="mt-3 grid gap-3 sm:grid-cols-2">
                  <p><span className="text-ink-muted">PR Number:</span> Dibuat otomatis saat diajukan</p>
                  <p><span className="text-ink-muted">Request Date:</span> {fmtDateTime(new Date().toISOString())}</p>
                  <p><span className="text-ink-muted">Requested By:</span> {user?.full_name || user?.username || '-'}</p>
                  <p><span className="text-ink-muted">Warehouse:</span> {user?.warehouse_name || '-'}</p>
                </div>
                <div className="mt-3 grid gap-3 sm:grid-cols-2">
                  <FormInput label="Supplier" required value={form.supplierName} onChange={(event) => setForm((current) => ({ ...current, supplierName: event.target.value }))} />
                  <FormInput label="Supplier Email" type="email" required value={form.supplierEmail} onChange={(event) => setForm((current) => ({ ...current, supplierEmail: event.target.value }))} />
                  <FormInput label="Reason for Purchase" required value={form.reason} onChange={(event) => setForm((current) => ({ ...current, reason: event.target.value }))} />
                  <FormInput label="Additional Notes" value={form.notes} onChange={(event) => setForm((current) => ({ ...current, notes: event.target.value }))} />
                </div>
              </section>

              <section className="rounded-lg border border-ink-line p-4">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <h3 className="font-semibold">Stock Reorder Items</h3>
                  {selectedItems.length > 0 && <span className="text-xs text-ink-muted">{selectedItems.length} item</span>}
                </div>
                <div className="mt-3 flex gap-2">
                  <select className="input min-w-0 flex-1" value={candidateId} onChange={(event) => setCandidateId(event.target.value)} disabled={loadingCandidates || candidates.length === 0}>
                    <option value="">{loadingCandidates ? 'Memuat kandidat...' : candidates.length === 0 ? 'Tidak ada barang yang perlu reorder' : 'Pilih barang yang perlu reorder'}</option>
                    {candidates.filter((item) => !selectedItems.some((selected) => selected.id === item.id)).map((item) => (
                      <option key={item.id} value={item.id}>{item.name} ({item.sku}) — stok {item.current_stock}, rekomendasi {item.recommended_quantity}</option>
                    ))}
                  </select>
                  <button type="button" className="btn-outline shrink-0" onClick={addItem} disabled={!candidateId}><Plus size={16} /> Add Item</button>
                </div>
                {selectedItems.map((item) => (
                  <div key={item.id} className="mt-3 rounded-md border border-ink-line p-3">
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <p className="font-medium">{item.name} <span className="text-xs text-ink-muted">{item.sku}</span></p>
                        <p className="text-xs text-ink-muted">{item.category || '-'} · Stok {item.current_stock} · Min {item.min_stock} · Normal {item.normal_stock} · Max {item.max_stock} · Reorder level {item.reorder_level} · Rekomendasi {item.recommended_quantity} {item.unit}</p>
                      </div>
                      <button type="button" className="rounded p-1 text-ink-muted hover:text-brand-600" aria-label="Hapus item" onClick={() => setSelectedItems((current) => current.filter((entry) => entry.id !== item.id))}><Trash2 size={16} /></button>
                    </div>
                    <div className="mt-3 grid gap-3 sm:grid-cols-2">
                      <label className="block text-sm">
                        <span className="mb-1 block font-medium">Requested Purchase Quantity ({item.unit})</span>
                        <input className="input w-full" type="number" min="1" max={item.max_stock > 0 ? Math.max(0, item.max_stock - item.current_stock) : undefined} step="1" required value={item.requested_quantity} onChange={(event) => updateItem(item.id, 'requested_quantity', event.target.value)} />
                      </label>
                      <label className="block text-sm">
                        <span className="mb-1 block font-medium">Estimated Unit Price</span>
                        <input className="input w-full" type="number" min="0" step="0.01" value={item.estimated_unit_price} onChange={(event) => updateItem(item.id, 'estimated_unit_price', event.target.value)} />
                      </label>
                    </div>
                  </div>
                ))}
                {!loadingCandidates && candidates.length === 0 && <p className="mt-3 text-sm text-ink-muted">Tidak ada barang dengan stok di bawah reorder level dan aturan stok yang aktif.</p>}
              </section>
              <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
                <button type="button" className="btn-outline" onClick={closeCreate} disabled={submitting}>Batal</button>
                <button type="submit" className="btn-primary" disabled={submitting || selectedItems.length === 0}>Submit for Approval</button>
              </div>
            </form>
          )}
        </div>
      </Modal>

      <Modal open={!!selectedRequest} onClose={closeDetails} size="lg" title={selectedRequest ? `Purchase Request ${selectedRequest.request_number}` : 'Purchase Request'}>
        {selectedRequest && (
          <div className="space-y-4 text-sm">
            <div className="grid gap-3 sm:grid-cols-2">
              <p><span className="text-ink-muted">Sumber:</span> {requestTypeNames[selectedRequest.request_type] || selectedRequest.request_type}</p>
              <p><span className="text-ink-muted">Tanggal:</span> {fmtDateTime(selectedRequest.request_date || selectedRequest.created_at)}</p>
              <p><span className="text-ink-muted">Requested By:</span> {selectedRequest.requested_by_name}</p>
              <p><span className="text-ink-muted">Warehouse:</span> {selectedRequest.warehouse_name}</p>
              <p><span className="text-ink-muted">Supplier:</span> {selectedRequest.supplier_name} · {selectedRequest.supplier_email}</p>
              <p><span className="text-ink-muted">Status:</span> {statusNames[selectedRequest.status] || selectedRequest.status}</p>
              {selectedRequest.stock_request_number && <p><span className="text-ink-muted">SPB:</span> {selectedRequest.stock_request_number}</p>}
              <p><span className="text-ink-muted">Estimasi Total:</span> {formatAmount(selectedRequest.total_estimated_amount)}</p>
            </div>
            {selectedRequest.items?.length > 0 && (
              <div className="overflow-x-auto">
                <h3 className="mb-2 font-semibold">Items</h3>
                <table className="w-full min-w-[640px] text-left text-xs">
                  <thead><tr className="border-b border-ink-line"><th className="p-2">Barang</th><th className="p-2">Kategori</th><th className="p-2">Stok (Min/Normal/Max)</th><th className="p-2">Reorder (Level/Qty)</th><th className="p-2">Diminta</th><th className="p-2">Harga/Unit</th></tr></thead>
                  <tbody>{selectedRequest.items.map((item) => (
                    <tr key={item.id} className="border-b border-ink-line">
                      <td className="p-2">{item.item_name} <span className="text-ink-muted">{item.item_sku}</span></td>
                      <td className="p-2">{item.category || '-'}</td>
                      <td className="p-2">{item.current_stock} ({item.min_stock}/{item.normal_stock}/{item.max_stock})</td>
                      <td className="p-2">{item.reorder_level}/{item.reorder_quantity}</td>
                      <td className="p-2">{item.requested_quantity} {item.unit}</td>
                      <td className="p-2">{formatAmount(item.estimated_unit_price)}</td>
                    </tr>
                  ))}</tbody>
                </table>
              </div>
            )}
            {selectedRequest.reason && <p><span className="text-ink-muted">Alasan:</span> {selectedRequest.reason}</p>}
            {selectedRequest.notes && <p><span className="text-ink-muted">Catatan:</span> {selectedRequest.notes}</p>}
            {selectedRequest.decision_reason && <p><span className="text-ink-muted">Keputusan:</span> {selectedRequest.decision_reason}</p>}
            <div>
              <h3 className="mb-2 font-semibold">Riwayat</h3>
              {(selectedRequest.logs || []).map((log) => <p key={log.id} className="border-l-2 border-brand-300 py-1 pl-2 text-xs">
                {log.detail} · {log.user_name || 'Sistem'} · {fmtDateTime(log.created_at)}
              </p>)}
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
