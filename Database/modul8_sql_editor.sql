-- FoodSave Modul 8: jalankan di Supabase SQL Editor atau pgAdmin Query Tool.
-- Untuk database baru, jalankan Database/schema.sql terlebih dahulu.
-- Jalankan seluruh file ini sekaligus pada database khusus pengujian.
-- Data demonstrasi dibatalkan dengan ROLLBACK; nilai sequence ID dapat bertambah.

SELECT current_database() AS database_aktif, current_user AS pengguna_database;

SELECT table_name, column_name, data_type, is_nullable
FROM information_schema.columns
WHERE table_schema = 'public'
  AND table_name IN ('users', 'food_items', 'usage_history', 'recipe_history')
ORDER BY table_name, ordinal_position;

BEGIN;

CREATE TEMP TABLE modul8_demo_context (
    user_id integer NOT NULL,
    food_id integer NOT NULL
) ON COMMIT DROP;

-- Akun demonstrasi ini tidak mempunyai hash password login yang valid.
-- Email acak dan ID hasil RETURNING membatasi operasi pada data demo sendiri.
WITH demo_user AS (
    INSERT INTO public.users (nama, email, password_hash)
    VALUES (
        'Demonstrasi Modul 8',
        'modul8-' || md5(random()::text || clock_timestamp()::text) || '@example.test',
        'demo-tidak-dapat-login'
    )
    RETURNING user_id
), demo_food AS (
    INSERT INTO public.food_items (
        user_id, nama_makanan, kategori, jumlah,
        tanggal_pembelian, tanggal_kedaluwarsa
    )
    SELECT user_id, 'Telur demo Modul 8', 'Protein', 10,
           CURRENT_DATE, CURRENT_DATE + 7
    FROM demo_user
    RETURNING user_id, food_id
)
INSERT INTO modul8_demo_context (user_id, food_id)
SELECT user_id, food_id FROM demo_food;

-- READ: bahan aktif milik pengguna, stok awal 10, row lock dalam transaksi.
SELECT f.food_id, f.user_id, f.nama_makanan, f.jumlah AS stok_awal
FROM public.food_items AS f
JOIN modul8_demo_context AS demo
  ON f.food_id = demo.food_id AND f.user_id = demo.user_id
WHERE NOT f.is_archived
FOR UPDATE OF f;

-- UPDATE + CREATE: contoh permintaan penggunaan 2 unit.
-- Pada aplikasi, nilai ini berasal dari parameter method RecordUsageAsync().
WITH reduced AS (
    UPDATE public.food_items AS f
    SET jumlah = f.jumlah - 2
    FROM modul8_demo_context AS demo
    WHERE f.food_id = demo.food_id
      AND f.user_id = demo.user_id
      AND NOT f.is_archived
      AND f.jumlah >= 2
    RETURNING f.food_id
)
INSERT INTO public.usage_history (food_id, jumlah_terpakai, status_penggunaan)
SELECT food_id, 2, 'Digunakan' FROM reduced;

-- Hasil yang diharapkan: stok akhir 8, satu riwayat dengan jumlah penggunaan 2.
SELECT f.food_id, f.nama_makanan, f.jumlah AS stok_akhir,
       h.history_id, h.jumlah_terpakai, h.status_penggunaan, h.tanggal_penggunaan
FROM modul8_demo_context AS demo
JOIN public.food_items AS f ON f.food_id = demo.food_id
JOIN public.usage_history AS h ON h.food_id = f.food_id;

DO $$
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM public.food_items AS f
        JOIN modul8_demo_context AS demo ON demo.food_id = f.food_id
        WHERE f.jumlah = 8
          AND (SELECT count(*) FROM public.usage_history AS h
               WHERE h.food_id = f.food_id) = 1
    ) THEN
        RAISE EXCEPTION 'Demonstrasi gagal: stok atau riwayat tidak sesuai';
    END IF;
    RAISE NOTICE 'Modul 8: stok 10 - 2 = 8 dan satu riwayat berhasil diverifikasi.';
END $$;

-- Demonstrasi memakai rollback agar tidak meninggalkan akun atau stok demo.
-- Aplikasi C# menggunakan CommitAsync() untuk menyimpan penggunaan sebenarnya.
ROLLBACK;
