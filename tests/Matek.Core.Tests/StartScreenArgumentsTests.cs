using Matek.Core.UI;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>StartScreenArguments.Parse</c>: membaca argumen command-line
/// (mis. <c>dotnet run -- --screen gameplay</c>) untuk memilih layar awal game saat debugging.
/// Parser ini logika string murni di Matek.Core, jadi bisa dites tanpa membuka jendela game.
/// </summary>
public sealed class StartScreenArgumentsTests
{
    // [Theory] = satu method test yang dijalankan berkali-kali, sekali per baris [InlineData].
    // Tiap [InlineData] adalah kasus terpisah di laporan test; parameternya diisi berurutan.
    /// <summary>
    /// Memastikan Parse mengembalikan layar yang diminta bila valid, dan selalu jatuh ke
    /// fallback (MainMenu) bila argumen kosong, tidak lengkap, atau tidak dikenal, tanpa exception.
    /// </summary>
    [Theory]
    // Tanpa argumen sama sekali -> pakai fallback.
    [InlineData(new string[0], GameScreenId.MainMenu)]
    // Nama huruf kecil tetap dikenali (parse case-insensitive).
    [InlineData(new[] { "--screen", "gameplay" }, GameScreenId.Gameplay)]
    // Nama dengan huruf kapital persis seperti enum juga diterima.
    [InlineData(new[] { "--screen", "Splash" }, GameScreenId.Splash)]
    // Edge case: flag di akhir tanpa nilai -> jangan IndexOutOfRange, pakai fallback.
    [InlineData(new[] { "--screen" }, GameScreenId.MainMenu)]
    // Nama layar yang tidak ada -> fallback.
    [InlineData(new[] { "--screen", "nope" }, GameScreenId.MainMenu)]
    // Edge case: angka di luar enum; Enum.TryParse menerima angka, jadi parser harus menolaknya.
    [InlineData(new[] { "--screen", "7" }, GameScreenId.MainMenu)]
    public void Parse_ReturnsRequestedScreenOrFallback(string[] arguments, GameScreenId expectedScreen)
    {
        // Act: tidak ada Arrange karena input sudah datang dari [InlineData]; panggil method yang dites.
        GameScreenId startScreen = StartScreenArguments.Parse(arguments, GameScreenId.MainMenu);

        // Assert: Assert.Equal(expected, actual); urutan penting agar pesan gagal tidak terbalik.
        Assert.Equal(expectedScreen, startScreen);
    }
}
