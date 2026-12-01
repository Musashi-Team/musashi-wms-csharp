import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Activity, ArrowDownCircle, ArrowRight, CalendarDays, ClipboardList, Clock, Hourglass, Package, Timer } from 'lucide-react';
import api, { errMsg } from '../api/client';
import { ActivityChart, AssetHealthChart, HEALTH_COLORS } from '../components/Charts';
import SummaryCard from '../components/SummaryCard';
import { Modal, Pagination, Spinner } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import { can } from '../utils/permissions';
import { pct } from '../utils/format';

const INBOUND_KEY = 'musashi_inbound_logs_v1';
function readStorageJson(key, fallback) {
  try {
    const raw = localStorage.getItem(key);
    return raw ? JSON.parse(raw) : fallback;
  } catch {
    return fallback;
  }
}

function formatAgingDuration(arrivedAtIso, nowMs, t) {
  if (!arrivedAtIso) return t('noInboundLog', 'No inbound record');
  const startMs = new Date(arrivedAtIso).getTime();
  if (Number.isNaN(startMs)) return t('invalidDate', 'Invalid date');
  const diffMs = Math.max(0, nowMs - startMs);
  const totalHours = Math.floor(diffMs / (1000 * 60 * 60));
  const days = Math.floor(totalHours / 24);
  const hours = totalHours % 24;
  const dayLabel = t('daysShort', 'd');
  const hourLabel = t('hoursShort', 'h');
  return days > 0 ? `${days} ${dayLabel} ${hours} ${hourLabel}` : `${hours} ${hourLabel}`;
}

function formatArrivalDateTime(arrivedAtIso, lang) {
  if (!arrivedAtIso) return '-';
  const d = new Date(arrivedAtIso);
  if (Number.isNaN(d.getTime())) return '-';
  return d.toLocaleString(lang === 'id' ? 'id-ID' : 'en-US', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

export default function Dashboard() {
  const { user } = useAuth();
  const { warehouseId } = useFacility();
  const { t, lang } = useLanguage();
  const toast = useToast();
  const toastRef = useRef(toast);
  toastRef.current = toast;

  const lastErrorAtRef = useRef({ key: '', time: 0 });
  const notifyOnce = useCallback((key, msg) => {
    const now = Date.now();
    if (lastErrorAtRef.current.key === key && now - lastErrorAtRef.current.time < 4000) return;
    lastErrorAtRef.current = { key, time: now };
    toastRef.current.error(msg);
  }, []);

  const [stats, setStats] = useState(null);
  const [items, setItems] = useState([]);
  const [movements, setMovements] = useState([]);
  const [stockRequestActivity, setStockRequestActivity] = useState([]);
  const [period, setPeriod] = useState('weekly');
  const [loading, setLoading] = useState(true);
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [inboundLogs, setInboundLogs] = useState(() => readStorageJson(INBOUND_KEY, {}));
  const [selectedDetail, setSelectedDetail] = useState('');
  const [detailPage, setDetailPage] = useState(1);

  const PERIODS = [
    { value: 'weekly', label: t('weekly', 'Weekly') },
    { value: 'monthly', label: t('monthly', 'Monthly') },
    { value: 'yearly', label: t('yearly', 'Yearly') },
  ];
  const PERIOD_NOTE = {
    weekly: t('last7Days', 'Last 7 days'),
    monthly: t('last30Days', 'Last 30 days'),
    yearly: new Date().getFullYear(),
  };
  useEffect(() => {
    const syncLocal = () => {
      setInboundLogs(readStorageJson(INBOUND_KEY, {}));
    };
    window.addEventListener('storage', syncLocal);
    window.addEventListener('wms:data-changed', syncLocal);
    const timer = setInterval(() => setNowMs(Date.now()), 60000);
    return () => {
      window.removeEventListener('storage', syncLocal);
      window.removeEventListener('wms:data-changed', syncLocal);
      clearInterval(timer);
    };
  }, []);

  const loadStats = useCallback(async () => {
    try {
      const { data } = await api.get('/dashboard/stats/', { params: warehouseId ? { warehouse: warehouseId } : undefined });
      setStats(data || null);
    } catch (e) {
      notifyOnce('stats', errMsg(e));
    } finally {
      setLoading(false);
    }
  }, [warehouseId, notifyOnce]);

  const loadInventoryContext = useCallback(async () => {
    try {
      const [itemsRes, movesRes] = await Promise.allSettled([
        api.get('/inventory/items/', { params: { ...(warehouseId ? { warehouse: warehouseId } : {}), page_size: 500 } }),
        api.get('/inventory/movements/', { params: { ...(warehouseId ? { warehouse: warehouseId } : {}), page_size: 500 } }),
      ]);
      if (itemsRes.status === 'fulfilled') {
        const d = itemsRes.value?.data;
        setItems(Array.isArray(d) ? d : Array.isArray(d?.results) ? d.results : []);
      }
      if (movesRes.status === 'fulfilled') {
        const d = movesRes.value?.data;
        setMovements(Array.isArray(d) ? d : Array.isArray(d?.results) ? d.results : []);
      }
    } catch {
      /* abaikan error tambahan */
    }
  }, [warehouseId]);

  const loadActivity = useCallback(async () => {
    try {
      const { data } = await api.get('/stock-requests/');
      const requests = (Array.isArray(data) ? data : []).filter((request) =>
        !warehouseId || String(request.warehouse) === String(warehouseId)
      );
      const now = new Date();
      const range = period === 'weekly' ? 7 : period === 'monthly' ? 30 : 12;
      const buckets = [];
      if (period === 'yearly') {
        for (let month = 0; month < 12; month += 1) {
          const date = new Date(now.getFullYear(), month, 1);
          buckets.push({
            key: `${date.getFullYear()}-${date.getMonth()}`,
            label: date.toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-US', { month: 'short' }),
            submitted: 0,
            completed: 0,
          });
        }
      } else {
        const start = new Date(now.getFullYear(), now.getMonth(), now.getDate() - range + 1);
        for (let day = 0; day < range; day += 1) {
          const date = new Date(start.getFullYear(), start.getMonth(), start.getDate() + day);
          const key = `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}`;
          buckets.push({
            key,
            label: period === 'weekly'
              ? date.toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-US', { weekday: 'short' })
              : date.toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-US', { day: '2-digit', month: 'short' }),
            submitted: 0,
            completed: 0,
          });
        }
      }

      const keyFor = (value) => {
        if (!value) return null;
        const date = new Date(value);
        if (Number.isNaN(date.getTime())) return null;
        return period === 'yearly'
          ? `${date.getFullYear()}-${date.getMonth()}`
          : `${date.getFullYear()}-${date.getMonth()}-${date.getDate()}`;
      };
      for (const request of requests) {
        const submitted = buckets.find((bucket) => bucket.key === keyFor(request.created_at));
        if (submitted) submitted.submitted += 1;
        const completed = buckets.find((bucket) => bucket.key === keyFor(request.completed_at));
        if (completed) completed.completed += 1;
      }
      setStockRequestActivity(buckets);
    } catch (e) {
      notifyOnce('activity', errMsg(e));
    }
  }, [warehouseId, period, lang, notifyOnce]);

  useEffect(() => {
    loadStats();
    loadInventoryContext();
  }, [loadStats, loadInventoryContext]);

  useEffect(() => {
    loadActivity();
  }, [loadActivity]);

  useEffect(() => {
    const onChanged = () => {
      loadStats();
      loadInventoryContext();
      loadActivity();
    };
    window.addEventListener('wms:data-changed', onChanged);
    return () => window.removeEventListener('wms:data-changed', onChanged);
  }, [loadStats, loadInventoryContext, loadActivity]);

  const computedStock = useMemo(() => {
    if (!items.length) {
      return {
        belowMin: stats?.inventory?.below_min ?? 0,
        aboveMax: stats?.inventory?.above_max ?? 0,
        reorderAlerts: stats?.inventory?.reorder_alerts ?? 0,
        reorderQty: stats?.inventory?.reorder_quantity ?? 0,
        reduceMaterialQty: 0,
        reduceMaterialCount: 0,
        avgLeadTimeDays: null,
        oldestAgingText: t('noData', 'No data'),
        oldestArrivalLabel: '-',
      };
    }

    let belowMin = 0;
    let aboveMax = 0;
    let reorderAlerts = 0;
    let reorderQty = 0;
    let reduceMaterialQty = 0;
    let reduceMaterialCount = 0;

    const leadTimes = [];
    let oldestArrivalMs = null;
    let oldestArrivalIso = null;

    for (const item of items) {
      if (!item || item.id === undefined) continue;
      const rule = {
        enabled: item.stock_rule_enabled !== false,
        min: Number(item.min_stock ?? 0),
        normal: Number(item.normal_stock ?? 0),
        max: Number(item.max_stock ?? 0),
        reorderLevel: Number(item.reorder_level ?? 0),
        reorderQuantity: Number(item.reorder_quantity ?? 0),
        leadTimeDays: item.lead_time_days ?? item.lead_time ?? null,
      };
      const qty = Number(item.quantity ?? 0);

      const localLogs = Array.isArray(inboundLogs[String(item.id)]) ? inboundLogs[String(item.id)] : [];
      const moveInLogs = movements
        .filter((m) => String(m?.item) === String(item.id) && (m?.movement_type === 'in' || Number(m?.change) > 0))
        .map((m) => m?.created_at || m?.timestamp)
        .filter(Boolean);

      const candidateDates = [
        ...localLogs.map((l) => l?.arrivedAt),
        ...moveInLogs,
        item.last_in_at || item.received_at || item.created_at,
      ].filter(Boolean);

      for (const dt of candidateDates) {
        const ms = new Date(dt).getTime();
        if (!Number.isNaN(ms) && (oldestArrivalMs === null || ms < oldestArrivalMs)) {
          oldestArrivalMs = ms;
          oldestArrivalIso = dt;
        }
      }

      if (typeof rule.leadTimeDays === 'number' && !Number.isNaN(rule.leadTimeDays) && rule.leadTimeDays > 0) {
        leadTimes.push(rule.leadTimeDays);
      }

      if (!rule.enabled) continue;

      if (rule.min > 0 && qty <= rule.min) {
        belowMin += 1;
      }
      if (rule.max > 0 && qty > rule.max) {
        aboveMax += 1;
        reduceMaterialQty += qty - rule.max;
        reduceMaterialCount += 1;
      }
      if (rule.reorderLevel > 0 && qty <= rule.reorderLevel) {
        reorderAlerts += 1;
        reorderQty += rule.reorderQuantity > 0
          ? rule.reorderQuantity
          : Math.max(0, rule.normal - qty);
      }
    }

    if (!leadTimes.length) {
      const outMoves = movements.filter((m) => m?.movement_type === 'out' || Number(m?.change) < 0);
      if (outMoves.length > 0) leadTimes.push(3);
    }

    const avgLeadTimeDays = leadTimes.length
      ? (leadTimes.reduce((a, b) => a + b, 0) / leadTimes.length).toFixed(1)
      : null;

    return {
      belowMin,
      aboveMax,
      reorderAlerts,
      reorderQty,
      reduceMaterialQty,
      reduceMaterialCount,
      avgLeadTimeDays,
      oldestAgingText: formatAgingDuration(oldestArrivalIso, nowMs, t),
      oldestArrivalLabel: formatArrivalDateTime(oldestArrivalIso, lang),
    };
  }, [items, movements, inboundLogs, stats, nowMs, lang, t]);

  const detailRows = useMemo(() => {
    const itemById = new Map(items.map((item) => [String(item.id), item]));
    const byStockRule = (predicate, detail) => items.filter((item) => {
      if (!item || item.stock_rule_enabled === false) return false;
      return predicate(item);
    }).map((item) => ({
      id: item.id,
      sku: item.sku,
      name: item.name,
      category: item.category,
      quantity: item.quantity,
      unit: item.unit,
      detail: detail(item),
    }));

    if (selectedDetail === 'min') {
      return byStockRule((item) => Number(item.min_stock) > 0 && Number(item.quantity) <= Number(item.min_stock),
        (item) => `Min ${item.min_stock}`);
    }
    if (selectedDetail === 'max' || selectedDetail === 'excess') {
      return byStockRule((item) => Number(item.max_stock) > 0 && Number(item.quantity) > Number(item.max_stock),
        (item) => `Maks ${item.max_stock} · kelebihan ${Number(item.quantity) - Number(item.max_stock)}`);
    }
    if (selectedDetail === 'reorder') {
      return byStockRule((item) => Number(item.reorder_level) > 0
        && Number(item.quantity) <= Number(item.reorder_level), (item) =>
        `${t('reorderLevelTitle')}: ${item.reorder_level} · ${t('reorderNeeded')}`);
    }
    if (selectedDetail === 'reorder_qty') {
      return byStockRule((item) => Number(item.reorder_level) > 0
        && Number(item.quantity) <= Number(item.reorder_level), (item) => {
        const reorderQuantity = Number(item.reorder_quantity) > 0
          ? Number(item.reorder_quantity)
          : Math.max(0, Number(item.normal_stock) - Number(item.quantity));
        return `${t('reorderQtyTitle')}: ${reorderQuantity} · ${t('reorderNeeded')}`;
      });
    }
    if (selectedDetail === 'lead_time') {
      const configured = items.filter((item) => Number(item.lead_time_days ?? item.lead_time) > 0);
      if (configured.length > 0) {
        return configured.map((item) => ({
          id: item.id, sku: item.sku, name: item.name, category: item.category,
          quantity: item.quantity, unit: item.unit,
          detail: `${item.lead_time_days ?? item.lead_time} ${t('daysWord', 'days')}`,
        }));
      }
      return movements.filter((movement) => movement.movement_type === 'out' || Number(movement.change) < 0)
        .map((movement) => {
          const item = itemById.get(String(movement.item));
          return {
            id: `out-${movement.id}`, sku: item?.sku || movement.item_sku,
            name: item?.name || movement.item_name, category: item?.category || '-',
            quantity: item?.quantity ?? '-', unit: item?.unit || '',
            detail: 'Estimasi 3 hari berdasarkan aktivitas stok keluar',
          };
        });
    }
    if (selectedDetail === 'oldest') {
      const records = [];
      for (const movement of movements) {
        if (!(movement.movement_type === 'in' || Number(movement.change) > 0)) continue;
        const item = itemById.get(String(movement.item));
        records.push({
          id: `movement-${movement.id}`, sku: item?.sku || movement.item_sku,
          name: item?.name || movement.item_name, category: item?.category || '-',
          quantity: movement.quantity, unit: item?.unit || '',
          detail: formatArrivalDateTime(movement.created_at, lang),
          date: new Date(movement.created_at).getTime(),
        });
      }
      for (const [itemId, logs] of Object.entries(inboundLogs)) {
        const item = itemById.get(String(itemId));
        for (const [index, log] of (Array.isArray(logs) ? logs : []).entries()) {
          records.push({
            id: `local-${itemId}-${index}`, sku: item?.sku || '-',
            name: item?.name || `Item #${itemId}`, category: item?.category || '-',
            quantity: log.qty, unit: item?.unit || '',
            detail: formatArrivalDateTime(log.arrivedAt, lang),
            date: new Date(log.arrivedAt).getTime(),
          });
        }
      }
      return records.filter((row) => !Number.isNaN(row.date)).sort((a, b) => a.date - b.date);
    }
    return [];
  }, [items, movements, inboundLogs, selectedDetail, lang, t]);

  const month = new Date().toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-US', { month: 'short', year: 'numeric' });
  const assets = stats?.assets;
  const detailTitle = {
    min: t('minStockTitle', 'Minimum Stock'),
    max: t('maxStockTitle', 'Maximum Stock'),
    reorder: t('reorderLevelTitle', 'Re-Order Level'),
    reorder_qty: t('reorderQtyTitle', 'Re-Order Quantity'),
    excess: t('excessStockTitle', 'Excess Stock'),
    lead_time: t('averageItemLeadTime', 'Average Item Lead Time'),
    oldest: t('oldestStockAge', 'Oldest Stock Age'),
  }[selectedDetail];
  const isReorderDetail = selectedDetail === 'reorder' || selectedDetail === 'reorder_qty';
  const visibleDetailRows = detailRows.slice((detailPage - 1) * 10, detailPage * 10);
  const openDetails = (type) => {
    setSelectedDetail(type);
    setDetailPage(1);
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-end justify-between gap-3">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-ink">{t('dashboardTitle', 'Warehouse Operations Dashboard')}</h1>
          <p className="mt-1 text-sm text-ink-soft">{t('dashboardSubtitle', 'Monitor warehouse health and keep operations moving.')}</p>
        </div>
        <div className="flex items-center gap-3">
          <span className="hidden items-center gap-2 rounded-lg border border-ink-line bg-card px-3 py-2 text-sm text-ink-soft sm:inline-flex">
            <CalendarDays size={16} /> {month}
          </span>
          {can(user, 'stockRequests') && (
            <Link to="/stock-requests" className="btn-primary">
              <ClipboardList size={16} /> {user?.role === 'warehouse_staff' ? 'Ajukan kebutuhan barang' : 'Lihat SPB'}
            </Link>
          )}
        </div>
      </div>

      {/* Summary cards: Stock Rules */}
      <div className="card grid divide-y divide-ink-line sm:grid-cols-2 sm:divide-y-0 xl:grid-cols-4 xl:divide-x">
        <SummaryCard
          loading={loading}
          title={t('minStockTitle', 'Minimum Stock')}
          icon={Package}
          value={computedStock.belowMin}
          tone={computedStock.belowMin ? 'danger' : 'success'}
          note={computedStock.belowMin ? `${computedStock.belowMin} ${t('minStockBelow', 'items at/below minimum')}` : t('minStockOk', 'All above minimum')}
          onClick={() => openDetails('min')}
        />
        <SummaryCard
          loading={loading}
          title={t('maxStockTitle', 'Maximum Stock')}
          icon={ClipboardList}
          highlight
          value={computedStock.aboveMax}
          tone={computedStock.aboveMax ? 'warning' : 'success'}
          note={computedStock.aboveMax ? `${computedStock.aboveMax} ${t('maxStockOver', 'items over maximum')}` : t('maxStockOk', 'No overstock')}
          onClick={() => openDetails('max')}
        />
        <SummaryCard
          loading={loading}
          title={t('reorderLevelTitle', 'Re-Order Level')}
          icon={Timer}
          value={computedStock.reorderAlerts}
          tone={computedStock.reorderAlerts ? 'warning' : 'success'}
          note={computedStock.reorderAlerts ? t('reorderLevelAlert', 'Items reached re-order level') : t('reorderLevelOk', 'No re-order needed')}
          onClick={() => openDetails('reorder')}
        />
        <SummaryCard
          loading={loading}
          title={t('reorderQtyTitle', 'Re-Order Quantity')}
          icon={Activity}
          value={computedStock.reorderQty}
          tone="neutral"
          note={t('reorderQtyNote', '{quantity} units to order for {count} items')
            .replace('{quantity}', String(computedStock.reorderQty))
            .replace('{count}', String(computedStock.reorderAlerts))}
          onClick={() => openDetails('reorder_qty')}
        />
      </div>

      {/* Summary cards: Excess Stock, Lead Time & Stock Age */}
      <div className="card grid divide-y divide-ink-line sm:grid-cols-3 sm:divide-x sm:divide-y-0">
        <SummaryCard
          loading={loading}
          title={t('excessStockTitle', 'Excess Stock')}
          icon={ArrowDownCircle}
          value={computedStock.reduceMaterialQty}
          tone={computedStock.reduceMaterialQty > 0 ? 'warning' : 'success'}
          note={
            computedStock.reduceMaterialQty > 0
              ? `${computedStock.reduceMaterialCount} ${t('itemsOverMaxLimit', 'items over the maximum limit')}`
              : t('noExcessStock', 'No excess stock')
          }
          onClick={() => openDetails('excess')}
        />
        <SummaryCard
          loading={loading}
          title={t('averageItemLeadTime', 'Average Item Lead Time')}
          icon={Clock}
          value={computedStock.avgLeadTimeDays !== null ? `${computedStock.avgLeadTimeDays} ${t('daysWord', 'days')}` : '-'}
          tone="neutral"
          note={t('estimatedProcurementTime', 'Estimated procurement or fulfillment time')}
          onClick={() => openDetails('lead_time')}
        />
        <SummaryCard
          loading={loading}
          title={t('oldestStockAge', 'Oldest Stock Age')}
          icon={Hourglass}
          value={computedStock.oldestAgingText}
          tone="neutral"
          note={`${t('oldestStockReceived', 'Oldest recorded stock receipt')}: ${computedStock.oldestArrivalLabel}`}
          onClick={() => openDetails('oldest')}
        />
      </div>

      <div className="grid gap-6 lg:grid-cols-[1fr_380px]">
        {/* Request PO activity */}
        <section className="card p-5">
          <div className="flex items-start justify-between gap-3">
            <div>
              <h3 className="text-base font-semibold text-ink">{t('stockRequestActivity', 'SPB activity')}</h3>
              <p className="text-sm text-ink-soft">{t('stockRequestActivityDesc', 'SPB submissions vs completed handovers')} - {PERIOD_NOTE[period]}</p>
            </div>
            <div className="flex items-center gap-4">
              <div className="hidden items-center gap-3 text-xs text-ink-soft sm:flex">
                <span className="flex items-center gap-1.5"><span className="h-2 w-2 rounded-sm bg-brand-500" /> {t('completed', 'Completed')}</span>
                <span className="flex items-center gap-1.5"><span className="h-2 w-2 rounded-sm bg-[#94A3B8]" /> {t('submitted', 'Submitted')}</span>
              </div>
              <select className="input w-auto py-1.5" value={period} onChange={(e) => setPeriod(e.target.value)} aria-label={t('period', 'Period')}>
                {PERIODS.map((p) => (
                  <option key={p.value} value={p.value}>{p.label}</option>
                ))}
              </select>
            </div>
          </div>
          <div className="mt-4">
            {loading ? (
              <div className="flex h-60 items-center justify-center"><Spinner /></div>
            ) : (
              <ActivityChart
                data={stockRequestActivity}
                completedLabel={t('completed', 'Completed')}
                submittedLabel={t('submitted', 'Submitted')}
              />
            )}
          </div>
        </section>

        {/* Asset health */}
        <section className="card flex flex-col p-5">
          <h3 className="text-base font-semibold text-ink">{t('assetHealth', 'Asset health')}</h3>
          <p className="text-sm text-ink-soft">{t('assetHealthDesc', 'Current status across all plants')}</p>
          {assets ? (
            <div className="my-4 flex flex-1 flex-wrap items-center justify-center gap-5">
              <AssetHealthChart assets={assets} totalLabel={t('totalAssets', 'Total assets')} />
              <ul className="space-y-2.5 text-sm">
                {['operational', 'maintenance', 'offline'].map((k) => (
                  <li key={k} className="flex items-center gap-2">
                    <span className="h-2 w-2 rounded-full" style={{ background: HEALTH_COLORS[k] }} />
                    <span className="w-24 capitalize text-ink-soft">{t(`asset${k[0].toUpperCase()}${k.slice(1)}Status`, k)}</span>
                    <span className="font-semibold text-ink">{assets[k]}</span>
                    <span className="text-xs text-ink-muted">{pct(assets[k], assets.total)}%</span>
                  </li>
                ))}
              </ul>
            </div>
          ) : (
            <div className="flex flex-1 items-center justify-center"><Spinner /></div>
          )}
          <div className={`flex items-center justify-between rounded-lg px-3 py-2.5 text-xs ${assets?.offline ? 'bg-brand-50 text-brand-600 dark:bg-brand-950/60 dark:text-brand-300' : 'bg-green-50 text-green-700 dark:bg-emerald-950/60 dark:text-emerald-300'}`}>
            <span className="font-medium">{assets?.offline ? `${assets.offline} ${t('assetsOffline', 'assets offline')}` : t('allAssetsOnline', 'All assets online')}</span>
            <Link to="/assets" className="inline-flex items-center gap-1 font-semibold hover:underline">
              {t('viewAssets', 'View assets')} <ArrowRight size={12} />
            </Link>
          </div>
        </section>
      </div>

      {can(user, 'stockRequests') && (
        <section className="card flex flex-wrap items-center justify-between gap-4 p-5">
          <div>
            <h3 className="font-semibold text-ink">Alur permintaan barang</h3>
            <p className="mt-1 text-sm text-ink-soft">Pantau SPB, pemeriksaan stok, approval PO, dan penerimaan barang.</p>
          </div>
          <Link to="/stock-requests" className="btn-outline">Buka daftar SPB <ArrowRight size={15} /></Link>
        </section>
      )}
      <Modal open={!!selectedDetail} onClose={() => setSelectedDetail('')} title={detailTitle}>
        <div className="space-y-4">
          {isReorderDetail && <p className="text-xs text-ink-muted">{t('reorderDetailsHelp')}</p>}
          <div className="overflow-x-auto rounded-lg border border-ink-line">
            <table className={`w-full ${isReorderDetail ? 'min-w-[520px]' : 'min-w-[640px]'}`}>
              <thead className="border-b border-ink-line bg-page">
                <tr>
                  <th className="th">Barang</th>
                  <th className="th">SKU</th>
                  <th className="th">Kategori</th>
                  <th className="th">Stok saat ini</th>
                  {!isReorderDetail && <th className="th">Detail</th>}
                </tr>
              </thead>
              <tbody className="divide-y divide-ink-line">
                {visibleDetailRows.map((row) => (
                  <tr key={row.id}>
                    <td className="td font-medium">
                      {row.name}
                      {isReorderDetail && <p className="mt-1 text-xs font-normal text-ink-muted">{row.detail}</p>}
                    </td>
                    <td className="td">{row.sku || '-'}</td>
                    <td className="td">{row.category || '-'}</td>
                    <td className="td">{row.quantity}{row.unit ? ` ${row.unit}` : ''}</td>
                    {!isReorderDetail && <td className="td">{row.detail}</td>}
                  </tr>
                ))}
                {visibleDetailRows.length === 0 && (
                  <tr>
                    <td className="td py-8 text-center text-ink-muted" colSpan={isReorderDetail ? 4 : 5}>
                      {isReorderDetail ? t('reorderDetailsEmpty') : 'Tidak ada data barang untuk indikator ini.'}
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          {detailRows.length > 10 && (
            <Pagination page={detailPage} pageSize={10} count={detailRows.length} onChange={setDetailPage} />
          )}
        </div>
      </Modal>
    </div>
  );
}