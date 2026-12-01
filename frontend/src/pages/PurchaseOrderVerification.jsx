import { useCallback, useEffect, useState } from 'react';
import { useParams } from 'react-router-dom';
import { CheckCircle2, FileCheck2, Loader2, ShieldAlert } from 'lucide-react';
import api, { errMsg } from '../api/client';
import { useLanguage } from '../context/LanguageContext';

export default function PurchaseOrderVerification() {
  const { token } = useParams();
  const { t, lang } = useLanguage();
  const [verification, setVerification] = useState(null);
  const [loading, setLoading] = useState(true);
  const [uploading, setUploading] = useState(false);
  const [error, setError] = useState('');
  const [file, setFile] = useState(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError('');
    try {
      const { data } = await api.get(`/purchase-orders/verify/${encodeURIComponent(token)}/`);
      setVerification(data);
    } catch (requestError) {
      setError(errMsg(requestError));
    } finally {
      setLoading(false);
    }
  }, [token]);

  useEffect(() => { load(); }, [load]);

  const verifyFile = async (event) => {
    event.preventDefault();
    if (!file) return;
    setUploading(true);
    try {
      const form = new FormData();
      form.append('document', file);
      const { data } = await api.post(
        `/purchase-orders/verify/${encodeURIComponent(token)}/document/`,
        form
      );
      setVerification(data);
    } catch (requestError) {
      setError(errMsg(requestError));
    } finally {
      setUploading(false);
    }
  };

  const verified = verification?.document_integrity_verified === true;
  const uploadedMatches = verification?.supplied_document_status === 'verified';

  return (
    <main className="min-h-screen bg-page px-4 py-10 text-ink dark:bg-slate-950 dark:text-slate-100">
      <section className="mx-auto max-w-2xl rounded-xl border border-ink-line bg-white p-6 shadow-sm dark:border-slate-800 dark:bg-slate-900">
        <div className="flex items-center gap-3">
          {verified ? <CheckCircle2 className="text-green-600" size={30} /> : <ShieldAlert className="text-amber-600" size={30} />}
          <div>
            <p className="text-xs font-semibold uppercase tracking-wide text-ink-muted">Musashi Warehouse Management</p>
            <h1 className="text-2xl font-bold">{t('purchaseOrderVerificationTitle')}</h1>
          </div>
        </div>

        {loading && <div className="mt-8 flex items-center gap-2 text-sm"><Loader2 size={16} className="animate-spin" /> {t('verifyingDocument')}</div>}
        {!loading && error && <p role="alert" className="mt-6 rounded-lg bg-red-50 p-4 text-sm text-red-700 dark:bg-red-950/40 dark:text-red-300">{error}</p>}
        {!loading && verification && (
          <div className="mt-6 space-y-5">
            <dl className="grid gap-3 rounded-lg bg-page p-4 text-sm dark:bg-slate-800 sm:grid-cols-2">
              <div><dt className="text-ink-muted">{t('documentType')}</dt><dd className="font-medium">{verification.document_type}</dd></div>
              <div><dt className="text-ink-muted">PO Number</dt><dd className="font-medium">{verification.request_number}</dd></div>
              <div><dt className="text-ink-muted">{t('supplierName')}</dt><dd className="font-medium">{verification.supplier_name}</dd></div>
              <div><dt className="text-ink-muted">{t('approvedBy')}</dt><dd className="font-medium">{verification.approved_by || t('notAvailable')}</dd></div>
              <div><dt className="text-ink-muted">{t('approvalDate')}</dt><dd className="font-medium">{verification.approval_date ? new Date(verification.approval_date).toLocaleString(lang === 'id' ? 'id-ID' : 'en-US') : t('notAvailable')}</dd></div>
              <div><dt className="text-ink-muted">{t('approvalStatus')}</dt><dd className="font-medium">{verification.approval_status}</dd></div>
            </dl>

            <div className={`flex items-center gap-2 rounded-lg p-4 text-sm font-semibold ${verified ? 'bg-green-50 text-green-800 dark:bg-green-950/40 dark:text-green-300' : 'bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-300'}`}>
              {verified ? <CheckCircle2 size={18} /> : <ShieldAlert size={18} />}
              {t('documentIntegrity')}: {verified ? t('verified') : t('notVerified')}
            </div>

            {verified && (
              <form onSubmit={verifyFile} className="space-y-3 border-t border-ink-line pt-5 dark:border-slate-800">
                <div>
                  <h2 className="font-semibold">{t('checkPdfCopy')}</h2>
                  <p className="text-sm text-ink-muted">{t('uploadPdfChecksumHelp')}</p>
                </div>
                <input type="file" accept="application/pdf,.pdf" onChange={(event) => setFile(event.target.files?.[0] || null)} />
                <button className="btn-primary" type="submit" disabled={!file || uploading}>
                  {uploading ? <Loader2 size={16} className="animate-spin" /> : <FileCheck2 size={16} />}
                  {t('verifyUploadedPdf')}
                </button>
                {verification.supplied_document_status && (
                  <p className={`text-sm font-medium ${uploadedMatches ? 'text-green-700 dark:text-green-300' : 'text-red-700 dark:text-red-300'}`}>
                    Uploaded document: {uploadedMatches ? t('uploadedPdfMatches') : t('uploadedPdfMismatch')}
                  </p>
                )}
              </form>
            )}
          </div>
        )}
      </section>
    </main>
  );
}
