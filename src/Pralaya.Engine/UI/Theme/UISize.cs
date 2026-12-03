namespace Matek.Engine.UI.Theme;

/**
 * Ukuran standar komponen UI. Komponen menerima UISize alih-alih angka pixel bebas,
 * jadi semua tab, baris, dan tombol di game memakai beberapa ukuran yang sama dan terlihat seragam.
 */
public enum UISize : byte
{
    Small = 0,
    Medium = 1,
    Large = 2
}

// Angka pixel untuk tiap UISize. Diubah di sini sekali, seluruh komponen yang memakai ukuran itu ikut berubah.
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
