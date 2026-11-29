# Menjalankan SQL FoodSave pada SQL Editor

## Menyiapkan tabel

1. Pilih database PostgreSQL khusus pengujian. Pada Supabase, buka proyek yang sesuai lalu **SQL Editor → New query**. Pada pgAdmin, buka **Query Tool** untuk database tersebut.
2. Salin seluruh isi [Database/schema.sql](../Database/schema.sql), lalu jalankan dengan **Run/Execute**. Skrip membuat empat tabel dan indeks yang belum ada, tanpa menghapus data. Jika tabel sudah ada dengan struktur berbeda, periksa perbedaannya sebelum melanjutkan; skrip ini tidak memigrasikan kolom lama.
3. Buat query baru, salin [Database/modul8_sql_editor.sql](../Database/modul8_sql_editor.sql), lalu jalankan seluruh skrip sekaligus.

Skrip kedua memeriksa database aktif dan kolom tabel, membuat data demonstrasi dalam transaksi, membaca stok 10, menggunakan 2 unit, serta menampilkan stok akhir 8 dan satu riwayat. Akun demo mempunyai email acak dan tidak dapat dipakai login. Pada akhir skrip, `ROLLBACK` membatalkan data demo. Sequence ID tetap dapat bertambah; ini perilaku normal PostgreSQL.

Jika eksekusi gagal dan editor masih berada dalam transaksi gagal, jalankan `ROLLBACK;` sebelum mencoba lagi. Jangan menjalankan sebagian langkah perubahan tanpa BEGIN dan ROLLBACK-nya.

## Menghubungkan aplikasi C#

Menjalankan SQL menyiapkan tabel; koneksi aplikasi tetap perlu diatur melalui `FOODSAVE_CONNECTION_STRING`. Ambil host, port, database, username, dan password dari konfigurasi database sendiri. Untuk Supabase, gunakan kredensial PostgreSQL pada menu koneksi proyek, bukan anon key atau service-role key. Pilih SSL sesuai petunjuk pada [laporan implementasi](MODUL_8_IMPLEMENTATION.md).

## Pemeriksaan koneksi Supabase tanpa mengubah data

Sertifikat CA disimpan di `Database/supabase-ca.crt`. Pada `.env`, tambahkan `Root Certificate=<path-absolut-ke-sertifikat>` ke connection string dan pertahankan `SSL Mode=VerifyFull`. Sesuaikan path ketika berpindah komputer atau menjalankan UI di Windows.

Dari folder `foodsave`, jalankan:

```bash
dotnet run --project FoodSave.Tests/FoodSave.Tests.csproj -- --check-connection
```

Opsi ini hanya membuka koneksi dan membaca daftar tabel pada schema `public`. Tidak menjalankan inisialisasi skema, tidak membuat akun, dan tidak mengubah stok.

Pada macOS yang mengalami penolakan sertifikat melalui Npgsql/.NET meskipun OpenSSL berhasil memverifikasinya, pemeriksaan dapat dijalankan lewat runtime Linux di Docker. Aktifkan Docker Desktop, lalu:

```bash
dotnet build FoodSave.Tests/FoodSave.Tests.csproj
docker run --rm \
  --mount "type=bind,source=$PWD,target=$PWD,readonly" \
  --workdir "$PWD" \
  mcr.microsoft.com/dotnet/runtime:8.0 \
  dotnet FoodSave.Tests/bin/Debug/net8.0/FoodSave.Tests.dll --check-connection
```

Mount memakai path yang sama agar path absolut sertifikat pada `.env` tetap valid. UI WPF tetap dijalankan di Windows.

Pada 30 November 2026, `psql` berhasil membaca empat tabel Supabase dengan verifikasi TLS. Uji SQL terpisah menurunkan stok dari 10 menjadi 8, mencatat riwayat 2 unit, dan menolak pemakaian berlebih. Transaksi uji dibatalkan dengan `ROLLBACK`. Npgsql native macOS masih menolak sertifikat. Peluncuran UI WPF dan koneksi dari build Windows perlu diuji di Windows.

## Bukti worksheet

- Screenshot struktur empat tabel setelah `schema.sql` dijalankan.
- Screenshot query READ, UPDATE, dan INSERT dari skrip demonstrasi.
- Screenshot hasil stok akhir 8 dan riwayat penggunaan 2, atau pesan NOTICE keberhasilan jika editor hanya memperlihatkan pesan akhir.
- Screenshot hasil tes C# tetap diperlukan untuk membuktikan koneksi aplikasi; demonstrasi SQL ini melengkapi bukti tersebut.

Tidak ada password yang perlu dimasukkan dalam skrip SQL ini.

## Hasil validasi skrip

Kedua skrip telah dijalankan berurutan pada PostgreSQL 16 terisolasi tanggal 9 November 2026. Pembuatan tabel berhasil; stok berubah dari 10 menjadi 8 dan terbentuk satu riwayat penggunaan berjumlah 2. Setelah ROLLBACK, jumlah baris pada `users`, `food_items`, dan `usage_history` masing-masing kembali nol. Eksekusi pada UI Supabase SQL Editor belum diuji langsung.
