---
inclusion: always
---

# FoodSave UI redesign rules

- Source of truth: the team's Figma page "FoodSave – App Version". Language of all UI text: Indonesian.

- Keep every existing x:Name, event handler name and binding path so MainWindow.xaml.cs / LoginWindow.xaml.cs / FoodDialog.xaml.cs / UsageDialog.xaml.cs keep compiling. Only change code-behind when the step says so.

- No new NuGet packages. No chart libraries (draw charts with Rectangle/Path).

- All colors/styles live in Themes/*.xaml merged in App.xaml. Never hardcode hex colors in views; use the brush keys below.

- Font: FontFamily="Calibri" (falls back to Calibri if Inter is not installed).

- Status labels used by the app (do not rename): "Kedaluwarsa" (red), "Hari ini" (amber), "Segera kedaluwarsa" (amber), "Aman" (green). Soon threshold = 3 days.

- Categories used by the app: Sayur, Buah, Protein, Susu dan olahan, Bahan pokok, Lainnya. Quantities are integers shown as "N unit".

## Color tokens (brush keys)

Brush.Page #FAFAF5 · Brush.Surface #FFFFFF · Brush.Primary #2E7D32 · Brush.PrimarySurface #E8F5EB · Brush.Ink #1E293B · Brush.Muted #64748B · Brush.Secondary #475569 · Brush.Placeholder #94A3B8 · Brush.Border #E0E0D5 · Brush.BorderSlate #E2E8F0 · Brush.Input #F8FAFC · Brush.IconBg #F1F5F9 · Brush.Reminder #B7791F · Brush.Danger #A43D35

Status: Brush.Red #DC2626 / Brush.RedSubtle #FEE2E2 / Brush.RedSoft #FEF2F2 · Brush.Amber #D97706 / Brush.AmberInk #A16207 / Brush.AmberSubtle #FEF9C3 / Brush.AmberSoft #FEF3C7 · Brush.Green #15803D / Brush.GreenSubtle #DCFCE7 / Brush.GreenSoft #F0FDF4 · Brush.Blue #1D4ED8 / Brush.BlueSubtle #DBEAFE · Chart: Brush.ChartRed #EF5350, Brush.ChartAmber #FFD54F

## Type ramp (Inter)

PageTitle 24 Bold · SectionTitle 18 Bold · CardTitle 16 Bold · Body 14 Regular · Label 14 SemiBold · Caption 12 Regular · CaptionBold 12 Bold · Overline 10 Bold uppercase (letter spacing ~0.5) · StatValue 30 Bold

## Components

- Card: Border, Background Surface, BorderBrush Border, 1px, CornerRadius 12, Padding 20.

- PrimaryButton: Background Primary, white text 14 SemiBold, CornerRadius 12, Padding 16,10, optional leading icon. Hover = slightly darker. DangerButton = same with Brush.Danger. ReminderButton = same with Brush.Reminder.

- OutlineButton: Background #FAFAF5, BorderBrush Primary 1px, text Primary 14 SemiBold, CornerRadius 12.

- IconButton: 32x32 transparent, Muted icon, hover IconBg (for row actions).

- Input (TextBox/PasswordBox/ComboBox/DatePicker): Background Input, BorderBrush BorderSlate 1px, CornerRadius 10, Padding 12,10, height ~44, placeholder Placeholder color; focus border Primary.

- StatusBadge: pill CornerRadius 999, Padding 8,2, text 11 Bold; colors by status: Kedaluwarsa = RedSubtle/Red, Hari ini = AmberSoft/AmberInk, Segera kedaluwarsa = AmberSubtle/AmberInk, Aman = GreenSubtle/Green. Implement as a Style with DataTriggers on the bound status string.

- CategoryChip: pill, Background IconBg, text Secondary 11 SemiBold.

- DataGrid: no grid lines except horizontal BorderSlate, header row Background #F8FAFC text Muted 11 Bold uppercase, row height 56, hover row #F8FAFC, selected row PrimarySurface.

## Layout (desktop window ~1280x800, MinWidth 1100)

- MainWindow: left sidebar 260px (Surface, right border) + content area (Page background, padding 32). Sidebar: logo (green rounded square with leaf icon + "FoodSave" 20 Bold Primary) at top; nav items 44px tall, icon + label 14 Medium Secondary; ACTIVE item = PrimarySurface background, Primary text, 3px Primary bar on the right edge. Items in order: Dashboard, Stok Makanan, Rekomendasi Resep, Riwayat & Statistik, Profil. Bottom: user name (14 SemiBold Ink) + email (12 Muted) above a top border. Implemented by restyling the existing TabControl (TabStripPlacement Left) so tab indexes and handlers keep working.

- Each page header: title (PageTitle) + subtitle (Body Muted) on the left, actions on the right.

- Dashboard: 3 stat cards (icon tile 48px rounded 12 + label + StatValue): "Jenis Bahan Tersedia", "Segera Kedaluwarsa" (amber value), "Makanan Diselamatkan" (percent, green value = used/(used+wasted)). Row below: left card "Segera Kedaluwarsa" list (icon tile, name 14 Bold, "Kategori · N unit" caption, status badge, days text colored by status), right card "Statistik Penggunaan" donut (Terpakai/Terbuang/Masih Ada) + two mini cards "Total Digunakan"/"Total Dibuang" in units. Header actions: ReminderButton "Kirim pengingat ke HP" (bell) + PrimaryButton "Tambah Bahan" (+).

- Stok Makanan: filter card (search box with icon, category ComboBox, status ComboBox); table card (columns: Bahan Makanan with icon tile, Kategori chip, Jumlah, Tanggal Kedaluwarsa, Status badge, Aksi = 3 IconButtons: Gunakan/Buang (check-circle), Ubah (edit), Hapus (trash)); footer "Menampilkan N bahan"; bottom row of 3 summary cards with a 4px colored left border (Aman green, Segera Kedaluwarsa amber, Kedaluwarsa red) + green "Cari resep dari stokmu" card.

- Dialogs (FoodDialog Tambah/Ubah, UsageDialog "Catat Penggunaan", delete confirm): white card CornerRadius 16, header with green icon tile + title 20 Bold + subtitle 12 Muted + close X, body labels 14 SemiBold, footer with OutlineButton "Batal" + PrimaryButton "Simpan" (or DangerButton "Hapus").

- Rekomendasi Resep: header action PrimaryButton "Cari rekomendasi"; responsive grid of recipe cards (image 160px top, green pill "N bahan cocok" over the image, name 18 Bold, "Pakai: ..." caption, "N bahan tambahan", OutlineButton "Lihat Resep"). Detail opens a dialog: title, image, green box "N bahan cocok dengan stokmu", grey box "N bahan tambahan", OutlineButton "Terjemahkan langkah ke Bahasa Indonesia", "Langkah memasak" text.

- Riwayat & Statistik: two tabs "Penggunaan Bahan" / "Resep yang Dibuka" (underline active tab Primary). Penggunaan: 3 KPI cards with colored left border (Bahan Digunakan, Bahan Dibuang, Kategori Terbuang), bar chart card "Digunakan vs Dibuang" (4 weeks, green vs ChartRed bars), "Aktivitas Terakhir" list. Resep yang Dibuat: list card (icon tile + recipe name + date).
