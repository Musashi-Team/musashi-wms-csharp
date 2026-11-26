import axios from 'axios';

const DEFAULT_API = import.meta.env.VITE_API_URL || '/api';
const API_KEY = 'wms_api_url';

export const getDefaultApiUrl = () => DEFAULT_API;
export const getApiUrl = () => localStorage.getItem(API_KEY) || DEFAULT_API;
export const setApiUrl = (url) => {
  const clean = (url || '').trim().replace(/\/+$/, '');
  if (clean) {
    localStorage.setItem(API_KEY, clean);
    api.defaults.baseURL = clean;
  } else {
    localStorage.removeItem(API_KEY);
    api.defaults.baseURL = DEFAULT_API;
  }
  return api.defaults.baseURL;
};
export const resetApiUrl = () => setApiUrl('');

// Keamanan token:
// - access token disimpan di MEMORI saja (hilang saat tab ditutup, tidak bisa dibaca script lain dari storage)
// - refresh token di sessionStorage (hilang saat tab ditutup) dan diputar (rotate) di setiap refresh.
// Untuk production, opsi yang lebih kuat adalah refresh token di httpOnly cookie.
let accessToken = null;
const REFRESH_KEY = 'wms_refresh';

export const setAccessToken = (t) => {
  accessToken = t;
};
export const getRefresh = () => sessionStorage.getItem(REFRESH_KEY);
export const setRefresh = (t) => (t ? sessionStorage.setItem(REFRESH_KEY, t) : sessionStorage.removeItem(REFRESH_KEY));
export const clearAuth = () => {
  accessToken = null;
  setRefresh(null);
};

const api = axios.create({ baseURL: getApiUrl() });

api.interceptors.request.use((cfg) => {
  if (accessToken) cfg.headers.Authorization = `Bearer ${accessToken}`;
  return cfg;
});

let refreshing = null;
export function refreshAccess() {
  const refresh = getRefresh();
  if (!refresh) return Promise.reject(new Error('no refresh token'));
  if (!refreshing) {
    refreshing = axios
      .post(`${api.defaults.baseURL}/auth/refresh/`, { refresh })
      .then((r) => {
        accessToken = r.data.access;
        if (r.data.refresh) setRefresh(r.data.refresh);
        return r.data.access;
      })
      .finally(() => {
        refreshing = null;
      });
  }
  return refreshing;
}

api.interceptors.response.use(
  (r) => r,
  async (err) => {
    const original = err.config;
    const url = original?.url || '';
    if (err.response?.status === 401 && !original._retry && !url.includes('/auth/login') && !url.includes('/auth/refresh')) {
      original._retry = true;
      try {
        const token = await refreshAccess();
        original.headers.Authorization = `Bearer ${token}`;
        return api(original);
      } catch {
        clearAuth();
        window.dispatchEvent(new Event('wms:logout'));
      }
    }
    return Promise.reject(err);
  }
);

/** Ubah error DRF menjadi teks yang mudah dibaca. */
export function errMsg(err) {
  const data = err?.response?.data;
  if (!data) return err?.message || 'Terjadi kesalahan jaringan.';
  if (typeof data === 'string') return 'Terjadi kesalahan pada server.';
  if (data.detail) return data.detail;
  return Object.entries(data)
    .map(([k, v]) => `${k === 'non_field_errors' ? '' : k + ': '}${Array.isArray(v) ? v.join(' ') : typeof v === 'object' ? JSON.stringify(v) : v}`)
    .join(' | ');
}

/** Ambil error per-field dari respons validasi DRF: { field: 'pesan' } */
export function fieldErrors(err) {
  const data = err?.response?.data;
  if (!data || typeof data !== 'object') return {};
  return Object.fromEntries(
    Object.entries(data).map(([k, v]) => [k, Array.isArray(v) ? v.join(' ') : typeof v === 'string' ? v : ''])
  );
}

/** Beritahu halaman lain (dashboard, sidebar) bahwa data berubah. */
export const notifyChange = () => window.dispatchEvent(new Event('wms:data-changed'));

export default api;
