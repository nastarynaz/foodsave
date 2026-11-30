# Panduan Instalasi dan Penggunaan FoodSave

FoodSave adalah aplikasi desktop Windows untuk mencatat stok bahan makanan, memantau tanggal kedaluwarsa, mencari resep dari bahan yang ada, dan mengirim pengingat kedaluwarsa ke HP.

## 1. Kebutuhan

| Kebutuhan | Keterangan |
|---|---|
| Windows 10/11 64-bit | `FoodSave.exe` sudah membawa .NET 8, jadi tidak perlu memasang .NET terpisah |
| PostgreSQL 14+ (beserta pgAdmin 4) | Basis data aplikasi |
| Koneksi internet | Untuk resep (TheMealDB), terjemahan (MyMemory), dan notifikasi (ntfy) |
| Aplikasi **ntfy** di HP (opsional) | Android (Play Store / F-Droid) atau iOS (App Store), untuk menerima pengingat |

## 2. Isi paket `FoodSave_v1.0_win-x64.zip`

```
FoodSave/
├── FoodSave.exe                 aplikasi (satu file)
├── appsettings.example.json     contoh konfigurasi
├── Database/schema.sql          struktur tabel (dijalankan otomatis oleh aplikasi)
└── PANDUAN_PENGGUNAAN.md        dokumen ini
```

## 3. Menyiapkan basis data (sekali saja)

1. Buka **pgAdmin 4**, lalu masuk ke server PostgreSQL lokal.
2. Klik kanan **Databases → Create → Database…**, isi nama `foodsave`, lalu **Save**.
3. Tabel **tidak perlu dibuat manual**. Saat FoodSave pertama kali dibuka, aplikasi menjalankan `Database/schema.sql` dan membuat tabel `users`, `food_items`, `usage_history`, dan `recipe_history`.

> Pengguna PostgreSQL yang dipakai harus punya izin membuat tabel di database `foodsave`. Akun `postgres` bawaan sudah memenuhi syarat ini.

Alternatif lewat terminal:

```powershell
psql -U postgres -c "CREATE DATABASE foodsave;"
```

## 4. Konfigurasi aplikasi

1. Ekstrak zip, misalnya ke `C:\FoodSave`.
2. Salin `appsettings.example.json` menjadi **`appsettings.json`** di folder yang sama dengan `FoodSave.exe`.
3. Buka `appsettings.json` dengan Notepad, lalu isi:

```json
{
  "ConnectionStrings": {
    "FoodSave": "Host=localhost;Port=5432;Database=foodsave;Username=postgres;Password=PASSWORD_POSTGRES_ANDA"
  },
  "TheMealDB": { "ApiKey": "1" },
  "MyMemory":  { "Email": "" },
  "Ntfy": {
    "Server": "https://ntfy.sh",
    "Topic": "foodsave-namaanda-acak123"
  }
}
```

| Bagian | Wajib? | Keterangan |
|---|---|---|
| `ConnectionStrings:FoodSave` | **Wajib** | Sesuaikan `Username` dan `Password` dengan PostgreSQL Anda |
| `TheMealDB:ApiKey` | Tidak | `1` adalah test key publik TheMealDB |
| `MyMemory:Email` | Tidak | Kosong berarti kuota terjemahan 5.000 karakter per hari. Isi email agar menjadi 50.000 karakter per hari. Tanpa registrasi |
| `Ntfy:Topic` | Tidak | Nama topik notifikasi. Gunakan nama **acak yang sulit ditebak**, karena siapa pun yang tahu nama topik dapat membaca isinya. Kosongkan untuk menonaktifkan notifikasi |

> Untuk developer: nilai di atas juga bisa diberikan lewat environment variable `FOODSAVE_CONNECTION_STRING`, `FOODSAVE_MEALDB_KEY`, `FOODSAVE_MYMEMORY_EMAIL`, `FOODSAVE_NTFY_SERVER`, dan `FOODSAVE_NTFY_TOPIC`. Environment variable didahulukan daripada `appsettings.json`.

## 5. Menyiapkan notifikasi di HP (opsional)

1. Pasang aplikasi **ntfy** di HP.
2. Tekan **+ (Subscribe to topic)**, lalu masukkan nama topik yang **sama persis** dengan `Ntfy:Topic` di `appsettings.json`. Biarkan server tetap `ntfy.sh`.
3. Pengingat yang dikirim dari FoodSave akan muncul sebagai notifikasi.

> **Pengingat otomatis.** FoodSave menjadwalkan notifikasi di server ntfy untuk setiap bahan, dikirim **H-2 pukul 08.00** (bisa diatur lewat `Ntfy:RemindDaysBefore` dan `Ntfy:RemindHour`). Notifikasi tetap terkirim walaupun FoodSave ditutup. Karena ntfy.sh hanya bisa menjadwalkan maksimal 3 hari ke depan, buka FoodSave minimal sekali tiap beberapa hari agar jadwal berikutnya tersinkron.

## 6. Menggunakan FoodSave

1. **Daftar / Masuk.** Buka `FoodSave.exe`. Klik *Belum punya akun? Daftar*, isi nama, email, dan kata sandi (minimal 8 karakter), lalu **Daftar**. Berikutnya cukup **Masuk**.
2. **Tambah bahan.** Klik **+ Tambah bahan**, lalu isi nama bahan (boleh berbahasa Indonesia), kategori, jumlah, tanggal pembelian, dan tanggal kedaluwarsa. Setelah itu **Simpan**.
3. **Dashboard.** Menampilkan ringkasan stok dan tabel **Prioritas digunakan**, yaitu bahan yang sudah atau hampir kedaluwarsa (≤ 3 hari).
4. **Kirim pengingat ke HP.** Di Dashboard, klik **Kirim pengingat ke HP**. Daftar prioritas dikirim ke topik ntfy Anda.
5. **Stok.** Di tab ini Anda dapat mencari, memfilter kategori dan status, **Ubah** data, **Gunakan / Buang** (mencatat pemakaian atau pembuangan), dan **Hapus** (diarsipkan, riwayat tetap tersimpan).
6. **Resep.** Klik **Cari rekomendasi**. Nama bahan berbahasa Indonesia diterjemahkan otomatis ke bahasa Inggris oleh MyMemory (contoh: *Bawang Merah → shallot*), lalu dicarikan resepnya di TheMealDB. Pilih resep untuk melihat bahan yang sudah ada di stok, bahan tambahan, dan langkahnya. Klik **Terjemahkan langkah ke Bahasa Indonesia** untuk membaca langkah dalam bahasa Indonesia.
7. **Riwayat & Statistik.** Menampilkan jumlah bahan yang digunakan dan dibuang, serta resep yang pernah dibuka.
8. **Keluar.** Tombol **Keluar** di kanan atas.

## 7. Pemecahan masalah

| Pesan / gejala | Penyebab dan solusi |
|---|---|
| *Database belum siap: Koneksi database belum diatur…* | `appsettings.json` belum ada atau `ConnectionStrings:FoodSave` kosong. Lakukan langkah 4 |
| *Database belum siap: … password authentication failed* | Username atau password PostgreSQL salah |
| *Database belum siap: … database "foodsave" does not exist* | Database belum dibuat. Lakukan langkah 3 |
| *Database belum siap: … Failed to connect* | Service PostgreSQL belum berjalan. Jalankan lewat *Services* Windows atau pgAdmin |
| *Topik ntfy belum diatur…* | Isi `Ntfy:Topic`, lalu buka ulang FoodSave |
| *Gagal mengambil resep* / *Gagal mengirim notifikasi* | Tidak ada koneksi internet |
| *Gagal menerjemahkan…* | Tidak ada internet atau kuota harian MyMemory habis. Coba lagi besok atau isi `MyMemory:Email` |
| Windows SmartScreen memblokir `FoodSave.exe` | Klik **More info → Run anyway**. Aplikasi belum ditandatangani secara digital |

## 8. Layanan web yang digunakan

| Layanan | Fungsi di FoodSave | API key |
|---|---|---|
| [TheMealDB](https://www.themealdb.com/api.php) | Rekomendasi resep berdasarkan bahan | Test key `1` |
| [MyMemory](https://mymemory.translated.net/doc/spec.php) | Menerjemahkan nama bahan (ID → EN) dan langkah resep (EN → ID) | Tidak perlu |
| [ntfy](https://docs.ntfy.sh/publish/) | Push notification pengingat kedaluwarsa ke HP | Tidak perlu (cukup nama topik) |
