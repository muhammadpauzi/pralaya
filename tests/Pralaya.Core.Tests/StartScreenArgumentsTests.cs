using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian untuk StartScreenArguments.Parse yang membaca argumen baris perintah
 * (misalnya "dotnet run -- --screen gameplay") untuk langsung membuka layar tertentu saat uji coba.
 * Karena hanya memproses teks, fitur ini bisa diuji tanpa membuka jendela game.
 *
 * Kenapa dipisah: Khusus menguji parsing CLI startup agar terpisah dari state runtime layar UI.
 * Konteks: Dipanggil sekali di Program.cs / SurvivalGame saat aplikasi pertama kali dijalankan.
 */
public sealed class StartScreenArgumentsTests
{
    /**
     * Memastikan fungsi Parse mengembalikan layar yang diminta jika argumennya valid,
     * dan selalu kembali ke layar bawaan (MainMenu) tanpa error bila argumen kosong,
     * tidak lengkap, atau berisi nama layar yang tidak dikenal.
     * Memakai [Theory] + [InlineData] agar berbagai skenario argumen CLI bisa diuji dalam satu metode ringkas.
     * Parameter:
     * - arguments: daftar argumen baris perintah yang diteruskan ke Main(string[] args).
     * - expectedScreen: layar awal yang diharapkan setelah argumen diproses.
     * Contoh: ["--screen", "gameplay"] -> Gameplay; ["--screen", "7"] -> fallback ke MainMenu.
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
        var startScreen = StartScreenArguments.Parse(arguments, GameScreenId.MainMenu);

        // Pastikan layar hasil bacaan sama dengan layar yang diharapkan.
        Assert.Equal(expectedScreen, startScreen);
    }
}
