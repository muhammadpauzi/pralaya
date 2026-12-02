// Semua tipe di file ini masuk ke namespace Matek.Core.UI.
namespace Matek.Core.UI;

/**
 * Tab (kategori) di layar Settings. Nilai angkanya sama dengan urutan teks di SettingsMenuState.Labels
 * supaya nomor tab yang dipilih bisa langsung diubah menjadi nilai enum ini.
 * Penulisan ": byte" membuat ukurannya hemat (1 byte saja).
 */
public enum SettingsTab : byte
{
    // Urutan 0 = "GRAPHICS": resolusi, layar penuh, VSync.
    Graphics = 0,
    // Urutan 1 = "AUDIO": volume musik dan efek suara.
    Audio = 1,
    // Urutan 2 = "CONTROLS": pemetaan tombol keyboard dan gamepad.
    Controls = 2
}

/**
 * Penyimpan kondisi layar Settings (tanpa urusan gambar/GPU): hanya mencatat tab mana yang sedang aktif.
 * Pemisahan ini membuat logika tab bisa diuji tanpa membuka jendela game.
 */
public sealed class SettingsMenuState
{
    /**
     * Teks setiap tab, urutannya harus cocok dengan SettingsTab.
     * Dibuat sekali saja agar saat layar digambar tiap frame, game tidak memesan memori baru.
     */
    public static readonly string[] Labels = ["GRAPHICS", "AUDIO", "CONTROLS"];

    // Nomor urutan tab yang sedang aktif; "private set" agar nilainya tidak bisa keluar dari batas daftar.
    public int SelectedIndex { get; private set; }

    // Tab aktif dalam bentuk enum; aman karena nomor urutannya sama dengan Labels.
    public SettingsTab CurrentTab => (SettingsTab)SelectedIndex;

    /**
     * Menggeser tab ke kiri (-1) atau kanan (+1) secara berputar. Di C#, sisa bagi angka negatif tetap negatif,
     * jadi Labels.Length ditambahkan sebelum % agar hasilnya selalu 0..2.
     */
    public void MoveTab(int delta) =>
        SelectedIndex = (SelectedIndex + delta + Labels.Length) % Labels.Length;

    /**
     * Memilih tab langsung berdasarkan nomor urutan (misalnya saat diklik mouse). Nomor di luar daftar diabaikan:
     * mengubah int ke uint membuat angka negatif menjadi sangat besar, jadi satu perbandingan mencakup dua batas.
     */
    public void SetTab(int tabIndex)
    {
        if ((uint)tabIndex < (uint)Labels.Length)
        {
            SelectedIndex = tabIndex;
        }
    }

    // Mengembalikan ke tab pertama, misalnya saat layar Settings dibuka ulang.
    public void Reset() => SelectedIndex = 0;
}
