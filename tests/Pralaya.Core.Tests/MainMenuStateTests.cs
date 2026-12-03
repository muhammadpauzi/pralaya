using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian untuk MainMenuState yang menyimpan posisi pilihan menu utama.
 * Karena logika pilihan dipisah dari bagian penggambaran layar, kita bisa menguji
 * perpindahan menu dengan cepat tanpa perlu membuka jendela game atau menekan tombol fisik.
 *
 * Kenapa dipisah: Setiap layar UI (MainMenu, SplashScreen, SettingsMenu) punya file test state sendiri
 * agar perubahan opsi menu di satu layar tidak mencampuri layar lain.
 * Konteks: Dipanggil oleh MainMenuScreen saat pemain menekan W/S/Up/Down, menggerakkan mouse, atau D-Pad gamepad.
 * Contoh: Dari StartNewGame (indeks 0), MoveSelection(-1) berputar ke Quit; SetSelection(99) diabaikan.
 */
public sealed class MainMenuStateTests
{
    /**
     * Memastikan navigasi menu bisa berputar melingkar: naik dari pilihan paling atas
     * akan melompat ke paling bawah, dan turun dari paling bawah kembali ke paling atas.
     */
    [Fact]
    public void MoveSelection_WrapsAroundTopAndBottom()
    {
        // Siapkan menu baru dan pastikan pilihan awalnya ada di item pertama (StartNewGame).
        var menuState = new MainMenuState();
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);

        /**
         * Uji putaran dari atas ke bawah: menggeser -1 (naik) dari posisi pertama
         * harus langsung berpindah ke item terakhir (Quit), bukan menghasilkan indeks negatif.
         */
        menuState.MoveSelection(-1);
        Assert.Equal(MainMenuOption.Quit, menuState.CurrentOption);

        /**
         * Uji putaran dari bawah ke atas: menggeser +1 (turun) dari item terakhir
         * harus kembali ke item pertama, bukan keluar dari batas daftar menu.
         */
        menuState.MoveSelection(1);
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);
    }

    /**
     * Memastikan SetSelection (dipakai saat kursor mouse diarahkan ke menu) menerima indeks yang valid
     * dan mengabaikan angka di luar daftar tanpa error sehingga pilihan sebelumnya tetap aman.
     */
    [Fact]
    public void SetSelection_IgnoresOutOfRangeIndices()
    {
        // Siapkan menu baru dengan pilihan awal bawaan.
        var menuState = new MainMenuState();

        // Indeks 1 masih berada di dalam daftar, jadi pilihan berpindah ke Settings.
        menuState.SetSelection(1);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);

        // Indeks 99 tidak ada di daftar, jadi harus diabaikan dan pilihan tetap di Settings.
        menuState.SetSelection(99);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);
    }
}
