import PreOrdersPanel from '../components/PreOrdersPanel';
import { useLanguage } from '../context/LanguageContext';

export default function PreOrders() {
  const { t } = useLanguage();
  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink">
          {t('requestPoTitle', 'Request PO')}
        </h1>
        <p className="mt-1 text-sm text-ink-soft">
          {t('requestPoSubtitle', 'Create, review, and track purchase requests in this warehouse.')}
        </p>
      </div>
      <PreOrdersPanel />
    </div>
  );
}