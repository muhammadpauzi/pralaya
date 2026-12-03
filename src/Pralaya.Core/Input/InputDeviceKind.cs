// Semua tipe di file ini masuk ke namespace Pralaya.Core.Input.
namespace Pralaya.Core.Input;

/**
 * Jenis perangkat input terakhir yang dipakai pemain, untuk menentukan label tombol yang tampil.
 * Kenapa dipisah: diletakkan di Core sebagai enum murni agar bisa dipakai bersama oleh UI state, ControlHints, dan unit test tanpa MonoGame.
 * Konteks: `InputRouter` di Engine mendeteksi perangkat mana yang terakhir ditekan (keyboard/mouse atau gamepad via `InputDeviceClassifier`),
 * lalu meneruskan nilai `InputDeviceKind` ke layar aktif dan `ControlHintBar` (misalnya ENTER, A, atau CROSS).
 * Memakai `: byte` agar ukuran enum hanya 1 byte (cukup untuk 3 pilihan).
 * Contoh: pemain menggerakkan mouse -> `KeyboardMouse`; lalu menekan tombol di stik PS5 -> `PlayStation`.
 */
public enum InputDeviceKind : byte
{
    // Keyboard dan mouse (nilai 0 menjadi bawaan saat game baru dibuka).
    KeyboardMouse = 0,
    // Controller dengan tata letak tombol Xbox (A, B, X, Y, START).
    Xbox = 1,
    // Controller PlayStation (✕, ○, □, △, OPTIONS).
    PlayStation = 2
}

// Alat bantu stateless (`static class`) untuk menebak jenis perangkat dari nama controller-nya.
// Dipisah dari enum agar logika pencocokan string tetap rapi tanpa perlu membuat instance objek.
public static class InputDeviceClassifier
{
    /**
     * Potongan kata yang menandakan controller PlayStation pada nama perangkat dari sistem
     * (misalnya "PS4 Controller" atau "DualSense Wireless Controller").
     * Dibuat sekali saja agar pengecekan tidak memesan memori baru terus-menerus.
     */
    private static readonly string[] PlayStationNameMarkers =
    [
        // Nama merek umum.
        "PlayStation",
        "Sony",
        // Nama model controller.
        "DualShock",
        "DualSense",
        // Nama generasi konsol.
        "PS3",
        "PS4",
        "PS5"
    ];

    /**
     * Menebak merek controller dari nama perangkatnya (`displayName` dari `GamePad.GetCapabilities(playerIndex).DisplayName`).
     * Jika tidak dikenali, dianggap sebagai Xbox karena tata letak tombol Xbox adalah standar bawaan di MonoGame.
     * Contoh: `FromGamePadName("DualSense Wireless Controller")` -> `InputDeviceKind.PlayStation`;
     * `FromGamePadName("Xbox Series X Controller")` -> `InputDeviceKind.Xbox`.
     */
    public static InputDeviceKind FromGamePadName(string? displayName)
    {
        /**
         * Tanda tanya pada "string?" artinya nilainya boleh kosong (null).
         * Jika nama perangkat kosong atau tidak diketahui, pakai Xbox sebagai pilihan paling aman.
         */
        if ( string.IsNullOrEmpty(displayName) )
        {
            return InputDeviceKind.Xbox;
        }

        // Periksa setiap kata kunci PlayStation di atas satu per satu.
        foreach ( var marker in PlayStationNameMarkers )
        {
            /**
             * Cocokkan teks tanpa membedakan huruf besar/kecil dan tanpa aturan bahasa tertentu,
             * sehingga lebih cepat dan konsisten untuk nama perangkat teknis.
             */
            if ( displayName.Contains(marker, StringComparison.OrdinalIgnoreCase) )
            {
                return InputDeviceKind.PlayStation;
            }
        }

        // Tidak ada kata kunci yang cocok: anggap controller memakai tata letak Xbox.
        return InputDeviceKind.Xbox;
    }
}
