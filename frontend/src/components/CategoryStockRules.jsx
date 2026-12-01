import { useCallback, useEffect, useMemo, useState } from 'react';
import { Loader2, Save, Search } from 'lucide-react';
import api, { errMsg, notifyChange } from '../api/client';
import { Modal } from './ui';
import { useToast } from '../context/ToastContext';
import { useLanguage } from '../context/LanguageContext';
import { fmtDateTime } from '../utils/format';

const EMPTY_RULE = { min: '', normal: '', max: '', reorderLevel: '', reorderQuantity: '' };
const hasReorderFields = (categories) => Array.isArray(categories)
  && (categories.length === 0 || categories.every((category) =>
    Object.prototype.hasOwnProperty.call(category, 'reorder_level')
    && Object.prototype.hasOwnProperty.call(category, 'reorder_quantity')));

export default function CategoryStockRules() {
  const toast = useToast();
  const { t } = useLanguage();
  const [categories, setCategories] = useState([]);
  const [selectedCategories, setSelectedCategories] = useState([]);
  const [search, setSearch] = useState('');
  const [rule, setRule] = useState(EMPTY_RULE);
  const [preview, setPreview] = useState(null);
  const [audits, setAudits] = useState([]);
  const [loading, setLoading] = useState(true);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState('');
  const [confirmOpen, setConfirmOpen] = useState(false);
  const [reorderFieldsSupported, setReorderFieldsSupported] = useState(false);

  const loadCategories = useCallback(async () => {
    const { data } = await api.get('/stock-rules/categories/');
    setCategories(data);
    setReorderFieldsSupported(hasReorderFields(data));
    return data;
  }, []);

  const loadAudits = useCallback(async () => {
    const { data } = await api.get('/stock-rules/audits/', { params: { page_size: 20 } });
    setAudits(data.results || []);
  }, []);

  useEffect(() => {
    let active = true;
    Promise.all([api.get('/stock-rules/categories/'), api.get('/stock-rules/audits/', { params: { page_size: 20 } })])
      .then(([categoryResponse, auditResponse]) => {
        if (!active) return;
        setCategories(categoryResponse.data);
        setReorderFieldsSupported(hasReorderFields(categoryResponse.data));
        setAudits(auditResponse.data.results || []);
      })
      .catch((err) => {
        if (active) setError(errMsg(err));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => { active = false; };
  }, []);

  useEffect(() => {
    let active = true;
    if (selectedCategories.length === 0) {
      setPreview(null);
      return () => { active = false; };
    }

    setPreview(null);
    api.post('/stock-rules/categories/preview/', { categories: selectedCategories })
      .then(({ data }) => {
        if (active) setPreview(data);
      })
      .catch((err) => {
        if (active) {
          setPreview({ error: errMsg(err) });
        }
      });
    return () => { active = false; };
  }, [selectedCategories]);

  const visibleCategories = useMemo(() => {
    const query = search.trim().toLocaleLowerCase();
    return categories.filter((entry) => entry.category.toLocaleLowerCase().includes(query));
  }, [categories, search]);

  const toggleCategory = (category) => {
    setSelectedCategories((current) => current.includes(category)
      ? current.filter((value) => value !== category)
      : [...current, category]);
  };

  const requestApply = (event) => {
    event.preventDefault();
    if (!reorderFieldsSupported) {
      toast.error(t('reorderApiOutdated'));
      return;
    }
    const values = Object.values(rule);
    if (selectedCategories.length === 0 || values.some((value) => value === '' || !Number.isInteger(Number(value)) || Number(value) < 0)) {
      toast.error(t('chooseCategoryAndStock'));
      return;
    }
    if (Number(rule.min) > Number(rule.normal) || Number(rule.normal) > Number(rule.max)) {
      toast.error(t('stockRuleOrderInvalid'));
      return;
    }
    if (Number(rule.reorderLevel) < Number(rule.min)) {
      toast.error(t('stockRuleReorderLevelInvalid'));
      return;
    }
    if (!preview || preview.error || preview.item_count <= 0) {
      toast.error(preview?.error || t('stockRulePreviewUnavailable'));
      return;
    }
    setConfirmOpen(true);
  };

  const applyRule = async () => {
    setSaving(true);
    try {
      const { data } = await api.put('/stock-rules/categories/', {
        categories: selectedCategories,
        min_stock: Number(rule.min),
        normal_stock: Number(rule.normal),
        max_stock: Number(rule.max),
        reorder_level: Number(rule.reorderLevel),
        reorder_quantity: Number(rule.reorderQuantity),
      });
      const [updatedCategories] = await Promise.all([loadCategories(), loadAudits()]);
      notifyChange();
      const persisted = hasReorderFields(updatedCategories) && selectedCategories.every((category) => {
        const saved = updatedCategories.find((entry) => entry.category === category);
        return saved
          && Number(saved.reorder_level) === Number(rule.reorderLevel)
          && Number(saved.reorder_quantity) === Number(rule.reorderQuantity);
      });
      if (!persisted) {
        setConfirmOpen(false);
        toast.error(t('reorderSettingsSaveFailed'));
        return;
      }
      setConfirmOpen(false);
      toast.success(t('stockRulesBulkSuccess')
        .replace('{count}', data.updated_count)
        .replace('{categories}', data.category_count));
    } catch (err) {
      toast.error(errMsg(err));
    } finally {
      setSaving(false);
    }
  };

  const selectedCategoryNames = preview?.categories?.map((entry) => entry.category) || [];

  return (
    <div className="space-y-5 p-5">
      <div>
        <h3 className="font-semibold">{t('categoryStockRulesTitle')}</h3>
        <p className="text-xs text-ink-soft dark:text-slate-400">{t('categoryStockRulesDescription')}</p>
      </div>
      {!loading && !reorderFieldsSupported && (
        <p role="alert" className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-sm text-amber-800 dark:border-amber-700 dark:bg-amber-950/30 dark:text-amber-200">
          {t('reorderApiOutdated')}
        </p>
      )}

      <form onSubmit={requestApply} className="space-y-4">
        <section className="rounded-lg border border-ink-line p-4 dark:border-slate-800">
          <div className="flex flex-wrap items-center justify-between gap-3">
            <h4 className="font-medium">{t('selectCategories')}</h4>
            <div className="flex gap-2 text-sm">
              <button type="button" className="btn-outline !px-3 !py-1.5" onClick={() => setSelectedCategories(categories.map((entry) => entry.category))} disabled={loading || categories.length === 0}>
                {t('selectAll')}
              </button>
              <button type="button" className="btn-outline !px-3 !py-1.5" onClick={() => setSelectedCategories([])} disabled={selectedCategories.length === 0}>
                {t('deselectAll')}
              </button>
            </div>
          </div>
          <label className="relative mt-3 block">
            <Search size={16} className="absolute left-3 top-1/2 -translate-y-1/2 text-ink-muted" />
            <input className="input w-full pl-9" value={search} onChange={(event) => setSearch(event.target.value)} placeholder={t('searchCategory')} />
          </label>
          <div className="mt-3 max-h-56 overflow-y-auto rounded-md border border-ink-line">
            {visibleCategories.map((entry) => {
              const checked = selectedCategories.includes(entry.category);
              return (
                <label key={entry.category} className="flex cursor-pointer items-center gap-3 border-b border-ink-line px-3 py-2 text-sm last:border-b-0 hover:bg-page">
                  <input className="h-4 w-4 accent-brand-600" type="checkbox" checked={checked} onChange={() => toggleCategory(entry.category)} />
                  <span className="flex-1">{entry.category}</span>
                  <span className="text-xs text-ink-muted">{entry.item_count}</span>
                </label>
              );
            })}
            {!loading && visibleCategories.length === 0 && (
              <p className="px-3 py-4 text-center text-sm text-ink-muted">{t('noMatchingCategories')}</p>
            )}
          </div>
          <p className="mt-2 text-xs text-ink-muted">
            {preview?.error || (preview
              ? t('stockRuleImpactPreview').replace('{items}', preview.item_count).replace('{categories}', preview.category_count)
              : selectedCategories.length > 0 ? t('loadingStockRulePreview') : t('stockRuleSelectionHint'))}
          </p>
        </section>

        <div className="grid gap-3 rounded-lg border border-ink-line p-4 dark:border-slate-800 sm:grid-cols-3">
          {[
            ['min', 'minimumStock'],
            ['max', 'maximumStock'],
            ['normal', 'normalStock'],
            ['reorderLevel', 'reorderLevelTitle'],
            ['reorderQuantity', 'reorderQtyTitle'],
          ].map(([key, label]) => (
            <label key={key} className="block text-sm">
              <span className="mb-1 block font-medium">{t(label)}</span>
              <input
                className="input w-full"
                type="number"
                min="0"
                step="1"
                required
                value={rule[key]}
                onChange={(event) => setRule((current) => ({ ...current, [key]: event.target.value }))}
              />
            </label>
          ))}
          <div className="sm:col-span-3">
            <button type="submit" className="btn-primary justify-center" disabled={loading || saving || !reorderFieldsSupported || selectedCategories.length === 0 || !preview || !!preview.error}>
              <Save size={16} /> {t('applyStockRules')}
            </button>
          </div>
        </div>
      </form>

      {loading && <p className="text-sm text-ink-muted">{t('loadingCategories')}</p>}
      {error && <p role="alert" className="text-sm text-brand-600">{error}</p>}
      {!loading && categories.length === 0 && <p className="text-sm text-ink-muted">{t('noStockRuleCategories')}</p>}

      <section className="rounded-lg border border-ink-line p-4 dark:border-slate-800">
        <h4 className="font-semibold">{t('stockRuleHistory')}</h4>
        {audits.length === 0 ? (
          <p className="mt-2 text-sm text-ink-muted">{t('noStockRuleHistory')}</p>
        ) : (
          <div className="mt-3 space-y-2">
            {audits.slice(0, 10).map((audit) => (
              <div key={audit.id} className="flex flex-wrap justify-between gap-2 border-t border-ink-line pt-2 text-xs dark:border-slate-800">
                <span>{audit.item_name || `Item #${audit.item_id}`} — {audit.user_name}</span>
                <span>{fmtDateTime(audit.created_at)}</span>
                <span>
                  Min {audit.old_min_stock} → {audit.new_min_stock}, Normal {audit.old_normal_stock} → {audit.new_normal_stock},
                  {' '}Max {audit.old_max_stock} → {audit.new_max_stock}, Reorder level {audit.old_reorder_level} → {audit.new_reorder_level},
                  {' '}Reorder quantity {audit.old_reorder_quantity} → {audit.new_reorder_quantity}
                </span>
              </div>
            ))}
          </div>
        )}
      </section>

      <Modal open={confirmOpen} onClose={() => setConfirmOpen(false)} title={t('applyStockRules')}>
        <div className="space-y-4">
          <p className="text-sm text-ink-soft">
            {t('confirmStockRuleBulkPrompt')
              .replace('{min}', rule.min)
              .replace('{normal}', rule.normal)
              .replace('{max}', rule.max)
              .replace('{reorderLevel}', rule.reorderLevel)
              .replace('{reorderQuantity}', rule.reorderQuantity)
              .replace('{count}', preview?.item_count || 0)
              .replace('{categories}', preview?.category_count || 0)}
            {' '}{t('stockRuleNoCurrentStockChange')}
          </p>
          <p className="text-xs text-ink-muted">{selectedCategoryNames.join(', ')}</p>
          <div className="flex justify-end gap-2 border-t border-ink-line pt-4">
            <button type="button" className="btn-outline" onClick={() => setConfirmOpen(false)}>{t('cancel')}</button>
            <button type="button" className="btn-primary" disabled={saving} onClick={applyRule}>
              {saving && <Loader2 size={15} className="animate-spin" />} {t('confirmAndApply')}
            </button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
