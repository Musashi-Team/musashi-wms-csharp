import { useState } from 'react';
import { CheckCircle2, FileCode, Link2, Loader2, XCircle } from 'lucide-react';
import axios from 'axios';
import { getApiUrl } from '../api/client';

export default function ApiConfigPanel({ compact = false }) {
  const url = getApiUrl();
  const [status, setStatus] = useState(null); // { ok: bool, msg: string }
  const [testing, setTesting] = useState(false);

  const testConnection = async () => {
    const target = (url || '').trim().replace(/\/+$/, '');
    setTesting(true);
    setStatus(null);
    try {
      await axios.get(`${target}/schema/v1.json`, { timeout: 5000 });
      setStatus({ ok: true, msg: 'Koneksi ke API berhasil.' });
    } catch (err) {
      if (err.response) {
        setStatus({ ok: true, msg: `Server merespons (HTTP ${err.response.status}).` });
      } else {
        setStatus({ ok: false, msg: 'Tidak dapat terhubung ke server API.' });
      }
    } finally {
      setTesting(false);
    }
  };

  return (
    <div className={compact ? 'space-y-3' : 'max-w-xl space-y-4 p-5'}>
      {!compact && (
        <div>
          <h3 className="flex items-center gap-2 font-semibold">
            <Link2 size={18} className="text-brand-600" /> Konfigurasi Link API
          </h3>
          <p className="mt-1 text-sm text-ink-soft">
            URL Backend API diatur langsung di dalam kode aplikasi.
          </p>
        </div>
      )}

      <div>
        <label className="mb-1 block text-xs font-medium text-ink">Link API Aktif (Base URL)</label>
        <div className="flex items-center gap-2">
          <input
            type="text"
            readOnly
            value={url}
            className="input w-full bg-page font-mono text-sm text-ink-soft cursor-not-allowed"
          />
        </div>
        <p className="mt-2 flex items-center gap-1.5 text-xs text-ink-muted">
          <FileCode size={14} className="text-brand-600 shrink-0" />
          <span>
            Untuk mengubah URL ini, edit file: <code className="rounded bg-page px-1.5 py-0.5 font-semibold text-ink">frontend/src/config.js</code>
          </span>
        </p>
      </div>

      {status && (
        <div className={`flex items-center gap-2 rounded-lg px-3 py-2 text-xs ${status.ok ? 'bg-emerald-50 text-emerald-700' : 'bg-brand-50 text-brand-600'}`}>
          {status.ok ? <CheckCircle2 size={15} /> : <XCircle size={15} />}
          <span>{status.msg}</span>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-2 pt-1">
        <button type="button" onClick={testConnection} disabled={testing} className="btn-primary">
          {testing && <Loader2 size={14} className="animate-spin" />} Test Koneksi Backend
        </button>
      </div>
    </div>
  );
}
