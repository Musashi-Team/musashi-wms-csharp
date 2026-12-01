import { useCallback, useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Check, Eye, X } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useToast } from '../context/ToastContext';
import { DataTable, FormTextarea, Modal, StatusBadge } from '../components/ui';
import { fmtDateTime } from '../utils/format';

const requestTypeNames = {
  spb_based: 'SPB-Based',
  stock_reorder: 'Stock Reorder',
};

export default function Approval() {
  const toast = useToast();
  const [searchParams, setSearchParams] = useSearchParams();
  const [requests, setRequests] = useState([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [busyId, setBusyId] = useState(null);
  const [rejecting, setRejecting] = useState(null);
  const [reason, setReason] = useState('');
  const [selectedRequest, setSelectedRequest] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const { data } = await api.get('/purchase-requests/');
      setRequests(Array.isArray(data) ? data.filter((request) => request.status === 'pending_approval') : []);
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

  const approve = async (request) => {
    setBusyId(request.id);
    try {
      const { data } = await api.post(`/purchase-requests/${request.id}/approve/`, { reason: '' });
      toast[data.email_status === 'sent' ? 'success' : 'error'](
        data.email_status === 'sent'
          ? `PO ${request.request_number} disetujui dan email supplier terkirim.`
          : `PO disetujui, tetapi email supplier gagal: ${data.email_error || 'periksa konfigurasi SMTP.'}`
      );
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusyId(null);
    }
  };

  const reject = async (event) => {
    event.preventDefault();
    if (!rejecting) return;
    setBusyId(rejecting.id);
    try {
      await api.post(`/purchase-requests/${rejecting.id}/reject/`, { reason });
      toast.success(`Purchase Request ${rejecting.request_number} ditolak.`);
      setRejecting(null);
      setReason('');
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusyId(null);
    }
  };

  const columns = [
    { key: 'request_number', header: 'Nomor PO', render: (r) => <span className="font-semibold">{r.request_number}</span> },
    { key: 'request_type', header: 'Sumber', render: (r) => requestTypeNames[r.request_type] || r.request_type },
    {
      key: 'item_name',
      header: 'Barang',
      render: (r) => <div><p className="font-medium">{r.items?.length > 1 ? `${r.items.length} jenis barang` : r.item_name}</p><p className="text-xs text-ink-muted">{r.items?.length > 1 ? r.items.map((item) => item.item_name).join(', ') : r.item_sku}</p></div>,
    },
    { key: 'item_count', header: 'Jumlah jenis', render: (r) => r.item_count || 1 },
    { key: 'total_estimated_amount', header: 'Estimasi total', render: (r) => r.total_estimated_amount == null ? '-' : Number(r.total_estimated_amount).toLocaleString('id-ID', { maximumFractionDigits: 2 }) },
    { key: 'warehouse_name', header: 'Warehouse' },
    {
      key: 'supplier',
      header: 'Supplier',
      render: (r) => <div>{r.supplier_name}<p className="text-xs text-ink-muted">{r.supplier_email}</p></div>,
    },
    { key: 'requested_by_name', header: 'Diajukan oleh' },
    { key: 'created_at', header: 'Tanggal', render: (r) => fmtDateTime(r.created_at) },
    {
      key: 'actions',
      header: 'Keputusan',
      className: 'text-right',
      render: (r) => (
        <div className="flex justify-end gap-2">
          <button type="button" className="btn-outline !px-3 !py-1.5" onClick={() => setSelectedRequest(r)}><Eye size={14} /> Detail</button>
          <button type="button" className="btn-outline !px-3 !py-1.5" disabled={busyId === r.id} onClick={() => { setRejecting(r); setReason(''); }}>
            <X size={15} /> Tolak
          </button>
          <button type="button" className="btn-primary !px-3 !py-1.5" disabled={busyId === r.id} onClick={() => approve(r)}>
            <Check size={15} /> Setujui
          </button>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink">Purchase Approval</h1>
        <p className="mt-1 text-sm text-ink-soft">Tinjau purchase request. Email supplier dikirim setelah keputusan approval tersimpan.</p>
      </div>
      <section className="card">
        <div className="border-b border-ink-line p-5">
          <h2 className="font-semibold">Menunggu persetujuan</h2>
          <p className="mt-1 text-sm text-ink-soft">{requests.length} Purchase Request menunggu keputusan.</p>
        </div>
        <DataTable columns={columns} rows={requests} loading={loading} error={error} empty="Tidak ada Purchase Request yang menunggu persetujuan." />
      </section>
      <Modal open={!!rejecting} onClose={() => setRejecting(null)} title={`Tolak ${rejecting?.request_number || 'Purchase Request'}`}>
        <form className="space-y-4" onSubmit={reject}>
          <FormTextarea label="Alasan penolakan" required value={reason} onChange={(e) => setReason(e.target.value)} />
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setRejecting(null)}>Batal</button>
            <button type="submit" className="btn-primary" disabled={busyId === rejecting?.id || !reason.trim()}>Tolak Purchase Request</button>
          </div>
        </form>
      </Modal>
      <Modal open={!!selectedRequest} onClose={closeDetails} size="lg" title={selectedRequest ? `Purchase Request ${selectedRequest.request_number}` : 'Purchase Request'}>
        {selectedRequest && (
          <div className="space-y-4 text-sm">
            <div className="grid gap-3 sm:grid-cols-2">
              <p><span className="text-ink-muted">Sumber:</span> {requestTypeNames[selectedRequest.request_type] || selectedRequest.request_type}</p>
              {selectedRequest.stock_request_number && <p><span className="text-ink-muted">SPB:</span> {selectedRequest.stock_request_number}</p>}
              <p><span className="text-ink-muted">Warehouse:</span> {selectedRequest.warehouse_name}</p>
              <p><span className="text-ink-muted">Supplier:</span> {selectedRequest.supplier_name} · {selectedRequest.supplier_email}</p>
              <p><span className="text-ink-muted">Pemohon:</span> {selectedRequest.requested_by_name}</p>
            </div>
            {selectedRequest.items?.length > 0 && (
              <div className="overflow-x-auto">
                <h3 className="mb-2 font-semibold">Rincian Barang</h3>
                <table className="w-full min-w-[560px] text-left text-xs">
                  <thead><tr className="border-b border-ink-line"><th className="p-2">Barang</th><th className="p-2">Stok (Min/Normal/Max)</th><th className="p-2">Reorder (Level/Qty)</th><th className="p-2">Jumlah Diminta</th><th className="p-2">Harga/Unit</th></tr></thead>
                  <tbody>{selectedRequest.items.map((item) => (
                    <tr key={item.id} className="border-b border-ink-line">
                      <td className="p-2">{item.item_name} ({item.item_sku})</td>
                      <td className="p-2">{item.current_stock} ({item.min_stock}/{item.normal_stock}/{item.max_stock})</td>
                      <td className="p-2">{item.reorder_level}/{item.reorder_quantity}</td>
                      <td className="p-2">{item.requested_quantity} {item.unit}</td>
                      <td className="p-2">{item.estimated_unit_price == null ? '-' : Number(item.estimated_unit_price).toLocaleString('id-ID', { maximumFractionDigits: 2 })}</td>
                    </tr>
                  ))}</tbody>
                </table>
              </div>
            )}
            {selectedRequest.reason && <p><span className="text-ink-muted">Alasan:</span> {selectedRequest.reason}</p>}
            {selectedRequest.notes && <p><span className="text-ink-muted">Catatan:</span> {selectedRequest.notes}</p>}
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
