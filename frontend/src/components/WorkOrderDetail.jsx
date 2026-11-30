import { useCallback, useEffect, useRef, useState } from 'react';
import { FileText, Loader2, Paperclip, Trash2, Upload } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import { can } from '../utils/permissions';
import { STATUS_OPTIONS } from './WorkOrderForm';
import { Modal, PriorityBadge, Spinner, StatusBadge } from './ui';

function formatLocalizedDate(value, lang, includeTime = false) {
  if (!value) return '-';
  const date = new Date(value.length === 10 ? `${value}T00:00:00` : value);
  if (Number.isNaN(date.getTime())) return '-';
  return date.toLocaleString(lang === 'id' ? 'id-ID' : 'en-GB', includeTime
    ? { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }
    : { day: '2-digit', month: 'short', year: 'numeric' });
}

function Row({ label, children }) {
  return (
    <div>
      <p className="text-[11px] uppercase tracking-wide text-ink-muted">{label}</p>
      <div className="mt-0.5 text-sm">{children || '-'}</div>
    </div>
  );
}

export default function WorkOrderDetail({ workOrderId, onClose }) {
  const { user } = useAuth();
  const { t, lang } = useLanguage();
  const toast = useToast();
  const fileRef = useRef(null);
  const [wo, setWo] = useState(null);
  const [logs, setLogs] = useState([]);
  const [notes, setNotes] = useState('');
  const [busy, setBusy] = useState(false);

  const load = useCallback(async () => {
    try {
      const [a, b] = await Promise.all([api.get(`/work-orders/${workOrderId}/`), api.get(`/work-orders/${workOrderId}/history/`)]);
      setWo(a.data);
      setNotes(a.data.notes || '');
      setLogs(b.data);
    } catch (e) {
      toast.error(errMsg(e));
      onClose();
    }
  }, [workOrderId]); // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    setWo(null);
    if (workOrderId) load();
  }, [workOrderId, load]);

  const canUpdate = wo && can(user, 'workOrderUpdate');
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

  const availableStatusOptions = STATUS_OPTIONS.filter(
    (opt) => wo?.status === 'pending_approval'
      ? opt.value === 'pending_approval'
      : opt.value !== 'approved'
  ).map((opt) => ({ ...opt, label: statusLabels[opt.value] || opt.label }));

  const patch = async (data, okMsg) => {
    setBusy(true);
    try {
      await api.patch(`/work-orders/${wo.id}/`, data);
      toast.success(okMsg);
      notifyChange();
      await load();
    } catch (e) {
      toast.error(errMsg(e));
    } finally {
      setBusy(false);
    }
  };

  const upload = async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    const fd = new FormData();
    fd.append('file', file);
    setBusy(true);
    try {
      await api.post(`/work-orders/${wo.id}/attachments/`, fd);
      toast.success(t('attachmentUploaded', 'Attachment uploaded.'));
      await load();
    } catch (err) {
      toast.error(errMsg(err));
    } finally {
      setBusy(false);
      e.target.value = '';
    }
  };

  const removeAtt = async (id) => {
    try {
      await api.delete(`/work-orders/${wo.id}/attachments/${id}/`);
      await load();
    } catch (err) {
      toast.error(errMsg(err));
    }
  };

  return (
    <Modal open={!!workOrderId} onClose={onClose} size="lg" title={wo ? `${wo.wo_number} - ${wo.title}` : t('requestPoTitle', 'Request PO')}>
      {!wo ? (
        <div className="flex justify-center py-10">
          <Spinner />
        </div>
      ) : (
        <div className="space-y-6">
          <div className="grid grid-cols-2 gap-4 sm:grid-cols-3">
            <Row label={t('status', 'Status')}><StatusBadge status={wo.status} label={statusLabels[wo.status]} /></Row>
            <Row label={t('priority', 'Priority')}><PriorityBadge priority={wo.priority} label={t(`priority${wo.priority[0].toUpperCase()}${wo.priority.slice(1)}`, wo.priority)} /></Row>
            <Row label={t('requestType', 'Request type')}><span className="capitalize">{t(wo.wo_type, wo.wo_type)}</span></Row>
            <Row label={t('quantity', 'Quantity')}>{wo.quantity}</Row>
            <Row label={t('product', 'Product')}>{wo.product_sku && `${wo.product_sku} - ${wo.product_name}`}</Row>
            <Row label={t('supplier', 'Supplier')}>{wo.supplier_email}</Row>
            <Row label={t('orderDate', 'Order date')}>{formatLocalizedDate(wo.order_date, lang)}</Row>
            <Row label={t('urgency', 'Urgency')}>{wo.is_urgent ? t('urgent', 'Urgent') : t('normal', 'Normal')}</Row>
            <Row label={t('supplierProcessingDays', 'Supplier processing (days)')}>{`${wo.supplier_processing_days} ${t('daysWord', 'days')}`}</Row>
            <Row label={t('shippingDays', 'Shipping to warehouse (days)')}>{`${wo.shipping_days} ${t('daysWord', 'days')}`}</Row>
            <Row label={t('inboundDays', 'Inbound processing (days)')}>{`${wo.inbound_days} ${t('daysWord', 'days')}`}</Row>
            <Row label={t('leadTimeLabel', 'Lead time')}>{`${wo.lead_time_days} ${t('daysWord', 'days')}`}</Row>
            <Row label={t('expectedArrivalDate', 'Estimated arrival')}>{formatLocalizedDate(wo.expected_arrival_date, lang)}</Row>
            <Row label={t('asset', 'Asset')}>{wo.asset_name && `${wo.asset_code} - ${wo.asset_name}`}</Row>
            <Row label={t('zone', 'Zone')}>{wo.zone_name}</Row>
            <Row label={t('dueDate', 'Due date')}>{formatLocalizedDate(wo.due_date, lang)}</Row>
            <Row label={t('assignedTo', 'Assigned to')}>{wo.assigned_to_name}</Row>
            <Row label={t('createdBy', 'Created by')}>{wo.created_by_name}</Row>
            <Row label={t('completedAt', 'Completed')}>{wo.completed_at ? formatLocalizedDate(wo.completed_at, lang, true) : null}</Row>
            <Row label={t('emailSentAt', 'Supplier email sent')}>{wo.supplier_email_sent_at ? formatLocalizedDate(wo.supplier_email_sent_at, lang, true) : null}</Row>
          </div>
          {wo.description && <Row label={t('description', 'Description')}>{wo.description}</Row>}

          {canUpdate && (
            <div className="rounded-lg bg-page p-4">
              <p className="mb-3 text-sm font-semibold">{t('updateRequestPo', 'Update Request PO')}</p>
              <div className="grid gap-3 sm:grid-cols-[180px_1fr]">
                <select className="input" value={wo.status} disabled={busy} onChange={(e) => patch({ status: e.target.value }, t('statusUpdated', 'Request PO status updated.'))}>
                  {availableStatusOptions.map((o) => (
                    <option key={o.value} value={o.value}>{o.label}</option>
                  ))}
                </select>
                <div className="flex gap-2">
                  <textarea className="input min-h-[40px] flex-1" placeholder={t('notesPlaceholder', 'Request PO notes...')} value={notes} onChange={(e) => setNotes(e.target.value)} />
                  <button className="btn-primary self-start" disabled={busy || notes === (wo.notes || '')} onClick={() => patch({ notes }, t('notesSaved', 'Notes saved.'))}>
                    {t('save', 'Save')}
                  </button>
                </div>
              </div>
            </div>
          )}
          {!canUpdate && wo.notes && <Row label={t('notes', 'Notes')}>{wo.notes}</Row>}

          <div>
            <div className="mb-2 flex items-center justify-between">
              <p className="flex items-center gap-2 text-sm font-semibold"><Paperclip size={16} /> {t('documentation', 'Attachments')}</p>
              {canUpdate && (
                <>
                  <input ref={fileRef} type="file" className="hidden" onChange={upload} />
                  <button className="btn-outline !py-1.5" disabled={busy} onClick={() => fileRef.current?.click()}>
                    {busy ? <Loader2 size={14} className="animate-spin" /> : <Upload size={14} />} {t('upload', 'Upload')}
                  </button>
                </>
              )}
            </div>
            {wo.attachments.length === 0 ? (
              <p className="text-sm text-ink-muted">{t('noAttachments', 'No attachments yet.')}</p>
            ) : (
              <ul className="divide-y divide-ink-line rounded-lg border border-ink-line">
                {wo.attachments.map((a) => (
                  <li key={a.id} className="flex items-center gap-3 px-3 py-2 text-sm">
                    <FileText size={16} className="text-ink-muted" />
                    <a href={a.file} target="_blank" rel="noreferrer" className="flex-1 truncate text-brand-600 hover:underline">
                      {decodeURIComponent(a.file.split('/').pop())}
                    </a>
                    <span className="hidden text-xs text-ink-muted sm:block">{fmtDateTime(a.created_at)}</span>
                    {canUpdate && (
                      <button onClick={() => removeAtt(a.id)} className="text-ink-muted hover:text-brand-600" aria-label={t('deleteAttachment', 'Delete attachment')}>
                        <Trash2 size={15} />
                      </button>
                    )}
                  </li>
                ))}
              </ul>
            )}
          </div>

          <div>
            <p className="mb-2 text-sm font-semibold">{t('history', 'History')}</p>
            <ul className="space-y-2 border-l-2 border-ink-line pl-4">
              {logs.map((l) => (
                <li key={l.id} className="text-sm">
                  <p>{l.detail || l.action}</p>
                  <p className="text-xs text-ink-muted">{l.user_name || t('system', 'System')} - {formatLocalizedDate(l.created_at, lang, true)}</p>
                </li>
              ))}
            </ul>
          </div>
        </div>
      )}
    </Modal>
  );
}