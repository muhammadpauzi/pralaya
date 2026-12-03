// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Pilihan di Main Menu. Nilai angkanya sengaja dibuat sama dengan urutan teks di MainMenuState.Labels,
 * sehingga nomor urutan yang dipilih bisa langsung diubah menjadi nilai MainMenuOption.
 * Penulisan ": byte" membuat ukurannya hemat (1 byte saja).
 */
public enum MainMenuOption : byte
{
    // Urutan 0 = "START NEW GAME".
    StartNewGame = 0,
    // Urutan 1 = "SETTINGS".
    Settings = 1,
    // Urutan 2 = "QUIT".
    Quit = 2
}

/**
 * Penyimpan kondisi Main Menu (tanpa urusan gambar/GPU) dengan 3 pilihan utama:
 * START NEW GAME, SETTINGS, dan QUIT.
 * Kenapa dipisah: kelas ini hanya mencatat pilihan mana yang sedang disorot, sementara pembacaan tombol dan
 * penggambaran teks ditangani oleh bagian Engine. Pemisahan ini membuat logika menu bisa
 * diuji dengan cepat tanpa perlu membuka jendela game. Dideklarasikan `sealed` karena tidak butuh pewarisan.
 * Konteks: dipegang oleh `MainMenuScreen` di Engine; menerima `MoveSelection` (W/S/Arrow/D-Pad) atau `SetSelection` (hover mouse) dan dibaca saat menggambar tombol aktif.
 * Contoh: saat `SelectedIndex == 0` (`StartNewGame`), memanggil `MoveSelection(-1)` memutar sorotan ke `2` (`Quit`).
 */
public sealed class MainMenuState
{
    /**
     * Teks setiap pilihan, urutannya harus sama persis dengan MainMenuOption.
     * Dibuat sekali saja agar saat layar digambar tiap frame, game tidak perlu membuat teks
     * baru terus-menerus (yang bisa memicu pembersihan memori dan membuat game tersendat).
     */
    public static readonly string[] Labels =
    [
        // Urutan 0 -> MainMenuOption.StartNewGame
        "START NEW GAME",
        // Urutan 1 -> MainMenuOption.Settings
        "SETTINGS",
        // Urutan 2 -> MainMenuOption.Quit
        "QUIT"
    ];

    /**
     * Nomor urutan pilihan yang sedang disorot. "private set" artinya hanya kelas ini yang boleh
     * mengubahnya, sehingga nilainya selalu aman dan tidak pernah keluar dari batas daftar.
     */
    public int SelectedIndex { get; private set; }
    // Jumlah total pilihan menu, diambil dari panjang daftar Labels.
    public int ItemCount => Labels.Length;

    // Pilihan aktif dalam bentuk enum; aman karena nomor urutannya sama dengan Labels.
    public MainMenuOption CurrentOption => (MainMenuOption)SelectedIndex;

    /**
     * Menggeser pilihan naik atau turun secara berputar (dari pilihan paling bawah kembali ke
     * paling atas, dan sebaliknya). Gunakan +1 untuk turun dan -1 untuk naik.
     */
    public void MoveSelection(int delta)
    {
        // Cegah pembagian dengan nol jika daftar menu kosong.
        if (ItemCount <= 0)
        {
            return;
        }

        /**
         * Sisa bagi (%) membuat urutan berputar: misalnya dengan 3 item, (2 + 1) % 3 = 0,
         * jadi dari "QUIT" turun kembali ke "START NEW GAME".
         */
        SelectedIndex = (SelectedIndex + delta) % ItemCount;
        /**
         * Di C#, sisa bagi angka negatif tetap negatif, misalnya (0 - 1) % 3 = -1.
         * Kita tambahkan ItemCount agar -1 berubah menjadi 2 (pilihan paling bawah).
         */
        if (SelectedIndex < 0)
        {
            SelectedIndex += ItemCount;
        }
    }

    /**
     * Memilih item secara langsung berdasarkan nomor urutannya (misalnya saat kursor mouse
     * diarahkan ke menu). Nomor di luar daftar akan diabaikan.
     */
    public void SetSelection(int itemIndex)
    {
        /**
         * Mengubah int ke uint membuat angka negatif berubah menjadi angka positif yang sangat besar,
         * sehingga satu perbandingan ini sekaligus memastikan itemIndex >= 0 dan < ItemCount.
         */
        if ((uint)itemIndex < (uint)ItemCount)
        {
            SelectedIndex = itemIndex;
        }
    }

    // Mengembalikan sorotan ke pilihan pertama, misalnya saat pemain kembali ke Main Menu.
    public void Reset() => SelectedIndex = 0;
}
