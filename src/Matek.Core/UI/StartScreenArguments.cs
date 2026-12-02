// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// Membaca argumen launcher <c>--screen &lt;Splash|MainMenu|Gameplay&gt;</c> agar developer bisa langsung
/// melompat ke layar tertentu saat testing, contoh: <c>dotnet run --project ... -- --screen Gameplay</c>.
/// </summary>
/// <remarks>
/// Kelas ini <c>static</c> karena tidak menyimpan state apa pun, hanya fungsi murni (input -&gt; output).
/// Letaknya di Matek.Core (tanpa MonoGame/GPU) sehingga bisa di-unit-test tanpa membuka jendela game.
/// Tanda <c>--</c> pada <c>dotnet run</c> memisahkan argumen milik dotnet dari argumen milik program kita.
/// </remarks>
public static class StartScreenArguments
{
    /// <summary>
    /// Nama flag di command line. <c>const</c> = nilai ditanam saat kompilasi, tanpa biaya runtime,
    /// dan test bisa memakai konstanta yang sama sehingga tidak ada "magic string" ganda.
    /// </summary>
    public const string ScreenFlag = "--screen";

    /// <summary>
    /// Mencari <c>--screen</c> di array argumen lalu mengubah kata sesudahnya menjadi <see cref="GameScreenId"/>.
    /// </summary>
    /// <param name="arguments">Array argumen dari <c>Main</c> / top-level <c>args</c>.</param>
    /// <param name="fallbackScreen">Layar yang dipakai jika flag tidak ada atau nilainya tidak valid.</param>
    /// <returns>Layar hasil parsing, atau <paramref name="fallbackScreen"/> bila gagal.</returns>
    public static GameScreenId Parse(string[] arguments, GameScreenId fallbackScreen)
    {
        // Array.IndexOf mengembalikan posisi pertama flag, atau -1 bila tidak ditemukan.
        int flagIndex = Array.IndexOf(arguments, ScreenFlag);
        // Guard clause: keluar cepat jika flag tidak ada (-1) ATAU flag adalah argumen terakhir
        // (tidak ada nilai sesudahnya, jadi arguments[flagIndex + 1] akan IndexOutOfRange).
        if (flagIndex < 0 || flagIndex + 1 >= arguments.Length)
        {
            return fallbackScreen;
        }

        // Enum.TryParse mengubah teks (mis. "gameplay") ke enum tanpa melempar exception;
        // ignoreCase: true agar "GAMEPLAY", "Gameplay", "gameplay" semuanya diterima.
        // IsDefined menolak string angka seperti "7" yang tetap lolos Enum.TryParse
        // (TryParse menerima angka apa pun dan meng-cast-nya, walau tidak ada anggota enum bernilai 7).
        if (Enum.TryParse(arguments[flagIndex + 1], ignoreCase: true, out GameScreenId parsedScreen) &&
            Enum.IsDefined(parsedScreen))
        {
            // Nilai valid dan memang anggota enum: pakai layar ini.
            return parsedScreen;
        }

        // Teks tidak dikenali: jangan crash, cukup kembali ke layar default.
        return fallbackScreen;
    }
}
