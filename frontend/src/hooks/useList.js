import { useCallback, useEffect, useState } from 'react';
import api, { errMsg } from '../api/client';
import { cleanParams } from '../utils/format';

function extractListPayload(data) {
  if (Array.isArray(data)) {
    return { results: data, count: data.length };
  }
  if (data && typeof data === 'object') {
    const list = Array.isArray(data.results)
      ? data.results
      : Array.isArray(data.data)
      ? data.data
      : Array.isArray(data.items)
      ? data.items
      : [];
    const total = typeof data.count === 'number'
      ? data.count
      : typeof data.total === 'number'
      ? data.total
      : list.length;
    return { results: list, count: total };
  }
  return { results: [], count: 0 };
}

/**
 * Mengambil data list (DRF paginated / array / { data } / { items }) dan
 * otomatis refetch ketika params berubah atau ketika ada event 'wms:data-changed'.
 */
export default function useList(endpoint, params = {}, enabled = true) {
  const [state, setState] = useState({ results: [], count: 0, loading: Boolean(enabled && endpoint), error: null });
  const key = JSON.stringify(cleanParams(params));

  const load = useCallback(async () => {
    if (!enabled || !endpoint) {
      setState((s) => ({ ...s, loading: false }));
      return;
    }
    setState((s) => ({ ...s, loading: true, error: null }));
    try {
      const { data } = await api.get(endpoint, { params: JSON.parse(key) });
      const { results, count } = extractListPayload(data);
      setState({ results, count, loading: false, error: null });
    } catch (e) {
      setState((s) => ({ ...s, loading: false, error: errMsg(e) }));
    }
  }, [endpoint, key, enabled]);

  useEffect(() => {
    load();
  }, [load]);

  useEffect(() => {
    window.addEventListener('wms:data-changed', load);
    return () => window.removeEventListener('wms:data-changed', load);
  }, [load]);

  return { ...state, reload: load };
}