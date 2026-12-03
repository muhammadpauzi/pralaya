/**
 * Semua tipe di file ini otomatis masuk ke namespace Pralaya.Core.UI
 * tanpa perlu tanda kurung kurawal tambahan.
 */
namespace Pralaya.Core.UI;

/**
 * Identitas setiap layar utama di dalam game.
 * Kenapa dipisah: dipisah ke file tersendiri agar bisa dipakai bersama oleh Core (state/navigasi & argumen CLI)
 * maupun Engine (renderer/game loop) tanpa saling bergantung pada implementasi layar.
 * Konteks: dipegang oleh `SurvivalGame` untuk memilih layar mana yang sedang aktif dijalankan dan digambar,
 * serta dikembalikan oleh `StartScreenArguments.Parse` saat aplikasi pertama kali dibuka.
 * Penulisan ": byte" membuat ukuran data ini hanya 1 byte (lebih hemat dari int yang 4 byte).
 * Angkanya ditulis langsung (= 0, = 1, ...) supaya tidak bergeser jika urutan daftarnya diubah.
 * Contoh: setelah `SplashScreenState.IsFinished` bernilai `true`, `SurvivalGame` berpindah dari `GameScreenId.Splash` ke `GameScreenId.MainMenu`.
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
