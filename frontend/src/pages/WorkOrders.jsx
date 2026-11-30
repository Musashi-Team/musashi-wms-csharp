import WorkOrdersPanel from '../components/WorkOrdersPanel';
import { useLanguage } from '../context/LanguageContext';

export default function WorkOrders() {
  const { t } = useLanguage();
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink">
          {t('preOrdersTitle', 'Request Pre-Order')}
        </h1>
        <p className="mt-1 text-sm text-ink-soft">
          {t('preOrdersSubtitle', 'Create, assign, and track pre-orders in this warehouse.')}
        </p>
      </div>
      <WorkOrdersPanel />
    </div>
  );
}