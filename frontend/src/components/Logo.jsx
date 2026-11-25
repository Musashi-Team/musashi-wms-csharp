import React from 'react';
import musashiLogo from '../assets/musashi_logo_v.png'; 

export default function Logo({ className = '' }) {
  return (
    <div className={`flex flex-col items-center justify-center ${className}`}>
      <img 
        src={musashiLogo} 
        alt="MUSASHI Maintenance System Logo" 
        className="h-24 w-auto object-contain" 
      />
      <span className="mt-1 text-[9px] font-medium uppercase tracking-[0.18em] text-ink-muted">Maintenance System</span>
    </div>
  );
}