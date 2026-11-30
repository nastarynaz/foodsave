# FOODSAVE

FoodSave merupakan aplikasi desktop berbasis **C#** dengan teknologi **Windows Presentation Foundation (WPF)** yang membantu pengguna mengelola stok bahan makanan, memantau masa kedaluwarsa, dan memperoleh rekomendasi resep berdasarkan bahan yang tersedia. Aplikasi ini menggunakan **PostgreSQL** sebagai basis data utama.

FoodSave dikembangkan untuk membantu mengurangi **food waste (limbah makanan)** di lingkungan rumah tangga dan mahasiswa kos. Dengan pengelolaan stok yang lebih terstruktur, pengguna dapat memanfaatkan bahan makanan secara optimal sebelum rusak atau kedaluwarsa, sekaligus mendukung upaya **Climate Action** melalui pengurangan limbah makanan.

## Kelompok FoodSave

**Ketua Kelompok** :
 **Javier Yazid Janadi (24/545752/TK/60737)** – Software Architect

**Anggota 1**   :
 **Muhammad Khoirunas (24/533373/TK/59083)** – Backend Developer

**Anggota 2**   :
 **Faiz Gymnastiar Wibawa (24/537851/TK/59634)** – Frontend Developer

## Tema

### Climate Action

## Deskripsi Singkat

FoodSave membantu pengguna mengurangi pemborosan makanan dengan menyediakan sistem pencatatan dan pengelolaan stok bahan makanan. Pengguna dapat menyimpan informasi mengenai makanan yang dimiliki, jumlah stok, tanggal pembelian, dan tanggal kedaluwarsa.

Aplikasi juga memberikan **pengingat makanan yang mendekati masa kedaluwarsa** serta menyediakan **rekomendasi resep berdasarkan bahan makanan yang tersedia**. Dengan fitur tersebut, pengguna dapat memanfaatkan bahan makanan secara lebih optimal sebelum rusak atau terbuang.

FoodSave juga menyediakan riwayat penggunaan bahan makanan serta statistik makanan yang digunakan dan terbuang untuk membantu pengguna memantau pola konsumsi dan pemborosan makanan.

## Fitur Aplikasi

### MVP (Minimum Viable Product)

Fitur yang menjadi target pengembangan awal FoodSave meliputi:

* Registrasi dan login pengguna.
* Pencatatan stok bahan makanan.
* Tambah, ubah, hapus, dan lihat data makanan (CRUD).
* Penyimpanan tanggal pembelian dan tanggal kedaluwarsa.
* Notifikasi atau pengingat makanan yang mendekati masa kedaluwarsa.
* Rekomendasi resep berdasarkan bahan makanan yang tersedia.
* Penyimpanan data menggunakan PostgreSQL.

### Fitur Utama

* **Dashboard** — Menampilkan ringkasan stok makanan.
* **Manajemen Stok** — Mengelola data bahan makanan yang dimiliki pengguna.
* **Pengingat Kedaluwarsa** — Memberikan informasi mengenai makanan yang mendekati masa kedaluwarsa.
* **Kategori Makanan** — Mengelompokkan makanan berdasarkan kategorinya.
* **Rekomendasi Resep** — Memberikan rekomendasi resep berdasarkan bahan makanan yang tersedia.
* **Riwayat Penggunaan** — Mencatat penggunaan bahan makanan.
* **Statistik** — Menampilkan jumlah makanan yang digunakan dan makanan yang terbuang.
* **Pencarian dan Penyaringan** — Memudahkan pengguna menemukan data makanan tertentu.

## Teknologi yang Digunakan

| Teknologi         | Kegunaan                                                      |
| ----------------- | ------------------------------------------------------------- |
| **C#**            | Bahasa pemrograman utama aplikasi                             |
| **WPF**           | Framework untuk membangun antarmuka desktop                   |
| **PostgreSQL**    | Sistem manajemen basis data                                   |
| **TheMealDB API** | Menyediakan rekomendasi resep berdasarkan bahan yang tersedia |

FoodSave menggunakan **TheMealDB API** sebagai layanan web pihak ketiga untuk menyediakan rekomendasi resep sehingga bahan makanan yang tersedia dapat dimanfaatkan secara lebih optimal.

## Mengelola data

| Area | Aksi di FoodSave |
| --- | --- |
| Stok bahan | Tambah, cari, ubah, dan arsipkan bahan. Buka **Lihat arsip** untuk memulihkan bahan beserta stoknya. |
| Riwayat penggunaan | Catat pemakaian atau pembuangan dari menu Stok. Di **Riwayat & Statistik**, gunakan **Koreksi** untuk menyesuaikan jumlah atau status, atau **Batalkan** untuk menghapus catatan dan mengembalikan unitnya ke stok. |
| Profil | Buat akun dari layar masuk. Ubah nama, email, atau kata sandi di **Profil**. Penghapusan akun meminta kata sandi saat ini dan menghapus stok serta riwayat akun tersebut. |
| Riwayat resep | Membuka detail resep mencatat akses. Hapus entri dari tab **Resep yang Dibuka**. Nama resep dan waktu akses berasal dari resep dan aktivitas yang tercatat. |

Untuk demo resep, siapkan stok aktif **Telur**, **Bayam**, dan **Beras**. Buka **Rekomendasi Resep → Cari rekomendasi**, lalu buka salah satu hasil. FoodSave mengambil kandidat dan detail dari TheMealDB, membandingkan bahannya dengan stok, serta menyimpan akses resep di PostgreSQL. Bagian **Resep yang Dibuka** menampilkan hasil pencatatan itu. Koneksi internet diperlukan untuk mencari resep baru.

## Pratinjau desktop di macOS

Proyek Avalonia memakai .NET 8 dan menampilkan panel stok serta detail resep dari TheMealDB. Jalankan dari folder repository:

```sh
dotnet run --project FoodSave.Avalonia/FoodSave.Avalonia.csproj
```

Pratinjau ini menyimpan akun dan stok di berkas JSON lokal. Untuk build pengumpulan dengan PostgreSQL atau Supabase, jalankan proyek WPF di Windows.

## Menjalankan Aplikasi

Konfigurasi Supabase dapat diisi di file `.env` pada folder utama `foodsave`. Untuk checkout baru, salin `.env.example` menjadi `.env`, kemudian isi connection string PostgreSQL dari konfigurasi Supabase. Jalankan perintah dari folder `foodsave` agar file terbaca. Environment variable `FOODSAVE_CONNECTION_STRING` yang sudah diatur tetap memiliki prioritas. File `.env` tidak ikut Git dan tidak disalin otomatis ke output build.

Implementasi MVP tersedia sebagai proyek WPF di `FoodSave.csproj`. Siapkan **Windows**, **.NET 8 SDK**, dan **PostgreSQL**. Buat database kosong, lalu atur connection string melalui environment variable `FOODSAVE_CONNECTION_STRING`, misalnya:

```powershell
$env:FOODSAVE_CONNECTION_STRING = "Host=localhost;Port=5432;Database=foodsave;Username=foodsave;Password=YOUR_PASSWORD"
dotnet run --project FoodSave.csproj
```

Aplikasi membuat tabel saat pertama dijalankan menggunakan `Database/schema.sql`. Pengguna database perlu izin membuat tabel dan indeks. Jangan menyimpan password database dalam source code. Untuk penggunaan TheMealDB di produksi, atur `FOODSAVE_MEALDB_KEY` dengan key yang sesuai; tanpa variabel ini aplikasi memakai test key `1`.

Pengujian aturan stok, status kedaluwarsa, dan hashing kata sandi:

```powershell
dotnet run --project FoodSave.Tests/FoodSave.Tests.csproj
```

Untuk turut menguji transaksi dan isolasi antar pengguna, siapkan **database PostgreSQL khusus pengujian** lalu atur `FOODSAVE_TEST_CONNECTION_STRING` sebelum menjalankan perintah tersebut. Tes integrasi membuat dua akun sementara dan menghapusnya kembali setelah selesai.

Alur utama: daftar atau masuk → tambah bahan pada tab Stok → lihat prioritas di Dashboard → catat penggunaan atau pembuangan → cari resep → lihat Riwayat & Statistik. Data stok yang dihapus diarsipkan agar riwayat pemakaiannya tetap tersimpan. Jumlah pada statistik menggunakan unit stok, bukan berat atau nilai emisi.

## Implementasi Modul 10 (Minimum Viable Product)

- **Layanan web tambahan:** **MyMemory** menerjemahkan nama bahan berbahasa Indonesia sebelum mencari resep di TheMealDB, sekaligus menerjemahkan langkah resep ke bahasa Indonesia (`Services/TranslationService.cs`). **ntfy** mengirim pengingat kedaluwarsa ke HP (`Services/NotificationService.cs`, tombol *Kirim pengingat ke HP* di Dashboard).
- **Pengingat otomatis terjadwal:** FoodSave menjadwalkan notifikasi di server ntfy untuk setiap bahan, dikirim **H-2 pukul 08.00** (bisa diatur lewat `Ntfy:RemindDaysBefore` dan `Ntfy:RemindHour`, `Services/ScheduledReminderService.cs`). Notifikasi tetap terkirim walaupun FoodSave ditutup. Karena ntfy.sh hanya bisa menjadwalkan maksimal 3 hari ke depan, buka FoodSave minimal sekali tiap beberapa hari agar jadwal berikutnya tersinkron.
- **Konfigurasi sederhana:** pengaturan dibaca dari `appsettings.json` di samping `FoodSave.exe` (`Services/AppSettings.cs`). Contohnya ada di `appsettings.example.json`. Environment variable lama tetap berlaku.
- **Pengemasan:** `dotnet publish FoodSave.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish/FoodSave` menghasilkan satu `FoodSave.exe` yang tidak membutuhkan .NET terpasang.
- **Panduan instalasi, konfigurasi basis data, dan penggunaan:** [docs/PANDUAN_PENGGUNAAN.md](docs/PANDUAN_PENGGUNAAN.md).

## Implementasi Modul 9

Penerapan inheritance dan polymorphism pada fitur Pengingat Kedaluwarsa (`ExpiryReminder` dan `ExpiryReminderService.BuildReminders()`) serta penggunaan access modifier `public`, `private`, `protected`, dan `internal` dijelaskan di [docs/MODUL_9_WORKSHEET.md](docs/MODUL_9_WORKSHEET.md).

## Implementasi Modul 8

Untuk menjalankan SQL melalui Supabase SQL Editor atau pgAdmin, ikuti [panduan SQL Editor](docs/SQL_EDITOR.md). Gunakan `Database/schema.sql` untuk menyiapkan tabel, lalu `Database/modul8_sql_editor.sql` untuk demonstrasi stok dan riwayat dengan rollback data demo.

Laporan audit, penerapan encapsulation pada `FoodSaveRepository.RecordUsageAsync()`, transaksi PostgreSQL, hasil pengujian, dan checklist screenshot tersedia di [docs/MODUL_8_IMPLEMENTATION.md](docs/MODUL_8_IMPLEMENTATION.md).

Pada macOS, UI WPF tidak dapat dijalankan secara native. Build target Windows didukung oleh konfigurasi `EnableWindowsTargeting`, sedangkan pengujian service menggunakan runner console `net8.0`:

```bash
dotnet build FoodSave.csproj
dotnet run --project FoodSave.Tests/FoodSave.Tests.csproj
```

Untuk mewajibkan pengujian PostgreSQL, atur `FOODSAVE_TEST_CONNECTION_STRING` ke database khusus pengujian, lalu jalankan:

```bash
dotnet run --project FoodSave.Tests/FoodSave.Tests.csproj -- --require-database
```

Tanpa konfigurasi database, runner menampilkan `SKIP`; opsi `--require-database` mengembalikan exit code 1. Runner ini bukan proyek test framework, sehingga gunakan `dotnet run`, bukan `dotnet test`, untuk menjalankan pemeriksaan bisnis.

## Basis Data

FoodSave menggunakan PostgreSQL untuk menyimpan data aplikasi. Basis data terdiri dari beberapa tabel utama:

### User

Menyimpan informasi pengguna aplikasi.

* `UserID`
* `Nama`
* `Email`
* `PasswordHash` (disimpan sebagai PBKDF2-SHA256 dengan salt acak)

### FoodItem

Menyimpan informasi bahan makanan yang dimiliki pengguna.

* `FoodID`
* `UserID`
* `NamaMakanan`
* `Kategori`
* `Jumlah`
* `TanggalPembelian`
* `TanggalKedaluwarsa`
* `IsArchived` (stok yang dihapus tidak menghilangkan riwayat)

### UsageHistory

Menyimpan riwayat penggunaan bahan makanan.

* `HistoryID`
* `FoodID`
* `TanggalPenggunaan`
* `JumlahTerpakai`
* `StatusPenggunaan`

### RecipeHistory

Menyimpan riwayat akses terhadap rekomendasi resep.

* `RecipeID`
* `MealApiID`
* `NamaResep`
* `TanggalAkses`
* `UserID`

Struktur tabel tersebut mengikuti rancangan basis data yang telah ditentukan pada tahap brainstorming aplikasi.

## Class Diagram

Class Diagram digunakan untuk menggambarkan struktur kelas serta hubungan antarobjek dalam aplikasi FoodSave.

![Class Diagram of FoodSave](Assets/ClassDiagram.png)

## Pengembangan Lanjutan

Apabila waktu pengembangan memungkinkan, FoodSave dapat dikembangkan dengan beberapa fitur tambahan, antara lain:

* Pemindaian barcode produk untuk memasukkan data makanan secara otomatis.
* Perhitungan estimasi emisi karbon yang berhasil dikurangi karena berkurangnya food waste.
* Sistem target bulanan untuk mengurangi limbah makanan.
* Ekspor laporan ke dalam format PDF.
* Notifikasi melalui email.
* Grafik tren penggunaan dan pemborosan makanan.
* Sistem rekomendasi resep makanan khas Indonesia berdasarkan bahan yang tersedia.

## Aplikasi Sejenis

FoodSave memiliki konsep yang serupa dengan beberapa aplikasi manajemen makanan seperti **NoWaste, KitchenPal, dan Fridgely**, yang menyediakan fitur pengelolaan inventaris makanan dan pengingat masa kedaluwarsa.

Namun, FoodSave memiliki fokus yang lebih spesifik pada kebutuhan masyarakat Indonesia, khususnya **mahasiswa kos dan rumah tangga**, dengan menggabungkan manajemen stok, pengingat kedaluwarsa, serta rekomendasi resep berdasarkan bahan makanan yang tersedia.

## Tujuan

FoodSave dikembangkan dengan tujuan untuk:

1. Membantu pengguna mengelola persediaan makanan secara lebih terstruktur.
2. Mengurangi risiko makanan terlupakan atau melewati masa kedaluwarsa.
3. Membantu pengguna memanfaatkan bahan makanan yang tersedia melalui rekomendasi resep.
4. Mengurangi pemborosan makanan dan pengeluaran akibat makanan yang terbuang.
5. Mendukung **Climate Action** melalui pengurangan food waste.
