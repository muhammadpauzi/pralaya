// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Pilihan di menu jeda (Pause). Nilai angkanya sama dengan urutan teks di PauseMenuState.Labels
 * supaya nomor urutan yang dipilih bisa langsung diubah menjadi nilai enum ini.
 */
public enum PauseMenuOption : byte
{
    // Urutan 0 = "RESUME": tutup menu, lanjutkan permainan.
    Resume = 0,
    // Urutan 1 = "OPTIONS": buka pengaturan.
    Options = 1,
    // Urutan 2 = "QUIT TO DESKTOP": keluar dari game.
    QuitToDesktop = 2
}

/**
 * Penyimpan kondisi menu jeda (tanpa urusan gambar/GPU).
 * Kenapa dipisah: memisahkan state visibilitas & pilihan menu dari `PauseMenuScreen` (renderer) dan `SimulationWorld` (simulasi).
 * Konteks: dipegang oleh `PauseMenuScreen` di Engine; `SurvivalGame` meneruskan `IsVisible` ke `SimulationWorld.Update(..., isPaused)`
 * sehingga simulasi permainan berhenti bersih saat `IsVisible` bernilai `true`.
 * Dideklarasikan `sealed` karena state sederhana ini tidak dirancang untuk diwariskan.
 * Contoh: saat pemain menekan Esc/Start, `Toggle()` mengubah `IsVisible` menjadi `true` dan mereset `SelectedIndex` ke `0` (`Resume`).
 */
public sealed class PauseMenuState
{
    /**
     * Teks setiap pilihan, urutannya harus cocok dengan PauseMenuOption.
     * Dibuat sekali saja agar saat layar digambar tiap frame, game tidak memesan memori baru.
     */
    public static readonly string[] Labels =
    [
        // Urutan 0 -> PauseMenuOption.Resume
        "RESUME",
        // Urutan 1 -> PauseMenuOption.Options
        "OPTIONS",
        // Urutan 2 -> PauseMenuOption.QuitToDesktop
        "QUIT TO DESKTOP"
    ];

    // Bernilai true saat menu jeda tampil; sekaligus menjadi penanda jeda untuk simulasi.
    public bool IsVisible { get; set; }
    // Nomor urutan pilihan yang sedang disorot; hanya bisa diubah lewat method di kelas ini.
    public int SelectedIndex { get; private set; }
    // Jumlah pilihan menu, diambil langsung dari panjang Labels.
    public int ItemCount => Labels.Length;

    // Membuka atau menutup menu jeda (misalnya saat tombol Esc atau Start ditekan).
    public void Toggle()
    {
        // Balik nilainya: true menjadi false, false menjadi true.
        IsVisible = !IsVisible;
        // Setiap kali menu dibuka, sorotan selalu mulai dari "RESUME" agar pemain bisa langsung lanjut.
        if ( IsVisible )
        {
            SelectedIndex = 0;
        }
    }

    // Menggeser pilihan naik (+1 turun, -1 naik) secara berputar dari bawah ke atas dan sebaliknya.
    public void MoveSelection(int delta)
    {
        // Cegah pembagian dengan nol jika daftar menu kosong.
        if ( ItemCount <= 0 )
        {
            return;
        }

        // Sisa bagi (%) membuat indeks berputar: (2 + 1) % 3 = 0.
        SelectedIndex = ( SelectedIndex + delta ) % ItemCount;
        /**
         * Sisa bagi angka negatif di C# tetap negatif: (0 - 1) % 3 = -1.
         * Tambahkan ItemCount agar berubah menjadi 2 (pilihan paling bawah).
         */
        if ( SelectedIndex < 0 )
        {
            SelectedIndex += ItemCount;
        }
    }

    // Memilih item secara langsung (misalnya saat mouse hover); nomor di luar batas diabaikan.
    public void SetSelection(int itemIndex)
    {
        /**
         * Mengubah int ke uint membuat angka negatif menjadi angka positif yang sangat besar,
         * jadi satu perbandingan ini sama dengan mengecek "itemIndex >= 0 && itemIndex < ItemCount".
         */
        if ( ( uint )itemIndex < ( uint )ItemCount )
        {
            SelectedIndex = itemIndex;
        }
    }

    // Pilihan aktif sebagai enum; aman karena nilai enum sama dengan urutan di Labels.
    public PauseMenuOption CurrentOption => ( PauseMenuOption )SelectedIndex;
}
