import { useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { Link2, Loader2 } from 'lucide-react';
import { errMsg, getApiUrl } from '../api/client';
import ApiConfigPanel from '../components/ApiConfigPanel';
import Logo from '../components/Logo';
import { FormInput } from '../components/ui';
import { useAuth } from '../context/AuthContext';

export default function Login() {
  const { user, login } = useAuth();
  const navigate = useNavigate();
  const [form, setForm] = useState({ username: '', password: '' });
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [showApiConfig, setShowApiConfig] = useState(false);
  const [apiUrl, setApiUrlState] = useState(() => getApiUrl());

  if (user) return <Navigate to="/" replace />;

  const submit = async (e) => {
    e.preventDefault();
    if (!form.username || !form.password) {
      setError('Username dan password wajib diisi.');
      return;
    }
    setBusy(true);
    setError('');
    try {
      await login(form.username.trim(), form.password);
      navigate('/', { replace: true });
    } catch (err) {
      setError(err.response?.status === 401 ? 'Username atau password salah.' : errMsg(err));
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="flex min-h-screen items-center justify-center bg-page px-4 py-8">
      <div className="card w-full max-w-sm space-y-4 p-8">
        <form onSubmit={submit} className="space-y-4">
          <Logo className="mb-2" />
          <h1 className="text-center text-lg font-semibold">Sign in</h1>
          {error && <p className="rounded-lg bg-brand-50 px-3 py-2 text-sm text-brand-600">{error}</p>}
          <FormInput label="Username" autoFocus autoComplete="username" value={form.username} onChange={(e) => setForm({ ...form, username: e.target.value })} />
          <FormInput label="Password" type="password" autoComplete="current-password" value={form.password} onChange={(e) => setForm({ ...form, password: e.target.value })} />
          <button className="btn-primary w-full" disabled={busy}>
            {busy && <Loader2 size={16} className="animate-spin" />} Sign in
          </button>
          <p className="text-center text-xs text-ink-muted">Default login: admin / Admin123!</p>
        </form>

        <div className="border-t border-ink-line pt-3">
          <button
            type="button"
            onClick={() => setShowApiConfig((v) => !v)}
            className="flex w-full items-center justify-between text-xs font-medium text-ink-soft hover:text-ink"
          >
            <span className="flex items-center gap-1.5">
              <Link2 size={14} /> Link API: <code className="rounded bg-page px-1 py-0.5 text-[11px]">{apiUrl}</code>
            </span>
            <span className="text-brand-600">{showApiConfig ? 'Tutup' : 'Ubah'}</span>
          </button>

          {showApiConfig && (
            <div className="mt-3 rounded-lg border border-ink-line bg-page/50 p-3">
              <ApiConfigPanel compact onSaved={(saved) => setApiUrlState(saved)} />
            </div>
          )}
        </div>
      </div>
    </div>
  );
}
