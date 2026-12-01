import { useEffect, useState } from 'react';
import { Eye } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useToast } from '../context/ToastContext';
import useList from '../hooks/useList';
import { fmtDate } from '../utils/format';
import { DataTable, Pagination } from '../components/ui';
import PreOrderDetail from '../components/PreOrderDetail';

const PAGE_SIZE = 10;

export default function Approval() {
  const toast = useToast();
  const [page, setPage] = useState(1);
  const [detailId, setDetailId] = useState(null);
  const [approvingId, setApprovingId] = useState(null);
  const [supplierEmailConfigured, setSupplierEmailConfigured] = useState(false);
  const { results, count, loading, error } = useList('/pre-orders/', {
    pre_order: true,
    status: 'pending_approval',
    ordering: '-created_at',
    page,
    page_size: PAGE_SIZE,
  });

  useEffect(() => {
    api.get('/pre-orders/supplier-email-status/')
      .then(({ data }) => setSupplierEmailConfigured(Boolean(data.configured)))
      .catch((e) => {
        setSupplierEmailConfigured(false);
        toast.error(errMsg(e));
      });
  }, []); // eslint-disable-line react-hooks/exhaustive-deps

  const approve = async (request) => {
    setApprovingId(request.id);
    try {
      await api.post(`/pre-orders/${request.id}/approve/`);
      toast.success(`PO ${request.po_number} disetujui dan email terkirim ke supplier.`);
      notifyChange();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setApprovingId(null);
    }
  };

  const columns = [
    {
      key: 'po_number',
      header: 'Nomor PO',
      render: (request) => <span className="font-medium">{request.po_number}</span>,
    },
    {
      key: 'product',
      header: 'Produk',
      render: (request) => (
        <div>
          <p className="font-medium">{request.product_name || request.title}</p>
          <p className="text-xs text-ink-muted">{request.product_sku || request.inventory_item_sku}</p>
        </div>
      ),
    },
    { key: 'quantity', header: 'Jumlah' },
    { key: 'warehouse_name', header: 'Warehouse' },
    { key: 'supplier_email', header: 'Email supplier' },
    { key: 'created_by_name', header: 'Diajukan oleh' },
    { key: 'order_date', header: 'Tanggal pesan', render: (request) => fmtDate(request.order_date) },
    {
      key: 'urgency',
      header: 'Urgensi',
      render: (request) => (
        <span className={request.is_urgent ? 'font-semibold text-brand-600' : 'text-ink-soft'}>
          {request.is_urgent ? 'Urgent' : 'Normal'}
        </span>
      ),
    },
    {
      key: 'lead_time',
      header: 'Lead time',
      render: (request) => (
        <span className="whitespace-nowrap text-xs">
          1 + {request.supplier_processing_days} + {request.shipping_days} + {request.inbound_days} = {request.lead_time_days} hari
        </span>
      ),
    },
    { key: 'expected_arrival_date', header: 'Estimasi tiba', render: (request) => fmtDate(request.expected_arrival_date) },
    {
      key: 'actions',
      header: 'Detail / Approve',
      className: 'text-right',
      render: (request) => (
        <div className="flex items-center justify-end gap-3">
          <button
            type="button"
            className="rounded p-1.5 text-ink-muted hover:bg-page"
            onClick={() => setDetailId(request.id)}
            aria-label={`Lihat keterangan PO ${request.po_number}`}
            title="Lihat keterangan PO"
          >
            <Eye size={16} />
          </button>
          <label className="flex items-center gap-2 text-sm" title={supplierEmailConfigured ? 'Approve dan kirim PO ke supplier' : 'Konfigurasi SMTP supplier belum lengkap'}>
            <input
              type="checkbox"
              checked={false}
              disabled={approvingId !== null}
              onChange={() => approve(request)}
              aria-label={`Approve PO ${request.po_number}`}
              className="h-4 w-4 accent-emerald-600"
            />
            Approve
          </label>
        </div>
      ),
    },
  ];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink">Approval Request PO</h1>
        <p className="mt-1 text-sm text-ink-soft">
          Tinjau detail permintaan dari warehouse dan setujui PO yang akan dikirim ke supplier.
        </p>
      </div>

      {!supplierEmailConfigured && (
        <div className="rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-800 dark:border-amber-900/50 dark:bg-amber-950/30 dark:text-amber-200">
          Anda dapat mencoba approval, tetapi PO tetap pending jika SMTP belum terkonfigurasi atau email gagal dikirim.
        </div>
      )}

      <section className="card">
        <div className="border-b border-ink-line p-5">
          <h2 className="font-semibold">Menunggu persetujuan</h2>
          <p className="mt-1 text-sm text-ink-soft">{count} Request PO menunggu keputusan.</p>
        </div>
        <DataTable
          columns={columns}
          rows={results}
          loading={loading}
          error={error}
          empty="Tidak ada Request PO yang menunggu persetujuan."
        />
        <Pagination page={page} pageSize={PAGE_SIZE} count={count} onChange={setPage} />
      </section>

      <PreOrderDetail preOrderId={detailId} onClose={() => setDetailId(null)} />
    </div>
  );
}
