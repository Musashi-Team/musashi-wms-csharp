const TONE = {
  danger: 'text-brand-600 dark:text-brand-400',
  warning: 'text-amber-600 dark:text-amber-400',
  success: 'text-green-600 dark:text-emerald-400',
  neutral: 'text-ink-muted',
};
const DOT = { danger: 'bg-brand-500', warning: 'bg-amber-400', success: 'bg-green-500', neutral: 'bg-gray-400 dark:bg-slate-600' };

export default function SummaryCard({ title, value, note, icon: Icon, tone = 'neutral', highlight = false, loading, onClick }) {
  return (
    <button
      type="button"
      onClick={onClick}
      disabled={!onClick || loading}
      className={`w-full p-5 text-left ${onClick ? 'cursor-pointer transition-colors hover:bg-page focus-visible:outline focus-visible:outline-2 focus-visible:outline-brand-500' : 'cursor-default'}`}
      aria-label={onClick ? `${title}: ${value}. View details` : undefined}
    >
      <div className="flex items-start justify-between">
        <p className="text-sm text-ink-soft">{title}</p>
        <span className={`flex h-8 w-8 items-center justify-center rounded-lg ${highlight ? 'bg-brand-50 text-brand-500 dark:bg-brand-950/60 dark:text-brand-400' : 'bg-page text-ink-muted'}`}>
          <Icon size={16} />
        </span>
      </div>
      <p className="mt-2 text-3xl font-bold tracking-tight text-ink">{loading ? '-' : value}</p>
      <p className={`mt-2 flex items-center gap-1.5 text-xs ${TONE[tone]}`}>
        <span className={`h-1.5 w-1.5 rounded-full ${DOT[tone]}`} />
        {note}
      </p>
    </button>
  );
}