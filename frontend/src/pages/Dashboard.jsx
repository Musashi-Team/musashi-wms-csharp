import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { Activity, ArrowDownCircle, ArrowRight, CalendarDays, ClipboardList, Clock, Hourglass, Package, Plus, Timer } from 'lucide-react';
import api, { errMsg } from '../api/client';
import { ActivityChart, AssetHealthChart, HEALTH_COLORS } from '../components/Charts';
import SummaryCard from '../components/SummaryCard';
import WorkOrderForm from '../components/WorkOrderForm';
import WorkOrdersPanel from '../components/WorkOrdersPanel';
import { Spinner } from '../components/ui';
import { useAuth } from '../context/AuthContext';
import { useFacility } from '../context/FacilityContext';
import { useLanguage } from '../context/LanguageContext';
import { useToast } from '../context/ToastContext';
import { can } from '../utils/permissions';
import { pct } from '../utils/format';

const RULES_KEY = 'musashi_stock_rules_v1';
const INBOUND_KEY = 'musashi_inbound_logs_v1';
const INDONESIAN_CHART_LABELS = {
  Jan: 'Jan', Feb: 'Feb', Mar: 'Mar', Apr: 'Apr', May: 'Mei', Jun: 'Jun',
  Jul: 'Jul', Aug: 'Agu', Sep: 'Sep', Oct: 'Okt', Nov: 'Nov', Dec: 'Des',
  Mon: 'Sen', Tue: 'Sel', Wed: 'Rab', Thu: 'Kam', Fri: 'Jum', Sat: 'Sab', Sun: 'Min',
};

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
  const [requestPoActivity, setRequestPoActivity] = useState([]);
  const [period, setPeriod] = useState('weekly');
  const [loading, setLoading] = useState(true);
  const [creating, setCreating] = useState(false);
  const [nowMs, setNowMs] = useState(() => Date.now());
  const [rulesById, setRulesById] = useState(() => readStorageJson(RULES_KEY, {}));
  const [inboundLogs, setInboundLogs] = useState(() => readStorageJson(INBOUND_KEY, {}));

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
  const chartActivity = lang === 'id'
    ? requestPoActivity.map((entry) => ({
      ...entry,
      label: entry.label.replace(/^(Jan|Feb|Mar|Apr|May|Jun|Jul|Aug|Sep|Oct|Nov|Dec|Mon|Tue|Wed|Thu|Fri|Sat|Sun)\b/, (label) => INDONESIAN_CHART_LABELS[label]),
    }))
    : requestPoActivity;

  useEffect(() => {
    const syncLocal = () => {
      setRulesById(readStorageJson(RULES_KEY, {}));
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
        api.get('/inventory/items/', { params: { ...(warehouseId ? { warehouse: warehouseId } : {}), page_size: 100 } }),
        api.get('/inventory/movements/', { params: { ...(warehouseId ? { warehouse: warehouseId } : {}), page_size: 100 } }),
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
      const { data } = await api.get('/dashboard/activity/', {
        params: { ...(warehouseId ? { warehouse: warehouseId } : {}), period },
      });
      setRequestPoActivity(Array.isArray(data?.data) ? data.data : Array.isArray(data) ? data : []);
    } catch (e) {
      notifyOnce('activity', errMsg(e));
    }
  }, [warehouseId, period, notifyOnce]);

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
      const savedRule = rulesById[String(item.id)];
      const rule = {
        enabled: savedRule?.enabled ?? true,
        min: Number(savedRule?.min ?? item.min_stock ?? 0),
        normal: Number(savedRule?.normal ?? item.normal_stock ?? item.reorder_level ?? 0),
        max: Number(savedRule?.max ?? item.max_stock ?? 0),
        leadTimeDays: savedRule?.leadTimeDays ?? item.lead_time_days ?? item.lead_time ?? null,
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
      if (rule.normal > 0 && qty <= rule.normal) {
        reorderAlerts += 1;
        const target = rule.max > 0 ? rule.max : rule.normal;
        reorderQty += Math.max(1, target - qty);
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
  }, [items, movements, inboundLogs, rulesById, stats, nowMs, lang, t]);

  const month = new Date().toLocaleDateString(lang === 'id' ? 'id-ID' : 'en-US', { month: 'short', year: 'numeric' });
  const assets = stats?.assets;
  const requestPoStats = stats?.work_orders;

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
          {can(user, 'workOrders') && (
            <button className="btn-primary" onClick={() => setCreating(true)}>
              <Plus size={16} /> {t('createRequestPo', 'Create Request PO')}
            </button>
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
        />
        <SummaryCard
          loading={loading}
          title={t('maxStockTitle', 'Maximum Stock')}
          icon={ClipboardList}
          highlight
          value={computedStock.aboveMax}
          tone={computedStock.aboveMax ? 'warning' : 'success'}
          note={computedStock.aboveMax ? `${computedStock.aboveMax} ${t('maxStockOver', 'items over maximum')}` : t('maxStockOk', 'No overstock')}
        />
        <SummaryCard
          loading={loading}
          title={t('reorderLevelTitle', 'Re-Order Level')}
          icon={Timer}
          value={computedStock.reorderAlerts}
          tone={computedStock.reorderAlerts ? 'warning' : 'success'}
          note={computedStock.reorderAlerts ? t('reorderLevelAlert', 'Items reached re-order level') : t('reorderLevelOk', 'No re-order needed')}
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
        />
        <SummaryCard
          loading={loading}
          title={t('averageItemLeadTime', 'Average Item Lead Time')}
          icon={Clock}
          value={computedStock.avgLeadTimeDays !== null ? `${computedStock.avgLeadTimeDays} ${t('daysWord', 'days')}` : '-'}
          tone="neutral"
          note={t('estimatedProcurementTime', 'Estimated procurement or fulfillment time')}
        />
        <SummaryCard
          loading={loading}
          title={t('oldestStockAge', 'Oldest Stock Age')}
          icon={Hourglass}
          value={computedStock.oldestAgingText}
          tone="neutral"
          note={`${t('oldestStockReceived', 'Oldest recorded stock receipt')}: ${computedStock.oldestArrivalLabel}`}
        />
      </div>

      <div className="grid gap-6 lg:grid-cols-[1fr_380px]">
        {/* Request PO activity */}
        <section className="card p-5">
          <div className="flex items-start justify-between gap-3">
            <div>
              <h3 className="text-base font-semibold text-ink">{t('requestPoActivity', 'Request PO activity')}</h3>
              <p className="text-sm text-ink-soft">{t('requestPoActivityDesc', 'Submitted vs completed Request PO')} - {PERIOD_NOTE[period]}</p>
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
                data={chartActivity}
                completedLabel={t('completed', 'Completed')}
                submittedLabel={t('submitted', 'Submitted')}
              />
            )}
          </div>
        </section>

        {/* Asset health */}
        <section className="card flex flex-col p-5">
          <h3 className="text-base font-semibold text-ink">{t('assetHealth', 'Asset health')}</h3>
          <p className="text-sm text-ink-soft">{t('assetHealthDesc', 'Current status across all zones')}</p>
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

      <WorkOrdersPanel compact counts={requestPoStats && { overdue: requestPoStats.overdue, due_today: requestPoStats.due_today }} />

      <WorkOrderForm open={creating} onClose={() => setCreating(false)} />
    </div>
  );
}