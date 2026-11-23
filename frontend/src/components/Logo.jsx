export default function Logo({ className = '' }) {
  return (
    <div className={`flex flex-col items-center ${className}`}>
      <svg width="64" height="44" viewBox="0 0 64 44" fill="none" aria-hidden="true">
        <ellipse cx="32" cy="22" rx="30" ry="9" stroke="#EF2935" strokeWidth="3" transform="rotate(-24 32 22)" />
        <ellipse cx="32" cy="22" rx="30" ry="9" stroke="#EF2935" strokeWidth="3" transform="rotate(24 32 22)" />
        <ellipse cx="32" cy="22" rx="14" ry="19" stroke="#EF2935" strokeWidth="3" />
      </svg>
      <span className="-mt-0.5 text-xl font-extrabold tracking-tight text-ink">MUSASHI</span>
      <span className="mt-1 text-[9px] font-medium uppercase tracking-[0.18em] text-ink-muted">Maintenance System</span>
    </div>
  );
}
