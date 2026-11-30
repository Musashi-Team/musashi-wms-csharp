import { useEffect, useMemo, useState } from 'react';
import { Loader2 } from 'lucide-react';
import api, { errMsg, fieldErrors, notifyChange } from '../api/client';
import { useFacility } from '../context/FacilityContext';
import { useToast } from '../context/ToastContext';
import useLookups from '../hooks/useLookups';
import { fmtDate, todayIso } from '../utils/format';
import { FormInput, FormSelect, Modal } from './ui';

export const PRIORITY_OPTIONS = [
  { value: 'high', label: 'High' },
  { value: 'medium', label: 'Medium' },
  { value: 'low', label: 'Low' },
];

export const STATUS_OPTIONS = [
  { value: 'pending_approval', label: 'Menunggu persetujuan' },
  { value: 'approved', label: 'Approved' },
  { value: 'scheduled', label: 'Scheduled' },
  { value: 'in_progress', label: 'In progress' },
  { value: 'completed', label: 'Completed' },
  { value: 'overdue', label: 'Overdue' },
  { value: 'cancelled', label: 'Cancelled' },
];

function estimateArrival(orderDate, leadTimeDays) {
  if (!orderDate || !Number.isSafeInteger(leadTimeDays) || leadTimeDays < 0) return '';
  const [year, month, day] = orderDate.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day + leadTimeDays));
  if (Number.isNaN(date.getTime())) return '';
  return date.toISOString().slice(0, 10);
}

function validDuration(value) {
  return value !== '' && Number.isInteger(Number(value)) && Number(value) >= 0;
}

export default function WorkOrderForm({ open, onClose, workOrder }) {
  const { warehouseId } = useFacility();
  const toast = useToast();
  const { inventoryItems } = useLookups(workOrder?.warehouse || warehouseId);
  const [form, setForm] = useState({});
  const [errors, setErrors] = useState({});
  const [saving, setSaving] = useState(false);

  const productOptions = useMemo(
    () => inventoryItems.map((item) => ({ value: item.id, label: `${item.sku} - ${item.name}` })),
    [inventoryItems]
  );
  const leadTimeDays = 1
    + (Number(form.supplierProcessingDays) || 0)
    + (Number(form.shippingDays) || 0)
    + (Number(form.inboundDays) || 0);
  const estimatedArrival = estimateArrival(form.orderDate, leadTimeDays);

  useEffect(() => {
    if (!open) return;
    setErrors({});
    setForm({
      inventoryItem: workOrder?.inventory_item ?? '',
      supplierEmail: workOrder?.supplier_email ?? '',
      quantity: workOrder?.quantity ?? 1,
      orderDate: workOrder?.order_date ?? todayIso(),
      isUrgent: workOrder?.is_urgent ?? false,
      supplierProcessingDays: workOrder?.supplier_processing_days ?? 3,
      shippingDays: workOrder?.shipping_days ?? 3,
      inboundDays: workOrder?.inbound_days ?? 2,
    });
  }, [open, workOrder]);

  const setField = (key, value) => setForm((current) => ({ ...current, [key]: value }));

  const submit = async (e) => {
    e.preventDefault();
    const nextErrors = {};
    if (!form.inventoryItem) nextErrors.inventory_item = 'Produk wajib dipilih.';
    if (!String(form.supplierEmail || '').trim()) nextErrors.supplier_email = 'Email supplier wajib diisi.';
    else if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(form.supplierEmail.trim()))
      nextErrors.supplier_email = 'Masukkan alamat email supplier yang valid.';
    if (!form.orderDate) nextErrors.order_date = 'Tanggal pemesanan wajib diisi.';
    if (!Number.isInteger(Number(form.quantity)) || Number(form.quantity) < 1)
      nextErrors.quantity = 'Jumlah pesanan minimal 1.';
    if (!validDuration(form.supplierProcessingDays)) nextErrors.supplier_processing_days = 'Masukkan durasi 0 hari atau lebih.';
    if (!validDuration(form.shippingDays)) nextErrors.shipping_days = 'Masukkan durasi 0 hari atau lebih.';
    if (!validDuration(form.inboundDays)) nextErrors.inbound_days = 'Masukkan durasi 0 hari atau lebih.';
    if (!estimatedArrival) nextErrors.lead_time = 'Estimasi tanggal tiba tidak valid.';
    setErrors(nextErrors);
    if (Object.keys(nextErrors).length) return;

    const payload = {
      inventory_item: Number(form.inventoryItem),
      supplier_email: form.supplierEmail.trim(),
      quantity: Number(form.quantity),
      order_date: form.orderDate,
      is_urgent: Boolean(form.isUrgent),
      supplier_processing_days: Number(form.supplierProcessingDays),
      shipping_days: Number(form.shippingDays),
      inbound_days: Number(form.inboundDays),
      warehouse: workOrder ? workOrder.warehouse : warehouseId,
      due_date: estimatedArrival,
    };
    setSaving(true);
    try {
      if (workOrder) await api.patch(`/work-orders/${workOrder.id}/`, payload);
      else await api.post('/work-orders/', payload);
      toast.success(workOrder ? 'Request PO diperbarui.' : 'Request PO dikirim untuk persetujuan.');
      notifyChange();
      onClose(true);
    } catch (err) {
      setErrors(fieldErrors(err));
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  return (
    <Modal
      open={open}
      onClose={() => onClose(false)}
      size="lg"
      title={workOrder ? `Edit Request PO ${workOrder.wo_number}` : 'Create Request PO'}
      footer={(
        <>
          <button type="button" className="btn-outline" onClick={() => onClose(false)}>Batal</button>
          <button
            type="submit"
            form="wo-form"
            className="btn-primary"
            disabled={saving || !inventoryItems.length}
          >
            {saving && <Loader2 size={16} className="animate-spin" />} Simpan
          </button>
        </>
      )}
    >
      <form id="wo-form" onSubmit={submit} className="grid gap-4 sm:grid-cols-2">
        <FormSelect
          className="sm:col-span-2"
          label="Produk (SKU - nama)"
          required
          value={form.inventoryItem ?? ''}
          onChange={(e) => setField('inventoryItem', e.target.value)}
          options={productOptions}
          error={errors.inventory_item}
        />
        {!inventoryItems.length && (
          <p className="text-sm text-ink-muted sm:col-span-2">Belum ada produk Inventory di warehouse ini.</p>
        )}
        <FormInput
          className="sm:col-span-2"
          label="Email supplier"
          type="email"
          required
          placeholder="supplier@example.com"
          value={form.supplierEmail ?? ''}
          onChange={(e) => setField('supplierEmail', e.target.value)}
          error={errors.supplier_email}
        />
        {errors.lead_time && <p className="text-sm text-brand-600 sm:col-span-2">{errors.lead_time}</p>}
        <FormInput
          label="Tanggal pemesanan"
          type="date"
          required
          value={form.orderDate ?? ''}
          onChange={(e) => setField('orderDate', e.target.value)}
          error={errors.order_date}
        />
        <FormInput
          label="Jumlah pesanan"
          type="number"
          min="1"
          required
          value={form.quantity ?? 1}
          onChange={(e) => setField('quantity', e.target.value)}
          error={errors.quantity}
        />
        <label className="flex items-center gap-2 text-sm sm:col-span-2">
          <input
            type="checkbox"
            checked={Boolean(form.isUrgent)}
            onChange={(e) => setField('isUrgent', e.target.checked)}
            className="h-4 w-4 accent-brand-600"
          />
          Pesanan urgent
        </label>
        <FormInput
          label="Pemrosesan supplier (hari)"
          type="number"
          min="0"
          required
          value={form.supplierProcessingDays ?? 3}
          onChange={(e) => setField('supplierProcessingDays', e.target.value)}
          error={errors.supplier_processing_days}
        />
        <FormInput
          label="Pengiriman ke gudang (hari)"
          type="number"
          min="0"
          required
          value={form.shippingDays ?? 3}
          onChange={(e) => setField('shippingDays', e.target.value)}
          error={errors.shipping_days}
        />
        <FormInput
          label="Inbound (hari)"
          type="number"
          min="0"
          required
          value={form.inboundDays ?? 2}
          onChange={(e) => setField('inboundDays', e.target.value)}
          error={errors.inbound_days}
        />
        <div className="flex flex-col justify-center rounded-lg bg-page px-4 py-3 text-sm sm:col-span-2">
          <p className="font-medium">Total lead time: {leadTimeDays} hari</p>
          <p className="text-ink-muted">Termasuk 1 hari pemesanan ke supplier.</p>
          <p className="mt-1">Estimasi tiba: <span className="font-medium">{estimatedArrival ? fmtDate(estimatedArrival) : '-'}</span></p>
        </div>
      </form>
    </Modal>
  );
}
