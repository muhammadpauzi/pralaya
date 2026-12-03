// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Membaca perintah tambahan "--screen <Splash|MainMenu|Gameplay|Settings>" saat game dijalankan,
 * agar developer bisa langsung melompat ke layar tertentu saat pengujian
 * (contoh: dotnet run --project ... -- --screen Gameplay).
 * Tanda "--" pada "dotnet run" memisahkan perintah untuk dotnet dari perintah untuk game kita.
 * Kenapa dipisah: kelas ini dibuat `static` di Core karena hanya berisi fungsi parser murni (stateless) tanpa ketergantungan GPU/Window, sehingga mudah diuji.
 * Konteks: dipanggil sekali di `Program.cs` / constructor `SurvivalGame` saat aplikasi baru dibuka untuk menentukan `GameScreenId` awal.
 * Contoh: `Parse(["--screen", "Gameplay"], GameScreenId.Splash)` mengembalikan `GameScreenId.Gameplay`, sedangkan `Parse([], GameScreenId.Splash)` mengembalikan `GameScreenId.Splash`.
 */
public static class StartScreenArguments
{
    /**
     * Nama perintah yang dicari di baris perintah. Disimpan sebagai konstanta agar nilainya tetap
     * dan bisa dipakai ulang di kode pengujian tanpa menulis teks yang sama berulang kali.
     */
    public const string ScreenFlag = "--screen";

    /**
     * Mencari "--screen" di daftar argumen lalu mengubah kata sesudahnya menjadi GameScreenId.
     * Jika perintah tidak ditemukan atau nilainya tidak valid, kembalikan layar bawaan (`fallbackScreen`)
     * yang dikirim pemanggil agar aturan layar awal tetap ditentukan oleh game loop, bukan parser ini.
     */
    public static GameScreenId Parse(string[] arguments, GameScreenId fallbackScreen)
    {
        // Cari posisi kata "--screen" di dalam daftar argumen (-1 jika tidak ditemukan).
        var flagIndex = Array.IndexOf(arguments, ScreenFlag);
        /**
         * Keluar lebih cepat jika "--screen" tidak ditemukan, atau jika "--screen" berada di posisi
         * paling akhir sehingga tidak ada nama layar setelahnya.
         */
        if ( flagIndex < 0 || flagIndex + 1 >= arguments.Length )
        {
            return fallbackScreen;
        }

        /**
         * Coba ubah teks setelah "--screen" menjadi GameScreenId tanpa membedakan huruf besar/kecil.
         * Enum.IsDefined memastikan angka sembarang (seperti "7") ditolak jika tidak ada di daftar GameScreenId.
         */
        if ( Enum.TryParse(arguments[flagIndex + 1], ignoreCase: true, out GameScreenId parsedScreen) &&
            Enum.IsDefined(parsedScreen) )
        {
            // Teks valid dan memang ada di daftar layar: pakai layar ini.
            return parsedScreen;
        }

        // Teks tidak dikenali: jangan error, cukup kembali ke layar bawaan.
        return fallbackScreen;
    }
}
