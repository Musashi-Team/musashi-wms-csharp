import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';
import api from '../api/client';
import { useFacility } from './FacilityContext';

const RULES_KEY = 'musashi_stock_rules_v1';
const INBOUND_KEY = 'musashi_inbound_logs_v1';
const META_KEY = 'musashi_stock_rule_meta_v1';

const StockRulesContext = createContext(null);

export function StockRulesProvider({ children }) {
  const { warehouseId } = useFacility();
  const [rulesById, setRulesById] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(RULES_KEY) || '{}');
    } catch {
      return {};
    }
  });
  const [inboundLogs, setInboundLogs] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(INBOUND_KEY) || '{}');
    } catch {
      return {};
    }
  });
  const [meta, setMeta] = useState(() => {
    try {
      return JSON.parse(localStorage.getItem(META_KEY) || '{}');
    } catch {
      return {};
    }
  });

  const syncFromStorage = useCallback(() => {
    try {
      setRulesById(JSON.parse(localStorage.getItem(RULES_KEY) || '{}'));
      setInboundLogs(JSON.parse(localStorage.getItem(INBOUND_KEY) || '{}'));
      setMeta(JSON.parse(localStorage.getItem(META_KEY) || '{}'));
    } catch {
      /* abaikan error parse */
    }
  }, []);

  useEffect(() => {
    window.addEventListener('storage', syncFromStorage);
    window.addEventListener('wms:data-changed', syncFromStorage);
    return () => {
      window.removeEventListener('storage', syncFromStorage);
      window.removeEventListener('wms:data-changed', syncFromStorage);
    };
  }, [syncFromStorage]);

  useEffect(() => {
    let active = true;
    (async () => {
      try {
        const { data } = await api.get('/stock-rules/', {
          params: { page_size: 500, ...(warehouseId ? { warehouse: warehouseId } : {}) },
        });
        const list = Array.isArray(data) ? data : data?.results;
        if (!active || !Array.isArray(list) || list.length === 0) return;
        const mapped = {};
        for (const row of list) {
          const id = row.id;
          if (id === undefined || id === null) continue;
          mapped[String(id)] = {
            enabled: row.stock_rule_enabled ?? true,
            min: row.min_stock ?? 0,
            normal: row.normal_stock ?? 0,
            max: row.max_stock ?? 0,
            reorderLevel: row.reorder_level ?? 0,
            reorderQuantity: row.reorder_quantity ?? 0,
            leadTimeDays: row.lead_time_days ?? row.lead_time ?? undefined,
          };
        }
        setRulesById((prev) => {
          const next = { ...prev, ...mapped };
          localStorage.setItem(RULES_KEY, JSON.stringify(next));
          return next;
        });
      } catch {
        // Fallback ke localStorage
      }
    })();
    return () => {
      active = false;
    };
  }, [warehouseId]);

  const recordInbound = useCallback((itemId, qty, receivedAt = new Date().toISOString()) => {
    if (!itemId || Number(qty) <= 0) return;
    setInboundLogs((prev) => {
      const key = String(itemId);
      const existing = Array.isArray(prev[key]) ? prev[key] : [];
      const next = {
        ...prev,
        [key]: [...existing, { qty: Number(qty), arrivedAt: receivedAt }],
      };
      localStorage.setItem(INBOUND_KEY, JSON.stringify(next));
      return next;
    });
  }, []);

  const updateMeta = useCallback((patch) => {
    setMeta((prev) => {
      const next = { ...prev, ...patch };
      localStorage.setItem(META_KEY, JSON.stringify(next));
      return next;
    });
  }, []);

  const getEffectiveRule = useCallback(
    (item) => {
      const saved = rulesById[String(item.id)];
      return {
        enabled: saved?.enabled ?? true,
        min: Number(saved?.min ?? item.min_stock ?? 0),
        normal: Number(saved?.normal ?? item.normal_stock ?? 0),
        max: Number(saved?.max ?? item.max_stock ?? 0),
        reorderLevel: Number(saved?.reorderLevel ?? item.reorder_level ?? 0),
        reorderQuantity: Number(saved?.reorderQuantity ?? item.reorder_quantity ?? 0),
        leadTimeDays: saved?.leadTimeDays ?? item.lead_time_days ?? item.lead_time ?? null,
      };
    },
    [rulesById]
  );

  const value = useMemo(
    () => ({
      rulesById,
      inboundLogs,
      meta,
      recordInbound,
      updateMeta,
      getEffectiveRule,
      refreshRules: syncFromStorage,
    }),
    [rulesById, inboundLogs, meta, recordInbound, updateMeta, getEffectiveRule, syncFromStorage]
  );

  return <StockRulesContext.Provider value={value}>{children}</StockRulesContext.Provider>;
}

export function useStockRules() {
  const ctx = useContext(StockRulesContext);
  if (!ctx) throw new Error('useStockRules must be used inside StockRulesProvider');
  return ctx;
}