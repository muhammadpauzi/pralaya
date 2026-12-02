// File-scoped namespace (C# 10+): semua tipe di file ini otomatis masuk namespace Matek.Core.UI
// tanpa perlu blok kurung kurawal tambahan, jadi indentasi file lebih dangkal.
namespace Matek.Core.UI;

/// <summary>
/// Identitas setiap layar (screen) utama game. Game loop memakai nilai ini untuk memilih
/// layar mana yang sedang di-Update dan di-Draw (pola sederhana "state machine" layar).
/// </summary>
/// <remarks>
/// <c>: byte</c> membuat ukuran enum hanya 1 byte (default enum adalah <c>int</c> 4 byte).
/// Nilai ditulis eksplisit (= 0, = 1, ...) supaya angka tidak berubah diam-diam saat urutan
/// anggota diubah, penting jika nilai ini pernah disimpan atau dibandingkan sebagai angka.
/// </remarks>
public enum GameScreenId : byte
{
    // Layar logo pembuka yang memudar masuk lalu keluar (lihat SplashScreenState).
    Splash = 0,
    // Menu utama: START NEW GAME, SETTINGS, QUIT (lihat MainMenuState).
    MainMenu = 1,
    // Layar permainan inti tempat simulasi survival berjalan.
    Gameplay = 2
}
