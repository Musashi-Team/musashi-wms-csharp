import { createContext, useCallback, useContext, useEffect, useMemo, useState } from 'react';

const STORAGE_KEY = 'wms_lang';

export const DICTIONARY = {
  en: {
    // Brand & Navigation
    brand: 'MUSASHI',
    dashboard: 'Dashboard',
    assets: 'Assets',
    workOrders: 'Work Orders',
    maintenance: 'Maintenance Plan',
    inventory: 'Inventory',
    reports: 'Reports',
    settings: 'Settings',
    help: 'Help Center',
    workspace: 'Workspace',
    currentFacility: 'Current facility',
    noWarehouse: 'No warehouse',
    selectWarehouse: 'Select warehouse',
    noWarehouseNotice: 'No warehouse yet. Please create a warehouse in the Settings menu.',

    // Header & Actions
    searchPlaceholder: 'Search assets, work orders...',
    notifications: 'Notifications',
    markAllRead: 'Mark all read',
    noNotifications: 'No notifications.',
    myProfile: 'My profile',
    logout: 'Logout',
    openMenu: 'Open menu',
    closeMenu: 'Close menu',
    toggleTheme: 'Toggle dark mode',
    toggleLang: 'Switch language',
    lastSynced: 'Last synced',
    nextRefresh: 'Next refresh',

    // Common Buttons & Labels
    add: 'Add',
    edit: 'Edit',
    delete: 'Delete',
    cancel: 'Cancel',
    save: 'Save',
    submit: 'Submit',
    reset: 'Reset',
    close: 'Close',
    back: 'Back',
    filter: 'Filter',
    search: 'Search',
    all: 'All',
    status: 'Status',
    priority: 'Priority',
    actions: 'Actions',
    category: 'Category',
    quantity: 'Quantity',
    warehouse: 'Warehouse',
    zone: 'Zone',
    description: 'Description',
    details: 'Details',
    date: 'Date',
    confirm: 'Confirm',
    active: 'Active',
    completed: 'Completed',
    inProgress: 'In Progress',
    pending: 'Pending',
    overdue: 'Overdue',
    operational: 'Operational',

    // Dashboard
    maintenanceDashboard: 'Maintenance dashboard',
    dashboardSubtitle: 'Monitor warehouse health and keep operations moving.',
    createRequestPo: 'Create Request PO',
    minStockTitle: 'Minimum Stock',
    minStockBelow: 'items at/below minimum',
    minStockOk: 'All above minimum',
    maxStockTitle: 'Maximum Stock',
    maxStockOver: 'items over maximum',
    maxStockOk: 'No overstock',
    reorderLevelTitle: 'Re-Order Level',
    reorderLevelAlert: 'Items reached re-order level',
    reorderLevelOk: 'No re-order needed',
    reorderQtyTitle: 'Re-Order Quantity',
    reorderQtyUnits: 'Units to order across',
    requestPoActivity: 'Request PO activity',
    requestPoActivityDesc: 'Submitted vs completed Request PO',
    created: 'Created',
    submitted: 'Submitted',
    weekly: 'Weekly',
    monthly: 'Monthly',
    yearly: 'Yearly',
    assetHealth: 'Asset health',
    assetHealthDesc: 'Current status across all zones',
    totalAssets: 'Total assets',
    allAssetsOnline: 'All assets online',
    assetsOffline: 'assets offline',
    viewAssets: 'View assets',

    // Work Orders Panel & Page
    requestPoTitle: 'Request PO',
    requestPoSubtitle: 'Create, review, and track purchase requests in this warehouse.',
    priorityWorkOrders: 'Priority work orders',
    priorityWorkOrdersDesc: 'Keep upcoming and urgent tasks on track.',
    allWorkOrders: 'All work orders',
    allWorkOrdersDesc: 'Manage, assign, and track all maintenance tasks.',
    allOrdersTab: 'All orders',
    overdueTab: 'Overdue',
    dueTodayTab: 'Due today',
    viewAllOrders: 'View all orders',
    searchWorkOrder: 'Search work order...',
    allStatus: 'All status',
    allPriority: 'All priority',
    noWorkOrdersMatch: 'No matching work orders found.',

    // Assets Page
    assetsTitle: 'Assets',
    assetsSubtitle: 'List of all warehouse assets, conditions, and maintenance history.',
    addAsset: 'Add asset',
    searchAssets: 'Search by name, ID, serial number...',
    allCategories: 'All categories',
    allConditions: 'All conditions',

    // Inventory Page
    inventoryTitle: 'Inventory',
    inventorySubtitle: 'Manage spare parts, stock in/out, and re-order levels.',
    itemsTab: 'Items',
    stockMovementsTab: 'Stock movements',

    // Maintenance Page
    maintenanceTitle: 'Maintenance plan',
    maintenanceSubtitle: 'Preventive & corrective maintenance schedules, calendar, and history.',
    plansTab: 'Plans',
    calendarTab: 'Calendar',
    historyTab: 'History',

    // Reports Page
    reportsTitle: 'Reports',
    reportsSubtitle: 'Export tabular data to PDF & Excel.',

    // Settings Page
    settingsTitle: 'Settings',
    settingsSubtitle: 'Profile, user & role management, warehouse, and API link.',
    profileTab: 'Profile',
    usersRolesTab: 'Users & roles',
    warehousesTab: 'Warehouses',
    apiLinkTab: 'API Connection',

    // Help Center Page
    helpTitle: 'Help center',
    helpSubtitle: 'Quick guide to using MUSASHI WMS.',
    roleAccessTitle: 'Role Permissions',
    roleAccessDesc: 'All roles can view data; permissions differ when modifying records.',
    registeredRoles: 'Registered roles:',
    apiDocsNote: 'API Documentation (Swagger):',
  },
  id: {
    // Brand & Navigation
    brand: 'MUSASHI',
    dashboard: 'Dasbor',
    assets: 'Aset',
    workOrders: 'Perintah Kerja',
    maintenance: 'Rencana Pemeliharaan',
    inventory: 'Inventaris',
    reports: 'Laporan',
    settings: 'Pengaturan',
    help: 'Pusat Bantuan',
    workspace: 'Area Kerja',
    currentFacility: 'Gudang aktif',
    noWarehouse: 'Belum ada gudang',
    selectWarehouse: 'Pilih gudang',
    noWarehouseNotice: 'Belum ada gudang. Buat gudang terlebih dahulu di menu Pengaturan.',

    // Header & Actions
    searchPlaceholder: 'Cari aset, perintah kerja...',
    notifications: 'Notifikasi',
    markAllRead: 'Tandai semua dibaca',
    noNotifications: 'Tidak ada notifikasi.',
    myProfile: 'Profil saya',
    logout: 'Keluar',
    openMenu: 'Buka menu',
    closeMenu: 'Tutup menu',
    toggleTheme: 'Ubah mode gelap',
    toggleLang: 'Ganti bahasa',
    lastSynced: 'Sinkronisasi terakhir',
    nextRefresh: 'Refresh berikutnya',

    // Common Buttons & Labels
    add: 'Tambah',
    edit: 'Ubah',
    delete: 'Hapus',
    cancel: 'Batal',
    save: 'Simpan',
    submit: 'Kirim',
    reset: 'Atur ulang',
    close: 'Tutup',
    back: 'Kembali',
    filter: 'Filter',
    search: 'Cari',
    all: 'Semua',
    status: 'Status',
    priority: 'Prioritas',
    actions: 'Aksi',
    category: 'Kategori',
    quantity: 'Jumlah',
    warehouse: 'Gudang',
    zone: 'Zona',
    description: 'Deskripsi',
    details: 'Rincian',
    date: 'Tanggal',
    confirm: 'Konfirmasi',
    active: 'Aktif',
    completed: 'Selesai',
    inProgress: 'Sedang Dikerjakan',
    pending: 'Tertunda',
    overdue: 'Terlambat',
    operational: 'Operasional',

    // Dashboard
    maintenanceDashboard: 'Dasbor pemeliharaan',
    dashboardSubtitle: 'Pantau kesehatan gudang dan kelancaran operasional.',
    createRequestPo: 'Buat Request PO',
    minStockTitle: 'Stok Minimum',
    minStockBelow: 'item di bawah/sama dengan batas minimum',
    minStockOk: 'Semua item di atas batas minimum',
    maxStockTitle: 'Stok Maksimum',
    maxStockOver: 'item melebihi kapasitas maksimum',
    maxStockOk: 'Tidak ada stok berlebih',
    reorderLevelTitle: 'Level Pemesanan Ulang',
    reorderLevelAlert: 'Item telah mencapai batas pemesanan ulang',
    reorderLevelOk: 'Pemesanan ulang belum diperlukan',
    reorderQtyTitle: 'Jumlah Pemesanan Ulang',
    reorderQtyUnits: 'Unit yang perlu dipesan untuk',
    requestPoActivity: 'Aktivitas Request PO',
    requestPoActivityDesc: 'Request PO diajukan vs selesai',
    created: 'Dibuat',
    submitted: 'Diajukan',
    weekly: 'Mingguan',
    monthly: 'Bulanan',
    yearly: 'Tahunan',
    assetHealth: 'Kesehatan aset',
    assetHealthDesc: 'Status terkini di seluruh zona',
    totalAssets: 'Total aset',
    allAssetsOnline: 'Semua aset online',
    assetsOffline: 'aset offline',
    viewAssets: 'Lihat aset',

    // Work Orders Panel & Page
    requestPoTitle: 'Request PO',
    requestPoSubtitle: 'Buat, tinjau, dan pantau permintaan pembelian di warehouse ini.',
    priorityWorkOrders: 'Perintah kerja prioritas',
    priorityWorkOrdersDesc: 'Pantau tugas-tugas penting dan mendesak.',
    allWorkOrders: 'Semua perintah kerja',
    allWorkOrdersDesc: 'Kelola, tugaskan, dan pantau semua pekerjaan maintenance.',
    allOrdersTab: 'Semua order',
    overdueTab: 'Terlambat',
    dueTodayTab: 'Jatuh tempo hari ini',
    viewAllOrders: 'Lihat semua order',
    searchWorkOrder: 'Cari perintah kerja...',
    allStatus: 'Semua status',
    allPriority: 'Semua prioritas',
    noWorkOrdersMatch: 'Tidak ada work order yang sesuai.',

    // Assets Page
    assetsTitle: 'Aset',
    assetsSubtitle: 'Daftar seluruh aset warehouse, kondisi, dan riwayat maintenance.',
    addAsset: 'Tambah aset',
    searchAssets: 'Cari nama, ID, serial number...',
    allCategories: 'Semua kategori',
    allConditions: 'Semua kondisi',

    // Inventory Page
    inventoryTitle: 'Inventaris',
    inventorySubtitle: 'Kelola spare part, stok masuk/keluar, dan level re-order.',
    itemsTab: 'Daftar Barang',
    stockMovementsTab: 'Pergerakan Stok',

    // Maintenance Page
    maintenanceTitle: 'Rencana pemeliharaan',
    maintenanceSubtitle: 'Jadwal preventive & corrective maintenance, kalender, dan riwayat.',
    plansTab: 'Rencana',
    calendarTab: 'Kalender',
    historyTab: 'Riwayat',

    // Reports Page
    reportsTitle: 'Laporan',
    reportsSubtitle: 'Ekspor data tabular ke berkas PDF & Excel.',

    // Settings Page
    settingsTitle: 'Pengaturan',
    settingsSubtitle: 'Profil, manajemen user & role, warehouse, serta link API.',
    profileTab: 'Profil',
    usersRolesTab: 'Pengguna & peran',
    warehousesTab: 'Gudang',
    apiLinkTab: 'Koneksi API',

    // Help Center Page
    helpTitle: 'Pusat Bantuan',
    helpSubtitle: 'Panduan singkat penggunaan MUSASHI WMS.',
    roleAccessTitle: 'Hak akses per role',
    roleAccessDesc: 'Semua role dapat melihat data; yang membedakan adalah hak mengubah.',
    registeredRoles: 'Role terdaftar:',
    apiDocsNote: 'Dokumentasi API (Swagger):',
  },
};

const LanguageContext = createContext(null);

export function LanguageProvider({ children }) {
  const [lang, setLang] = useState(() => {
    try {
      const saved = localStorage.getItem(STORAGE_KEY);
      return saved === 'id' || saved === 'en' ? saved : 'en';
    } catch {
      return 'en';
    }
  });

  useEffect(() => {
    localStorage.setItem(STORAGE_KEY, lang);
    document.documentElement.lang = lang;
    window.dispatchEvent(new CustomEvent('wms:lang-changed', { detail: { lang } }));
  }, [lang]);

  const toggleLang = useCallback(() => {
    setLang((prev) => (prev === 'en' ? 'id' : 'en'));
  }, []);

  const t = useCallback(
    (key, fallback) => {
      const table = DICTIONARY[lang] || DICTIONARY.en;
      return table[key] ?? DICTIONARY.en[key] ?? fallback ?? key;
    },
    [lang]
  );

  const value = useMemo(() => ({ lang, setLang, toggleLang, t }), [lang, toggleLang, t]);

  return <LanguageContext.Provider value={value}>{children}</LanguageContext.Provider>;
}

export function useLanguage() {
  const ctx = useContext(LanguageContext);
  if (!ctx) throw new Error('useLanguage must be used inside LanguageProvider');
  return ctx;
}
