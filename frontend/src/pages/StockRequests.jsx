import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { ClipboardList, Download, Eye, Plus, RefreshCw, Trash2 } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { DataTable, FormInput, FormSelect, FormTextarea, Modal, StatusBadge } from '../components/ui';

const STAFF = 'warehouse_staff';
const statusNames = {
  pending_warehouse_admin: 'Menunggu Warehouse Admin',
  checking_stock: 'Stok cukup - menunggu kesiapan',
  ready_for_collection: 'Siap diambil',
  partially_available: 'Stok tersedia sebagian',
  purchase_required: 'Perlu pembelian',
  pending_super_admin_approval: 'Menunggu approval',
  supplier_email_failed: 'Email supplier gagal',
  waiting_for_delivery: 'Menunggu supplier',
  stock_received: 'Barang diterima',
  partially_handed_over: 'Diserahkan sebagian',
  completed: 'Selesai',
};

export default function StockRequests() {
  const { user } = useAuth();
  const toast = useToast();
  const [searchParams, setSearchParams] = useSearchParams();
  const isStaff = user?.role === STAFF;
  const [requests, setRequests] = useState([]);
  const [items, setItems] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [formOpen, setFormOpen] = useState(false);
  const [purchaseRequest, setPurchaseRequest] = useState(null);
  const [selectedRequest, setSelectedRequest] = useState(null);
  const [busyId, setBusyId] = useState(null);
  const [form, setForm] = useState({
    items: [{ item: '', quantity: '' }],
    departmentOrLocation: '',
    reason: '',
    notes: '',
  });
  const [purchaseForm, setPurchaseForm] = useState({
    supplierName: '',
    supplierEmail: '',
    estimatedPrice: '',
    reason: '',
    notes: '',
  });

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const { data } = await api.get('/stock-requests/');
      setRequests(Array.isArray(data) ? data : []);
      if (isStaff && user?.warehouse) {
        const result = await api.get('/inventory/items/', {
          params: { warehouse: user.warehouse, page_size: 500, ordering: 'name' },
        });
        setItems(result.data.results || []);
      }
    } catch (e) {
      setError(errMsg(e));
    } finally {
      setLoading(false);
    }
  }, [isStaff, user?.warehouse]);

  useEffect(() => {
    load();
    const handleChange = () => load();
    window.addEventListener('wms:data-changed', handleChange);
    return () => window.removeEventListener('wms:data-changed', handleChange);
  }, [load]);

  useEffect(() => {
    const requestId = searchParams.get('spbId');
    if (!requestId) return;
    api.get(`/stock-requests/${requestId}/`)
      .then(({ data }) => setSelectedRequest(data))
      .catch((e) => toast.error(errMsg(e)))
      .finally(() => {
        const next = new URLSearchParams(searchParams);
        next.delete('spbId');
        setSearchParams(next, { replace: true });
      });
  }, [searchParams, setSearchParams, toast]);

  const createRequest = async (event) => {
    event.preventDefault();
    try {
      await api.post('/stock-requests/', {
        items: form.items.map((line) => ({ item: Number(line.item), quantity: Number(line.quantity) })),
        department_or_location: form.departmentOrLocation,
        reason: form.reason,
        notes: form.notes,
      });
      toast.success('SPB berhasil dikirim ke Warehouse Admin.');
      setFormOpen(false);
      setForm({ items: [{ item: '', quantity: '' }], departmentOrLocation: '', reason: '', notes: '' });
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    }
  };

  const runAction = async (request, action, successMessage, line = null) => {
    setBusyId(request.id);
    try {
      const endpoint = line
        ? `/stock-requests/${request.id}/items/${line.id}/${action}/`
        : `/stock-requests/${request.id}/${action}/`;
      const { data } = await api.post(endpoint);
      setSelectedRequest(data);
      toast.success(successMessage);
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusyId(null);
    }
  };

  const submitPurchaseRequest = async (event) => {
    event.preventDefault();
    if (!purchaseRequest) return;
    setBusyId(purchaseRequest.request.id);
    try {
      const { request, line } = purchaseRequest;
      await api.post(`/stock-requests/${request.id}/items/${line.id}/purchase-request/`, {
        supplier_name: purchaseForm.supplierName,
        supplier_email: purchaseForm.supplierEmail,
        estimated_price: purchaseForm.estimatedPrice === '' ? null : Number(purchaseForm.estimatedPrice),
        reason: purchaseForm.reason,
        notes: purchaseForm.notes,
      });
      toast.success('Purchase Request dikirim untuk approval Super Admin.');
      setPurchaseRequest(null);
      setPurchaseForm({ supplierName: '', supplierEmail: '', estimatedPrice: '', reason: '', notes: '' });
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusyId(null);
    }
  };

  const downloadPdf = async (request) => {
    try {
      const { data } = await api.get(`/stock-requests/${request.id}/pdf/`, { responseType: 'blob' });
      const url = URL.createObjectURL(data);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `SPB_${request.request_number}.pdf`;
      anchor.click();
      URL.revokeObjectURL(url);
    } catch (e) {
      toast.error(errMsg(e));
    }
  };

  const columns = [
    { key: 'request_number', header: 'Nomor SPB', render: (row) => <span className="font-semibold">{row.request_number}</span> },
    {
      key: 'items',
      header: 'Barang',
      render: (row) => <div><p className="font-medium">{row.items?.length || 1} jenis barang</p><p className="text-xs text-ink-muted">{row.items?.[0]?.item_name || row.item_name}</p></div>,
    },
    { key: 'requested_quantity', header: 'Total diminta' },
    ...(!isStaff ? [{ key: 'requester_name', header: 'Pemohon' }] : []),
    { key: 'status', header: 'Status', render: (row) => <StatusBadge status={row.status} label={statusNames[row.status] || row.status} /> },
    {
      key: 'actions',
      header: 'Tindakan',
      className: 'text-right',
      render: (row) => <button className="btn-outline !px-3 !py-1.5" onClick={() => setSelectedRequest(row)}>
        <Eye size={14} /> Detail
      </button>,
    },
  ];

  const closeDetails = () => {
    setSelectedRequest(null);
    if (searchParams.has('spbId')) {
      const next = new URLSearchParams(searchParams);
      next.delete('spbId');
      setSearchParams(next, { replace: true });
    }
  };
  const detailItems = selectedRequest?.items || [];
  const canCheckStock = !isStaff && detailItems.some((line) => [
    'pending_warehouse_admin', 'checking_stock', 'partially_available', 'purchase_required', 'stock_received',
  ].includes(line.status));

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-ink">{isStaff ? 'Request Items' : user?.role === 'super_admin' ? 'SPB Overview' : 'Checking Request'}</h1>
          <p className="mt-1 text-sm text-ink-soft">
            {isStaff ? 'Ajukan kebutuhan barang dan pantau proses penyerahannya.' : 'Periksa ketersediaan stok, siapkan barang, atau ajukan pembelian.'}
          </p>
        </div>
        <div className="flex gap-2">
          <button type="button" className="btn-outline" onClick={load} disabled={loading}><RefreshCw size={16} /> Muat ulang</button>
          {isStaff && <button type="button" className="btn-primary" onClick={() => setFormOpen(true)}><Plus size={16} /> Buat SPB</button>}
        </div>
      </div>

      <section className="card">
        <div className="flex items-center gap-3 border-b border-ink-line p-5">
          <ClipboardList size={20} className="text-brand-600" />
          <div><h2 className="font-semibold">Daftar SPB</h2><p className="text-sm text-ink-soft">{requests.length} permintaan</p></div>
        </div>
        <DataTable columns={columns} rows={requests} loading={loading} error={error} empty="Belum ada SPB." />
      </section>

      <Modal open={formOpen} onClose={() => setFormOpen(false)} title="Ajukan kebutuhan barang">
        <form className="space-y-4" onSubmit={createRequest}>
          <div className="space-y-3">
            {form.items.map((line, index) => (
              <div key={index} className="grid gap-3 rounded-lg border border-ink-line p-3 sm:grid-cols-[1fr_150px_auto]">
                <FormSelect
                  label={`Barang ${index + 1}`}
                  required
                  value={line.item}
                  onChange={(e) => setForm((current) => ({
                    ...current,
                    items: current.items.map((item, lineIndex) => lineIndex === index ? { ...item, item: e.target.value } : item),
                  }))}
                  options={items
                    .filter((item) => !form.items.some((selected, lineIndex) => lineIndex !== index && String(selected.item) === String(item.id)))
                    .map((item) => ({ value: item.id, label: `${item.sku} - ${item.name} (stok ${item.quantity} ${item.unit})` }))}
                />
                <FormInput
                  label="Jumlah"
                  required
                  type="number"
                  min="1"
                  value={line.quantity}
                  onChange={(e) => setForm((current) => ({
                    ...current,
                    items: current.items.map((item, lineIndex) => lineIndex === index ? { ...item, quantity: e.target.value } : item),
                  }))}
                />
                {form.items.length > 1 && (
                  <button type="button" className="btn-outline self-end !px-3 !py-2" aria-label="Hapus barang" onClick={() => setForm((current) => ({
                    ...current,
                    items: current.items.filter((_, lineIndex) => lineIndex !== index),
                  }))}>
                    <Trash2 size={15} />
                  </button>
                )}
              </div>
            ))}
            <button type="button" className="btn-outline" disabled={form.items.length >= 50} onClick={() => setForm((current) => ({
              ...current,
              items: [...current.items, { item: '', quantity: '' }],
            }))}>
              <Plus size={15} /> Tambah barang
            </button>
          </div>
          <FormInput label="Departemen / lokasi" required maxLength={160} value={form.departmentOrLocation} onChange={(e) => setForm({ ...form, departmentOrLocation: e.target.value })} />
          <FormTextarea label="Alasan kebutuhan" required value={form.reason} onChange={(e) => setForm({ ...form, reason: e.target.value })} />
          <FormTextarea label="Catatan" value={form.notes} onChange={(e) => setForm({ ...form, notes: e.target.value })} />
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setFormOpen(false)}>Batal</button>
            <button type="submit" className="btn-primary">Kirim SPB</button>
          </div>
        </form>
      </Modal>

      <Modal open={!!selectedRequest} onClose={closeDetails} size="lg" title={selectedRequest ? `SPB ${selectedRequest.request_number}` : 'Detail SPB'}>
        {selectedRequest && (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="text-sm text-ink-soft">
                {selectedRequest.requester_name} · {selectedRequest.warehouse_name} · {selectedRequest.department_or_location}
              </div>
              <div className="flex gap-2">
                <button type="button" className="btn-outline !px-3 !py-1.5" onClick={() => downloadPdf(selectedRequest)}>
                  <Download size={14} /> Unduh PDF
                </button>
                {canCheckStock && (
                  <button type="button" className="btn-primary !px-3 !py-1.5" disabled={busyId === selectedRequest.id} onClick={() => runAction(selectedRequest, 'check-stock', 'Pemeriksaan stok selesai.')}>
                    Periksa stok
                  </button>
                )}
              </div>
            </div>
            <div className="overflow-x-auto rounded-lg border border-ink-line">
              <table className="w-full min-w-[760px]">
                <thead className="bg-page"><tr>
                  <th className="th">Barang</th><th className="th">Diminta</th><th className="th">Tersedia</th>
                  <th className="th">Diserahkan</th><th className="th">Kekurangan</th><th className="th">Status</th>
                  <th className="th">Tindakan</th>
                </tr></thead>
                <tbody className="divide-y divide-ink-line">
                  {detailItems.map((line) => (
                    <tr key={line.id}>
                      <td className="td"><span className="font-medium">{line.item_name}</span><span className="block text-xs text-ink-muted">{line.item_sku}</span></td>
                      <td className="td">{line.requested_quantity} {line.unit}</td>
                      <td className="td">{line.available_quantity ?? '-'} {line.available_quantity == null ? '' : line.unit}</td>
                      <td className="td">{line.handed_over_quantity} {line.unit}</td>
                      <td className="td">{line.shortage_quantity ?? '-'} {line.shortage_quantity == null ? '' : line.unit}</td>
                      <td className="td"><StatusBadge status={line.status} label={statusNames[line.status] || line.status} /></td>
                      <td className="td">
                        {isStaff && line.status === 'ready_for_collection' ? (
                          <button className="btn-primary !px-2 !py-1.5" disabled={busyId === selectedRequest.id} onClick={() => runAction(selectedRequest, 'handover', 'Penyerahan stok dikonfirmasi.', line)}>Konfirmasi</button>
                        ) : !isStaff && line.status !== 'pending_warehouse_admin' && line.available_quantity > 0
                          && ['checking_stock', 'partially_available', 'purchase_required', 'stock_received'].includes(line.status) ? (
                            <button className="btn-outline !px-2 !py-1.5" disabled={busyId === selectedRequest.id} onClick={() => runAction(selectedRequest, 'ready', 'Barang siap diserahkan.', line)}>Siapkan</button>
                          ) : null}
                        {!isStaff && ['partially_available', 'purchase_required'].includes(line.status) && Number(line.shortage_quantity) > 0 && (
                          <button className="btn-primary ml-1 !px-2 !py-1.5" onClick={() => setPurchaseRequest({ request: selectedRequest, line })}>Buat PO</button>
                        )}
                      </td>
                    </tr>
                  ))}
                  {detailItems.length === 0 && <tr><td className="td text-center" colSpan={7}>Rincian barang tidak tersedia.</td></tr>}
                </tbody>
              </table>
            </div>
            <div><p className="text-xs font-semibold uppercase text-ink-muted">Alasan</p><p className="text-sm">{selectedRequest.reason}</p></div>
            {selectedRequest.notes && <div><p className="text-xs font-semibold uppercase text-ink-muted">Catatan</p><p className="text-sm">{selectedRequest.notes}</p></div>}
            <div>
              <p className="mb-2 text-sm font-semibold">Riwayat</p>
              <div className="max-h-40 space-y-2 overflow-auto text-xs">
                {(selectedRequest.logs || []).map((log) => <p key={log.id} className="border-l-2 border-brand-300 pl-2">
                  {log.detail} · {log.user_name || 'Sistem'} · {new Date(log.created_at).toLocaleString()}
                </p>)}
              </div>
            </div>
          </div>
        )}
      </Modal>

      <Modal open={!!purchaseRequest} onClose={() => setPurchaseRequest(null)} title={`Buat Purchase Request${purchaseRequest ? ` - ${purchaseRequest.request.request_number}` : ''}`}>
        <form className="space-y-4" onSubmit={submitPurchaseRequest}>
          <div className="rounded-lg bg-page p-3 text-sm">
            <p className="font-medium">{purchaseRequest?.line.item_name} ({purchaseRequest?.line.item_sku})</p>
            <p className="text-ink-soft">Kekurangan: {purchaseRequest?.line.shortage_quantity} {purchaseRequest?.line.unit}</p>
          </div>
          <FormInput label="Nama supplier" required value={purchaseForm.supplierName} onChange={(e) => setPurchaseForm({ ...purchaseForm, supplierName: e.target.value })} />
          <FormInput label="Email supplier" required type="email" value={purchaseForm.supplierEmail} onChange={(e) => setPurchaseForm({ ...purchaseForm, supplierEmail: e.target.value })} />
          <FormInput label="Estimasi harga per unit" type="number" min="0" step="0.01" value={purchaseForm.estimatedPrice} onChange={(e) => setPurchaseForm({ ...purchaseForm, estimatedPrice: e.target.value })} />
          <FormTextarea label="Alasan pembelian" value={purchaseForm.reason} onChange={(e) => setPurchaseForm({ ...purchaseForm, reason: e.target.value })} />
          <FormTextarea label="Catatan" value={purchaseForm.notes} onChange={(e) => setPurchaseForm({ ...purchaseForm, notes: e.target.value })} />
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setPurchaseRequest(null)}>Batal</button>
            <button type="submit" className="btn-primary" disabled={busyId === purchaseRequest?.request.id}>Ajukan approval</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
