using Matek.Core.UI;

namespace Matek.Core.Tests;

/**
 * Pengujian untuk StartScreenArguments.Parse yang membaca argumen baris perintah
 * (misalnya "dotnet run -- --screen gameplay") untuk langsung membuka layar tertentu saat uji coba.
 * Karena hanya memproses teks, fitur ini bisa diuji tanpa membuka jendela game.
 */
public sealed class StartScreenArgumentsTests
{
    /**
     * Memastikan fungsi Parse mengembalikan layar yang diminta jika argumennya valid,
     * dan selalu kembali ke layar bawaan (MainMenu) tanpa error bila argumen kosong,
     * tidak lengkap, atau berisi nama layar yang tidak dikenal.
     */
    [Theory]
    // Tanpa argumen sama sekali -> kembali ke layar bawaan MainMenu.
    [InlineData(new string[0], GameScreenId.MainMenu)]
    // Huruf kecil tetap dikenali dengan benar.
    [InlineData(new[] { "--screen", "gameplay" }, GameScreenId.Gameplay)]
    // Huruf kapital yang persis seperti nama enum juga diterima.
    [InlineData(new[] { "--screen", "Splash" }, GameScreenId.Splash)]
    // Kasus batas: flag "--screen" ditulis di akhir tanpa nilai -> tetap aman dan kembali ke MainMenu.
    [InlineData(new[] { "--screen" }, GameScreenId.MainMenu)]
    // Nama layar tidak ada di daftar -> kembali ke MainMenu.
    [InlineData(new[] { "--screen", "nope" }, GameScreenId.MainMenu)]
    // Kasus batas: angka di luar daftar enum harus ditolak agar tidak menghasilkan nilai layar acak.
    [InlineData(new[] { "--screen", "7" }, GameScreenId.MainMenu)]
    public void Parse_ReturnsRequestedScreenOrFallback(string[] arguments, GameScreenId expectedScreen)
    {
        // Panggil fungsi Parse dengan daftar argumen dari data uji dan layar bawaan MainMenu.
        GameScreenId startScreen = StartScreenArguments.Parse(arguments, GameScreenId.MainMenu);

        // Pastikan layar hasil bacaan sama dengan layar yang diharapkan.
        Assert.Equal(expectedScreen, startScreen);
    }
}
