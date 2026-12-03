using Pralaya.Core.Input;

namespace Pralaya.Core.Tests;

/**
 * Pengujian untuk InputDeviceClassifier yang menebak jenis controller dari namanya.
 * Tujuannya agar game bisa menampilkan ikon tombol yang sesuai (Silang/Lingkaran untuk PlayStation,
 * atau A/B untuk Xbox) tanpa perlu menghubungkan controller sungguhan saat pengujian.
 *
 * Kenapa dipisah: Klasifikasi perangkat input murni memproses string nama gamepad sehingga dipisahkan dari
 * state layar UI dan simulasi.
 * Konteks: Dipanggil oleh InputRouter saat gamepad aktif agar ControlHintBar menampilkan prompt tombol yang tepat.
 */
public sealed class InputDeviceClassifierTests
{
    /**
     * Memastikan nama controller yang mengandung kata khas PlayStation (PS5, Sony, DualSense)
     * dikenali sebagai PlayStation, sedangkan nama lain atau nilai kosong (null) diarahkan ke Xbox
     * sebagai pilihan bawaan karena paling umum dipakai di PC.
     * Memakai [Theory] + [InlineData] agar satu fungsi uji bisa dipakai ulang untuk banyak variasi
     * nama perangkat tanpa menduplikasi metode test.
     * Parameter:
     * - displayName: nama perangkat yang dilaporkan sistem operasi/MonoGame (bisa null).
     * - expectedKind: jenis ikon controller yang diharapkan.
     * Contoh: "DualSense Wireless Controller" -> PlayStation; "Generic USB Gamepad" atau null -> Xbox.
     */
    [Theory]
    // Nama yang mengandung penanda "PS5".
    [InlineData("PS5 Controller", InputDeviceKind.PlayStation)]
    // Nama pabrikan resmi "Sony" yang sering muncul di sistem operasi Linux.
    [InlineData("Sony Interactive Entertainment Wireless Controller", InputDeviceKind.PlayStation)]
    // Nama produk "DualSense" tanpa menyebut Sony.
    [InlineData("DualSense Wireless Controller", InputDeviceKind.PlayStation)]
    // Controller Xbox asli dikenali sebagai Xbox.
    [InlineData("Xbox Series X Controller", InputDeviceKind.Xbox)]
    // Controller umum yang tidak dikenal diarahkan ke standar bawaan Xbox.
    [InlineData("Generic USB Gamepad", InputDeviceKind.Xbox)]
    // Kasus khusus: jika nama tidak tersedia (null), fungsi tetap aman dan tidak error.
    [InlineData(null, InputDeviceKind.Xbox)]
    public void FromGamePadName_DetectsPlayStationElseDefaultsToXbox(string? displayName, InputDeviceKind expectedKind)
    {
        // Bandingkan jenis controller yang diharapkan dengan hasil tebakan dari nama.
        Assert.Equal(expectedKind, InputDeviceClassifier.FromGamePadName(displayName));
    }
}
