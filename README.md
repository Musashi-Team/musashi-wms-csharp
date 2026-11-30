# 🏭 MUSASHI WMS — Warehouse Maintenance System

![React](https://img.shields.io/badge/Frontend-React_%2B_Vite_%2B_Tailwind-38BDF8?style=flat-square&logo=react&logoColor=white)
![.NET](https://img.shields.io/badge/Backend-.NET_10_%2B_EF_Core_%2B_JWT-512BD4?style=flat-square&logo=dotnet&logoColor=white)
![C#](https://img.shields.io/badge/Language-C%23-239120?style=flat-square&logo=csharp&logoColor=white)
![Node.js](https://img.shields.io/badge/Node.js-18%2B-339933?style=flat-square&logo=nodedotjs&logoColor=white)

Sistem manajemen pemeliharaan aset dan inventaris gudang (*Warehouse Maintenance System*) berbasis web full-stack. Dibangun menggunakan **React + Vite + Tailwind CSS + Recharts** pada sisi *frontend*, serta **ASP.NET Core (.NET 10) Web API + Entity Framework Core + JWT Bearer** pada sisi *backend*.

---

## 📑 Daftar Isi

- [Struktur Proyek](#-struktur-proyek)
- [1. Menjalankan Backend](#1--menjalankan-backend)
- [2. Menjalankan Frontend](#2--menjalankan-frontend)
- [3. Akun Demo](#3--akun-demo)
- [4. Data & Logika Dashboard](#4--data--logika-dashboard)
- [5. Hak Akses (RBAC)](#5--hak-akses-rbac)
- [6. Endpoint API Utama](#6--endpoint-api-utama)
- [7. Catatan Keamanan & Deployment](#7--catatan-keamanan--deployment)
- [8. Catatan Arsitektur & Spesifikasi](#8--catatan-arsitektur--spesifikasi)

---

## 📁 Struktur Proyek

```text
musashi-wms-C#/
├── backend-dotnet/           # Backend ASP.NET Core (.NET 10) Web API
│   ├── Common/               # Helper (DTO mapper, pagination, controller helper, RBAC attribute)
│   ├── Controllers/          # REST API Controllers (Auth, Users, Warehouses, Assets, WO, dll.)
│   ├── Data/                 # EF Core DbContext (WmsDbContext) & Seed Data
│   ├── Dtos/                 # Request & Response Data Transfer Objects
│   ├── media/                # Direktori berkas unggahan (foto aset & lampiran work order)
│   ├── Models/               # Entity Models (User, Warehouse, Asset, WorkOrder, Inventory, dll.)
│   ├── Properties/           # launchSettings.json (URL: http://127.0.0.1:8000)
│   ├── Services/             # Layanan bisnis (WmsBusinessService) & JWT Token Service
│   ├── appsettings.json      # Konfigurasi database (SQLite/Postgres), JWT, CORS, dsb.
│   ├── MusashiWms.Api.csproj # Definisi proyek & dependensi NuGet (.NET 10)
│   └── Program.cs            # Entry point aplikasi, dependency injection, & middleware
└── frontend/                 # Frontend React SPA
    └── src/
        ├── api/              # Konfigurasi Axios client (JWT interceptor & auto-refresh token)
        ├── context/          # State global: Auth, Facility (warehouse aktif), Toast
        ├── components/       # Komponen UI: Sidebar, Navbar, SummaryCard, DataTable, Modal, dll.
        └── pages/            # Halaman modul: Dashboard, Assets, WorkOrders, Maintenance, Inventory, Reports, Users
```

---

## 1. ⚙️ Menjalankan Backend

**Prasyarat:** .NET SDK `10.0+`

### Menggunakan SQLite (Default)

Database SQLite persisten (`musashi_wms_app.db` di folder content root backend) serta satu akun bootstrap Super Admin akan diinisialisasi saat aplikasi pertama kali dijalankan. File lama `musashi_wms.db` tidak digunakan atau diubah.

```bash
cd backend

# Menjalankan backend (otomatis restore, build, membuat database, dan seed akun bootstrap)
dotnet run
```

Aplikasi backend akan berjalan di **`http://127.0.0.1:8000`**.

#### Perintah Opsi Tambahan (CLI Flags):
* **Hapus seluruh data database aktif dan seed ulang:**
  ```bash
  dotnet run -- --seed-reset
  ```
* **Hanya Jalankan Seeding (tanpa menyalakan server web):**
  ```bash
  dotnet run -- --seed-only
  ```

### Data External API

Backend membaca URL pada `ExternalDatabaseApi:Url` saat startup. Waktu unduh dan parsing diatur oleh `ExternalDatabaseApi:TimeoutSeconds` (default 120 detik). Data object `product` diimpor ke Inventory pada warehouse aktif pertama; collection API ditampilkan dengan nama kolom dan field asli. Pada halaman Assets, dropdown collection mengganti isi satu tabel (termasuk aset yang tersimpan); collection `org`, `organization`, atau `user` tidak digunakan untuk membuat akun atau role. Form tambah aset memakai schema product API yang tersedia. Status pemuatan dapat diperiksa melalui `GET /api/external-data/status/`.

### Email Persetujuan Request PO

Checkbox approval Super Admin mengirim detail PO ke alamat email yang diisi pada Request PO. Approval hanya mengubah status menjadi `approved` setelah email berhasil dikirim. Atur konfigurasi SMTP berikut di PowerShell sebelum menjalankan backend:

```powershell
$env:SupplierEmail__Smtp__Host = "smtp.gmail.com"
$env:SupplierEmail__Smtp__Port = "587"
$env:SupplierEmail__Smtp__From = "wms@example.com"
$env:SupplierEmail__Smtp__Username = "wms@example.com"
$env:SupplierEmail__Smtp__Password = "password-aplikasi"
dotnet run
```

Username dan password boleh dihilangkan jika server SMTP tidak memakai autentikasi. Jangan simpan kredensial SMTP di source control. Status PO berubah menjadi `approved` hanya setelah email berhasil dikirim.

### Menggunakan PostgreSQL (Opsional)

Pastikan database `musashi_wms` sudah dibuat terlebih dahulu di PostgreSQL (`createdb musashi_wms`).

Ubah nilai `Database:Engine` di `appsettings.json` menjadi `"postgres"`, atau atur melalui *environment variable*:

```bash
# Windows PowerShell
$env:DB_ENGINE="postgres"
dotnet run

# Linux / macOS / Bash
DB_ENGINE=postgres dotnet run
```

Konfigurasi koneksi PostgreSQL dapat disesuaikan di `appsettings.json`:
```json
"Database": {
  "Engine": "postgres",
  "ConnectionStrings": {
    "Postgres": "Host=127.0.0.1;Port=5432;Database=musashi_wms;Username=postgres;Password=postgres"
  }
}
```

* **Dokumentasi API (Swagger UI):** `http://127.0.0.1:8000/api/docs/`
* **Skema OpenAPI JSON:** `http://127.0.0.1:8000/api/schema/v1.json`

---

## 2. 💻 Menjalankan Frontend

**Prasyarat:** Node.js `18+`

```bash
cd frontend
npm install
npm run dev
```

Aplikasi frontend akan berjalan di **`http://localhost:5173`**.

> **Catatan:** Vite sudah dikonfigurasi untuk mem-*proxy* permintaan `/api` dan `/media` langsung ke `http://127.0.0.1:8000`. Pastikan server *backend* sudah berjalan terlebih dahulu.

---

## 3. 🔑 Akun Demo

Saat database pertama kali diinisialisasi, sistem secara otomatis membuat akun Super Admin bawaan:

| Username | Password | Role | Keterangan |
| :--- | :--- | :--- | :--- |
| `admin` | `Admin123!` | **Super Admin** | Akses penuh ke seluruh fitur dan pengaturan sistem |

> 💡 **Informasi Pengguna Tambahan:**
> Pengguna lain (*Warehouse Admin*, *Maintenance Supervisor*, *Technician*, *Warehouse Staff*) dapat ditambahkan langsung oleh Super Admin melalui antarmuka **Manajemen Pengguna** (*Users*) pada menu navigasi.
>
> ⚠️ **Peringatan Keamanan:** Segera ubah kata sandi akun `admin` bawaan sebelum aplikasi digunakan pada lingkungan *staging* maupun *production*.

---

## 4. 📊 Data & Logika Dashboard

Seluruh metrik dan grafik pada dashboard dihitung secara *real-time* dari database melalui controller `DashboardController` (`/api/dashboard/stats/` dan `/api/dashboard/activity/`).

### Rumus Kartu Ringkasan Stok Inventaris:

| Kartu Ringkasan | Rumus Perhitungan |
| :--- | :--- |
| **Minimum Stock** | Jumlah item dengan kondisi `quantity <= min_stock` |
| **Maximum Stock** | Jumlah item dengan kondisi `quantity > max_stock` |
| **Re-Order Level** | Jumlah item dengan kondisi `quantity <= re_order_level` |
| **Re-Order Quantity** | Total nilai *re-order quantity* dari seluruh item yang berada pada status *Re-Order Level* |

---

## 5. 🛡️ Hak Akses (RBAC)

Seluruh pengguna yang telah terautentikasi memiliki hak **baca (read)**. Hak **tulis (write)** divalidasi di backend menggunakan atribut `[RoleAuthorize(...)]` (`Common/RoleAuthorizeAttribute.cs`) dan direfleksikan pada antarmuka frontend (`frontend/src/utils/permissions.js`).

| Modul / Fitur | Super Admin | Warehouse Admin | Supervisor | Technician | Staff |
| :--- | :---: | :---: | :---: | :---: | :---: |
| Manajemen User & Role | ✔ | — | — | — | — |
| Manajemen Warehouse & Zona | ✔ | ✔ | — | — | — |
| Aset *(Tambah / Edit)* | ✔ | ✔ | ✔ | — | — |
| Aset *(Hapus)* | ✔ | ✔ | — | — | — |
| Work Order *(Buat / Edit / Hapus)* | ✔ | ✔ | ✔ | — | — |
| Work Order *(Status, Catatan, Upload)* | ✔ | ✔ | ✔ | *Hanya WO miliknya* | — |
| Maintenance Plan | ✔ | ✔ | ✔ | *Catat selesai* | — |
| Inventory & Stock Movement | ✔ | ✔ | — | — | ✔ |

---

## 6. 🔌 Endpoint API Utama

Seluruh endpoint daftar (*list*) mendukung parameter kueri pencarian, filter, dan pagination standar: `?search=`, `?ordering=`, `?page=&page_size=`, serta `?warehouse=`.

* **Autentikasi (`/api/auth`):**
  * `POST /api/auth/login/` — Login dengan username/password, mengembalikan Access Token & Refresh Token.
  * `POST /api/auth/refresh/` — Memperbarui Access Token menggunakan Refresh Token aktif.
  * `POST /api/auth/logout/` — Menghapus Refresh Token aktif dari database.
  * `GET /api/auth/me/` — Profil pengguna yang sedang aktif login.
  * `POST /api/auth/change-password/` — Mengubah kata sandi pengguna.
* **Manajemen Pengguna (`/api/users`):**
  * `GET/POST /api/users/` | `GET/PUT/PATCH/DELETE /api/users/{id}/`
  * `GET /api/users/roles/` — Daftar role yang tersedia.
* **Master Data & Lokasi (`/api/warehouses`, `/api/zones`):**
  * `GET/POST /api/warehouses/` | `GET/PUT/PATCH/DELETE /api/warehouses/{id}/`
  * `GET/POST /api/zones/` | `GET/PUT/PATCH/DELETE /api/zones/{id}/`
* **Manajemen Aset (`/api/assets`, `/api/asset-categories`):**
  * `GET/POST /api/assets/` *(ID aset otomatis terformat, e.g. `AST-0001`)*
  * `GET/PUT/PATCH/DELETE /api/assets/{id}/`
  * `GET /api/assets/{id}/history/` — Riwayat pemeliharaan & work order terkait aset.
  * `GET/POST /api/asset-categories/` | `GET/PUT/PATCH/DELETE /api/asset-categories/{id}/`
* **Work Order (`/api/work-orders`):**
  * `GET/POST /api/work-orders/` | `GET/PUT/PATCH/DELETE /api/work-orders/{id}/`
  * `POST /api/work-orders/{id}/attachments/` — Unggah lampiran foto/dokumen WO.
  * `GET /api/work-orders/{id}/history/` — Audit trail / riwayat log perubahan WO.
* **Pemeliharaan / Maintenance (`/api/maintenance`):**
  * `GET/POST /api/maintenance/plans/` | `GET/PUT/PATCH/DELETE /api/maintenance/plans/{id}/`
  * `GET /api/maintenance/plans/calendar/` — Jadwal kalender pemeliharaan.
  * `GET /api/maintenance/plans/reminders/` — Pengingat jadwal pemeliharaan mendatang.
  * `POST /api/maintenance/plans/{id}/generate-work-order/` — Buat WO otomatis dari plan.
  * `POST /api/maintenance/plans/{id}/complete/` — Catat penyelesaian plan & perbarui riwayat.
  * `GET /api/maintenance/histories/` — Log riwayat pemeliharaan selesai.
* **Inventaris & Stok (`/api/inventory`):**
  * `GET/POST /api/inventory/items/` | `GET/PUT/PATCH/DELETE /api/inventory/items/{id}/`
  * `GET/POST /api/inventory/movements/` — Pencatatan pergerakan stok (*IN*, *OUT*, *ADJUSTMENT*).
* **Notifikasi (`/api/notifications`):**
  * `GET /api/notifications/` | `POST /api/notifications/{id}/read/` | `POST /api/notifications/mark-all-read/`
* **Dashboard & Pelaporan (`/api/dashboard`, `/api/reports`):**
  * `GET /api/dashboard/stats/` — Ringkasan metrik status aset, WO, dan inventaris.
  * `GET /api/dashboard/activity/?period=weekly|monthly|yearly` — Data chart tren aktivitas.
  * `GET /api/reports/{assets|maintenance|work-orders|inventory|stock-movements|asset-downtime}/?export=pdf|xlsx` — Laporan data tabular dengan fitur ekspor berkas PDF & Excel.

---

## 7. 🔒 Catatan Keamanan & Deployment

* **Manajemen Token:** *Access Token* disimpan pada *in-memory state* aplikasi frontend, sedangkan *Refresh Token* disimpan pada `sessionStorage` dengan rotasi token dan pencatatan blacklist saat logout.
* **Format Penamaan JSON (Snake Case):** Serializer JSON pada .NET API dikonfigurasikan dengan `JsonNamingPolicy.SnakeCaseLower` (`snake_case`) sehingga kompatibel penuh dengan klien frontend tanpa perlu adaptasi format payload.
* **Berkas Unggahan (Media):** Foto aset dan lampiran work order disimpan di dalam folder `backend-dotnet/media/` dan dilayani secara statis melalui middleware ASP.NET Core pada rute `/media/*`.
* **Ekspor Dokumen:**
  * **PDF:** Dibuat secara native di backend menggunakan pustaka **QuestPDF**.
  * **Excel (XLSX):** Dihasilkan menggunakan pustaka **ClosedXML**.
* **Langkah Build & Publikasi:**
  * **Backend (.NET):**
    ```bash
    dotnet publish -c Release -o ./publish
    ```
  * **Frontend (React):**
    ```bash
    npm run build
    # Berkas hasil build siap disajikan di folder frontend/dist
    ```

---

## 8. 📝 Catatan Arsitektur & Spesifikasi

* **Dual Database Support:** Entity Framework Core mendukung peralihan mulus antara **SQLite** (untuk kemudahan development lokal tanpa dependensi eksternal) dan **PostgreSQL** (untuk performa tinggi di lingkungan produksi).
* **Auto Overdue Check:** Status Work Order yang melewati batas waktu jatuh tempo (*Overdue*) dievaluasi secara dinamis saat data diambil melalui business service, memastikan status selalu akurat secara *real-time*.
* **Audit Trail Log:** Setiap perubahan status, penugasan teknisi, dan catatan pengerjaan pada Work Order dicatat secara otomatis ke tabel `work_order_logs`.
