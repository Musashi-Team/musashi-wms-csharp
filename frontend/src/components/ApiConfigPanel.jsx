import { useState } from 'react';
import { CheckCircle2, Link2, Loader2, RotateCcw, XCircle } from 'lucide-react';
import axios from 'axios';
import { getApiUrl, getDefaultApiUrl, resetApiUrl, setApiUrl } from '../api/client';
import { FormInput } from './ui';

export default function ApiConfigPanel({ onSaved, compact = false }) {
  const [url, setUrl] = useState(() => getApiUrl());
  const [status, setStatus] = useState(null); // { ok: bool, msg: string }
  const [testing, setTesting] = useState(false);

  const testConnection = async () => {
    const target = (url || '').trim().replace(/\/+$/, '') || getDefaultApiUrl();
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

  const handleSave = (e) => {
    e.preventDefault();
    const saved = setApiUrl(url);
    setUrl(saved);
    setStatus({ ok: true, msg: `Link API disimpan: ${saved}` });
    onSaved?.(saved);
  };

  const handleReset = () => {
    const def = resetApiUrl();
    setUrl(def);
    setStatus({ ok: true, msg: `Dikembalikan ke default: ${def}` });
    onSaved?.(def);
  };

  return (
    <form onSubmit={handleSave} className={compact ? 'space-y-3' : 'max-w-xl space-y-4 p-5'}>
      {!compact && (
        <div>
          <h3 className="flex items-center gap-2 font-semibold">
            <Link2 size={18} className="text-brand-600" /> Konfigurasi Link API
          </h3>
          <p className="mt-1 text-sm text-ink-soft">
            Masukkan base URL backend API (contoh: <code className="rounded bg-page px-1.5 py-0.5 text-xs">http://127.0.0.1:8000/api</code> atau <code className="rounded bg-page px-1.5 py-0.5 text-xs">/api</code>).
          </p>
        </div>
      )}

      <FormInput
        label="Link API (Base URL)"
        value={url}
        onChange={(e) => setUrl(e.target.value)}
        placeholder="http://127.0.0.1:8000/api"
        hint={`Default: ${getDefaultApiUrl()}`}
      />

      {status && (
        <div className={`flex items-center gap-2 rounded-lg px-3 py-2 text-xs ${status.ok ? 'bg-emerald-50 text-emerald-700' : 'bg-brand-50 text-brand-600'}`}>
          {status.ok ? <CheckCircle2 size={15} /> : <XCircle size={15} />}
          <span>{status.msg}</span>
        </div>
      )}

      <div className="flex flex-wrap items-center gap-2">
        <button type="submit" className="btn-primary">Simpan Link API</button>
        <button type="button" onClick={testConnection} disabled={testing} className="btn-outline">
          {testing && <Loader2 size={14} className="animate-spin" />} Test Koneksi
        </button>
        <button type="button" onClick={handleReset} className="btn-outline" title="Reset ke default">
          <RotateCcw size={14} /> Reset
        </button>
      </div>
    </form>
  );
}
