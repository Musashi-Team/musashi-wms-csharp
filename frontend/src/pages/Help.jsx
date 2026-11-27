import { useLanguage } from '../context/LanguageContext';
import { ROLE_LABELS } from '../utils/permissions';

const FAQ = {
  en: [
    ['How to create a work order?', 'Click "Create work order" on the Dashboard or Work Orders page, fill in the title, asset, priority, due date, and technician.'],
    ['When does a work order become Overdue?', 'Work orders with Open/Scheduled/In progress status that pass the due date are automatically marked Overdue.'],
    ['How to record incoming and outgoing stock?', 'In the Inventory menu, use the arrow icons on the item row (Stock In, Stock Out, Adjustment). All changes are recorded in Stock movements.'],
    ['How do recurring maintenance schedules work?', 'Create a plan with a specific frequency. Click "Generate work order" to create a WO from the plan; the next maintenance date advances automatically.'],
    ['How to switch warehouses?', 'Use the "Current facility" dropdown at the bottom of the sidebar. All data follows the selected warehouse.'],
  ],
  id: [
    ['Bagaimana membuat work order?', 'Klik "Create work order" di Dashboard atau halaman Work Orders, isi judul, aset, prioritas, due date, dan teknisi.'],
    ['Kapan work order menjadi Overdue?', 'Work order Open/Scheduled/In progress yang melewati due date otomatis ditandai Overdue.'],
    ['Bagaimana mencatat stok masuk dan keluar?', 'Di menu Inventory, gunakan ikon panah pada baris item (Stock In, Stock Out, Adjustment). Setiap perubahan tercatat di Stock movements.'],
    ['Bagaimana jadwal maintenance berulang bekerja?', 'Buat plan dengan frekuensi tertentu. Gunakan "Generate work order" untuk membuat WO dari plan; tanggal berikutnya maju otomatis.'],
    ['Bagaimana mengganti warehouse?', 'Gunakan dropdown "Current facility" di bagian bawah sidebar. Semua data mengikuti warehouse terpilih.'],
  ],
};

const ACCESS = {
  en: [
    ['Super Admin', 'All modules including users & roles'],
    ['Warehouse Admin', 'Assets, work orders, maintenance, inventory, warehouses'],
    ['Maintenance Supervisor', 'Assets, work orders, maintenance plans'],
    ['Technician', 'Update status, notes, and documentation on assigned work orders'],
    ['Warehouse Staff', 'Inventory (stock in, stock out, adjustment)'],
  ],
  id: [
    ['Super Admin', 'Semua modul termasuk user & role'],
    ['Warehouse Admin', 'Aset, work order, maintenance, inventory, warehouse'],
    ['Maintenance Supervisor', 'Aset, work order, maintenance plan'],
    ['Technician', 'Update status/catatan/dokumentasi pada work order miliknya'],
    ['Warehouse Staff', 'Inventory (stock in/out/adjustment)'],
  ],
};

export default function Help() {
  const { lang, t } = useLanguage();
  const currentFaq = FAQ[lang] || FAQ.en;
  const currentAccess = ACCESS[lang] || ACCESS.en;

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold tracking-tight text-ink">{t('helpTitle', 'Help center')}</h1>
        <p className="mt-1 text-sm text-ink-soft">{t('helpSubtitle', 'Panduan singkat penggunaan MUSASHI WMS.')}</p>
      </div>
      <section className="card divide-y divide-ink-line">
        {currentFaq.map(([q, a]) => (
          <div key={q} className="p-5">
            <p className="font-medium text-ink">{q}</p>
            <p className="mt-1 text-sm text-ink-soft">{a}</p>
          </div>
        ))}
      </section>
      <section className="card p-5">
        <h3 className="font-semibold text-ink">{t('roleAccessTitle', 'Hak akses per role')}</h3>
        <p className="mb-3 text-sm text-ink-soft">{t('roleAccessDesc', 'Semua role dapat melihat data; yang membedakan adalah hak mengubah.')}</p>
        <ul className="space-y-1.5 text-sm">
          {currentAccess.map(([r, d]) => (
            <li key={r}>
              <b className="text-ink">{r}:</b> <span className="text-ink-soft">{d}</span>
            </li>
          ))}
        </ul>
        <p className="mt-3 text-xs text-ink-muted">
          {t('registeredRoles', 'Role terdaftar:')} {Object.values(ROLE_LABELS).join(', ')}.
        </p>
      </section>
      <section className="card p-5 text-sm text-ink-soft">
        {t('apiDocsNote', 'Dokumentasi API (Swagger):')}{' '}
        <a className="font-medium text-brand-600 hover:underline" href="/api/docs/" target="_blank" rel="noreferrer">
          /api/docs/
        </a>
      </section>
    </div>
  );
}
