/**
 * Semua tipe di file ini otomatis masuk ke namespace Matek.Core.UI
 * tanpa perlu tanda kurung kurawal tambahan.
 */
namespace Matek.Core.UI;

/**
 * Identitas setiap layar utama di dalam game. Game loop memakai nilai ini untuk memilih
 * layar mana yang sedang aktif dijalankan dan digambar.
 * Penulisan ": byte" membuat ukuran data ini hanya 1 byte (lebih hemat dari int yang 4 byte).
 * Angkanya ditulis langsung (= 0, = 1, ...) supaya tidak bergeser jika urutan daftarnya diubah.
 */
public enum GameScreenId : byte
{
    // Layar logo pembuka yang muncul lalu menghilang perlahan (lihat SplashScreenState).
    Splash = 0,
    // Menu utama: START NEW GAME, SETTINGS, QUIT (lihat MainMenuState).
    MainMenu = 1,
    // Layar permainan utama tempat simulasi bertahan hidup berjalan.
    Gameplay = 2,
    // Layar pengaturan dengan 3 tab: GRAPHICS, AUDIO, CONTROLS (lihat SettingsMenuState).
    Settings = 3
}
