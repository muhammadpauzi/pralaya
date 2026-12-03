namespace Pralaya.Engine.UI.Theme;

/**
 * Ukuran standar komponen UI. Komponen menerima UISize alih-alih angka pixel bebas,
 * jadi semua tab, baris, dan tombol di game memakai beberapa ukuran yang sama dan terlihat seragam.
 * Dipisah dari UITheme agar aturan ukuran (geometri) terpisah dari palet warna dan tipografi.
 * Memakai tipe dasar ": byte" karena hanya ada 3 pilihan sehingga lebih hemat memori dibanding int 4-byte.
 *
 * Konteks: dipakai oleh `UIButton`, `MenuButtonList`, `UITabBar`, dan `UISettingRow` saat menentukan tinggi
 * dan padding horizontal komponen agar proporsi antarmuka konsisten di seluruh layar.
 *
 * Contoh: `MenuButtonList` memakai `UISize.Small` (tinggi 32 px) agar tombol menu rapat, sedangkan `UIButton.DefaultHeight`
 * dan `UISettingRow` memakai `UISize.Medium` (tinggi 44 px, padding kiri-kanan 20 px).
 */
public enum UISize : byte
{
    Small = 0,
    Medium = 1,
    Large = 2
}

/**
 * Angka pixel untuk tiap UISize. Diubah di sini sekali, seluruh komponen yang memakai ukuran itu ikut berubah.
 * Dibuat "static class" karena hanya memetakan enum ke konstanta angka tanpa menyimpan state.
 */
public static class UISizes
{
    // Tinggi komponen (pixel).
    public static int Height(UISize size) => size switch
    {
        UISize.Small => 32,
        UISize.Large => 56,
        _ => 44
    };

    // Ruang kosong kiri dan kanan teks di dalam komponen (pixel).
    public static int PaddingX(UISize size) => size switch
    {
        UISize.Small => 14,
        UISize.Large => 28,
        _ => 20
    };
}
