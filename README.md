# MUSASHI WMS

![Frontend](https://img.shields.io/badge/Frontend-React_18_%2B_Vite_5-61DAFB?style=flat-square&logo=react&logoColor=white)
![Backend](https://img.shields.io/badge/Backend-.NET_10-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![Database](https://img.shields.io/badge/Database-SQLite_%2F_PostgreSQL-003B57?style=flat-square)
![Language](https://img.shields.io/badge/Language-C%23_%2B_Javascript-239120?style=flat-square)

MUSASHI WMS (*Warehouse Maintenance System*) adalah aplikasi full-stack untuk mengelola gudang, aset, work order pemeliharaan, inventaris, workflow SPB dan Purchase Request, laporan, dan notifikasi.

---

## Daftar Isi

- [Teknologi](#teknologi)
- [Fitur Utama](#fitur-utama)
- [Struktur Proyek](#struktur-proyek)
- [Menjalankan Aplikasi](#menjalankan-aplikasi)
- [Konfigurasi Database](#konfigurasi-database)
- [Akun dan Peran](#akun-dan-peran)
- [Endpoint API](#endpoint-api)
- [Konfigurasi Tambahan](#konfigurasi-tambahan)
- [Build Production](#build-production)

---

## Teknologi

### Frontend

- React 18
- Vite 5
- React Router 6
- Tailwind CSS 3
- Axios
- Recharts
- Lucide React

### Backend

- ASP.NET Core .NET 10
- Entity Framework Core 10
- JWT Bearer Authentication
- SQLite atau PostgreSQL
- Swagger/OpenAPI
- ClosedXML untuk ekspor XLSX
- QuestPDF untuk ekspor PDF
- QRCoder untuk QR verifikasi Purchase Order

---

## Fitur Utama

- Dashboard ringkasan aset, work order, inventaris, dan aktivitas
- Manajemen gudang dan zona
- Manajemen aset beserta kategori, kondisi, status, dan riwayat
- Work order, lampiran, riwayat perubahan, serta alur persetujuan
- Jadwal pemeliharaan, pengingat, penyelesaian maintenance, dan riwayat
- Inventaris, pergerakan stok, aturan stok, serta pembelian ulang
- Workflow SPB multi-barang dengan pemenuhan parsial, unduh PDF, pemeriksaan stok, approval Purchase Request, email supplier, penerimaan barang, dan konfirmasi serah terima per barang
- Aturan stok min/normal/max dan reorder yang dapat diperbarui secara bulk, ditinjau sebelum disimpan, serta tercatat pada audit
- Kartu ringkasan dashboard yang membuka detail transaksi dan notifikasi yang dapat menautkan pengguna langsung ke transaksi
- Laporan aset, maintenance, work order, inventaris, pergerakan stok, dan downtime
- Ekspor laporan ke PDF atau Excel
- Notifikasi pengguna
- Autentikasi JWT dengan access token dan refresh token
- Pengaturan tema dan bahasa pada frontend
- Impor koleksi data dari external database API

---

## Struktur Proyek

```text
musashi-wms-csharp/
├── backend/
│   ├── Common/             # Helper DTO, pagination, controller, dan role authorization
│   ├── Controllers/        # Endpoint REST API
│   ├── Data/               # DbContext dan seed data
│   ├── Dtos/               # Request dan response DTO
│   ├── Models/             # Entity dan model database
│   ├── Services/           # JWT, external API, email, dan business service
│   ├── media/              # Upload foto aset dan lampiran work order
│   ├── Properties/         # Pengaturan launch .NET
│   ├── appsettings.json
│   ├── MusashiWms.Api.csproj
│   └── Program.cs
└── frontend/
    ├── src/
    │   ├── api/            # Klien Axios dan interceptor refresh token
    │   ├── components/     # Layout, tabel, modal, dan komponen UI
    │   ├── context/        # Auth, warehouse, tema, bahasa, dan toast
    │   ├── pages/          # Dashboard, aset, WO, maintenance, inventaris, laporan
    │   └── utils/          # Helper permission dan format data
    ├── package.json
    └── vite.config.js
```

---

## Menjalankan Aplikasi

### Prasyarat

- .NET SDK 10.0 atau lebih baru
- Node.js 18 atau lebih baru
- npm

### 1. Jalankan backend

```powershell
cd backend
dotnet restore
dotnet run
```

Backend aktif melalui `http://127.0.0.1:8000`.

Pada startup pertama, backend membuat database SQLite `musashi_wms_app.db`, menjalankan seed data, dan membuat akun Super Admin bawaan.

Endpoint dokumentasi:

- Swagger UI: `http://127.0.0.1:8000/api/docs`
- OpenAPI JSON: `http://127.0.0.1:8000/api/schema/v1.json`

### Perintah seed database

Menjalankan seeding saja tanpa menyalakan server:

```powershell
cd backend
dotnet run -- --seed-only
```

Menghapus dan membuat ulang data database aktif, lalu kembali tanpa menjalankan server:

```powershell
cd backend
dotnet run -- --seed-reset
```

> Gunakan `--seed-reset` hanya pada data development atau data yang boleh dihapus.

### 2. Jalankan frontend

Buka terminal kedua:

```powershell
cd frontend
npm install
npm run dev
```

Frontend aktif melalui `http://localhost:5173`.

Konfigurasi `frontend/src/config.js` menggunakan:

```js
export const API_BASE_URL = 'http://127.0.0.1:8000/api';
```

Vite juga menyediakan proxy development untuk `/api` dan `/media` ke backend pada port `8000`.

---

## Konfigurasi Database

### SQLite (default)

Database default ditentukan oleh `backend/appsettings.json`:

```json
"Database": {
  "Engine": "sqlite",
  "ConnectionStrings": {
    "Sqlite": "Data Source=musashi_wms_app.db"
  }
}
```

File SQLite disimpan relatif terhadap content root project backend. File `musashi_wms.db` yang lama tidak digunakan oleh konfigurasi default.

### PostgreSQL

Ubah engine menjadi `postgres` atau `postgresql`, lalu sesuaikan connection string:

```json
"Database": {
  "Engine": "postgres",
  "ConnectionStrings": {
    "Postgres": "Host=127.0.0.1;Port=5432;Database=musashi_wms;Username=postgres;Password=postgres"
  }
}
```

Konfigurasi database juga dapat dioverride melalui environment variable:

```powershell
$env:Database__Engine = "postgres"
dotnet run
```

Untuk PostgreSQL, buat database terlebih dahulu dan pastikan PostgreSQL dapat diakses oleh backend.

---

## Akun dan Peran

### Akun bootstrap

| Username | Password | Role |
| --- | --- | --- |
| `admin` | `Admin123!` | `super_admin` |

Segera ubah password default sebelum aplikasi dipakai secara bersama atau dipublikasikan.

### Peran yang tersedia

| Role | Akses utama |
| --- | --- |
| `super_admin` | Akses penuh, termasuk Purchase Approval |
| `warehouse_admin` | Memeriksa SPB, mengajukan Purchase Request, mencatat penerimaan barang, serta mengelola warehouse, aset, maintenance, inventaris, dan laporan |
| `warehouse_staff` | Mengajukan SPB, memantau status, dan mengonfirmasi serah terima stok |

Otorisasi final tetap diverifikasi oleh backend melalui `RolePermissionAttribute`. Perubahan pada menu frontend tidak boleh dianggap sebagai kontrol keamanan.

---

## Endpoint API

| Area | Endpoint utama |
| --- | --- |
| Autentikasi | `POST /api/auth/login`, `POST /api/auth/refresh`, `POST /api/auth/logout`, `GET/PATCH /api/auth/me`, `POST /api/auth/change-password` |
| Pengguna | `GET/POST /api/users`, `GET/PUT/PATCH/DELETE /api/users/{id}` |
| Warehouse | `GET/POST /api/warehouses`, `GET/PUT/PATCH/DELETE /api/warehouses/{id}` |
| Zona | `GET/POST /api/zones`, `GET/PUT/PATCH/DELETE /api/zones/{id}` |
| Aset | `GET/POST /api/assets`, `GET/PUT/PATCH/DELETE /api/assets/{id}`, `GET /api/assets/{id}/history` |
| Kategori aset | `GET/POST /api/asset-categories`, `GET/PUT/PATCH/DELETE /api/asset-categories/{id}` |
| SPB / Stock Request | `GET/POST /api/stock-requests`, `GET /api/stock-requests/{id}`, `GET /api/stock-requests/{id}/pdf`, `POST /api/stock-requests/{id}/check-stock`, `POST /api/stock-requests/{id}/items/{itemId}/ready`, `POST /api/stock-requests/{id}/items/{itemId}/handover`, `POST /api/stock-requests/{id}/items/{itemId}/purchase-request` |
| Purchase Request | `GET /api/purchase-requests`, `GET /api/purchase-requests/{id}`, `POST /api/purchase-requests/{id}/approve`, `/reject`, `/retry-email`, `/receive` |
| Aturan stok kategori | `GET /api/stock-rules/categories`, `PUT /api/stock-rules/categories`, `GET /api/stock-rules/audits` |
| Request PO lama | GET dan pengelolaan data historis `/api/pre-orders` tetap tersedia; pembuatan PO langsung dan approval lama mengembalikan HTTP 410 agar SPB tidak dapat dilewati. |
| Lampiran/riwayat pre-order lama | `/api/pre-orders/{id}/attachments` dan `/api/pre-orders/{id}/history` |
| Work order (kompatibilitas) | Data dan endpoint work order maintenance lama tetap tersedia; pembuatan PO langsung tidak lagi didukung. |
| Purchase Order | `GET /api/purchase-orders/{id}/pdf` (Super Admin/Warehouse Admin), `GET /api/purchase-orders/verify/{token}`, `POST /api/purchase-orders/verify/{token}/document` |
| Maintenance | `GET/POST /api/maintenance/plans`, `GET/PUT/PATCH/DELETE /api/maintenance/plans/{id}` |
| Jadwal maintenance | `GET /api/maintenance/plans/calendar`, `GET /api/maintenance/plans/reminders` |
| Maintenance history | `GET/POST /api/maintenance/histories`, `GET /api/maintenance/histories/{id}` |
| Inventaris | `GET/POST /api/inventory/items`, `GET/PUT/PATCH/DELETE /api/inventory/items/{id}` |
| Pergerakan stok | `GET/POST /api/inventory/movements`, `GET /api/inventory/movements/{id}` |
| Dashboard | `GET /api/dashboard/stats`, `GET /api/dashboard/activity` |
| Laporan | `GET /api/reports/{slug}?warehouse=&date_from=&date_to=&export=pdf\|xlsx` |
| Notifikasi | `GET /api/notifications`, `GET /api/notifications/{id}`, `POST /api/notifications/{id}/read`, `POST /api/notifications/read-all`; notifikasi transaksi menyertakan tautan tujuan |
| External API | `GET /api/external-data/status`, `GET /api/external-data/collections`, `POST /api/external-data/reload` |

Saat startup, backend mengganti nama tabel lama `work_orders`, `work_order_attachments`, dan `work_order_logs` menjadi tabel `pre_orders` tanpa menghapus datanya.
Workflow SPB dan pembelian menggunakan tabel `stock_requests`, `stock_request_items`, `stock_request_logs`, `purchase_requests`, `purchase_approvals`, `purchase_request_logs`, dan `supplier_email_logs`. Aturan stok kategori disimpan pada `category_stock_rules`; setiap perubahan massal tercatat pada `stock_rule_audits`. PDF PO yang disetujui, token verifikasi, dan SHA-256 disimpan pada `purchase_requests`. Skema baru dibuat atau ditambahkan saat startup pada SQLite atau PostgreSQL.

Parameter pagination dan pencarian umum mengikuti helper backend dan dapat mencakup `search`, `ordering`, `page`, `page_size`, serta filter seperti `warehouse`, `role`, `is_active`, atau filter spesifik masing-masing endpoint.

Slug laporan yang tersedia:

- `assets`
- `maintenance`
- `work-orders`
- `inventory`
- `stock-movements`
- `asset-downtime`

---

## Konfigurasi Tambahan

### External database API

Konfigurasi sumber data eksternal berada di `backend/appsettings.json`:

```json
"ExternalDatabaseApi": {
  "Url": "https://jsonconsole.com/api/large-5mb.json",
  "Enabled": true,
  "TimeoutSeconds": 300
}
```

Saat startup, backend mencoba memuat dan menyimpan data eksternal ke database. Status dan koleksi yang tersedia dapat diperiksa melalui endpoint external-data.

### SMTP untuk email supplier setelah Purchase Approval

Host Gmail, port, dan SSL sudah dikonfigurasi di `backend/appsettings.json`. Alamat pengirim dan kredensial cukup disimpan satu kali melalui ASP.NET Core User Secrets:

```powershell
cd backend
dotnet user-secrets set "SupplierEmail:Smtp:From" "alamat-gmail-anda@gmail.com"
dotnet user-secrets set "SupplierEmail:Smtp:Username" "alamat-gmail-anda@gmail.com"
dotnet user-secrets set "SupplierEmail:Smtp:Password" "app-password-gmail"
```

Gunakan **App Password Gmail**, bukan password login Gmail biasa. Aktifkan verifikasi 2 langkah pada akun Gmail, buat App Password, lalu masukkan nilainya pada perintah terakhir.

Saat Super Admin menyetujui Purchase Request, backend membuat PDF PO dengan QR verifikasi dan melampirkannya pada email supplier. Isi `PurchaseOrder:VerificationBaseUrl` dengan URL publik frontend yang dapat diakses supplier (contoh development `http://localhost:5173/`). Sesuaikan informasi perusahaan berikut di `backend/appsettings.json` atau lewat environment variable sebelum production:

```json
"PurchaseOrder": {
  "CompanyName": "Musashi Warehouse Management",
  "CompanyAddress": "",
  "CompanyEmail": "",
  "CompanyPhone": "",
  "VerificationBaseUrl": "https://wms.example.com/"
}
```

Alamat dan kontak perusahaan hanya tampil jika nilainya dikonfigurasi. Supplier dapat memindai QR untuk melihat status approval dan integritas PDF; halaman verifikasi juga menyediakan unggahan PDF untuk membandingkan checksum SHA-256. Pastikan frontend dan API di-host pada domain HTTPS yang dapat diakses publik.

Setelah disimpan, jalankan aplikasi seperti biasa:

```powershell
cd backend
dotnet run
```

Konfigurasi rahasia User Secrets hanya digunakan saat development. Jangan menyimpan password SMTP atau secret JWT ke source control. Untuk deployment, gunakan environment variable atau secret manager platform hosting.

### JWT

Durasi token dapat disesuaikan di `appsettings.json`:

```json
"Jwt": {
  "SecretKey": "ganti-dengan-secret-production",
  "Issuer": "musashi-wms",
  "Audience": "musashi-wms-client",
  "AccessTokenMinutes": 30,
  "RefreshTokenDays": 1
}
```

Frontend menyimpan access token di memori dan refresh token di `sessionStorage`. Refresh token diputar saat diperbarui dan dicabut saat logout.

---

## Build Production

### Backend

```powershell
cd backend
dotnet publish -c Release -o publish
```

### Frontend

```powershell
cd frontend
npm run build
npm run preview
```

Berkas build frontend berada di `frontend/dist`.
