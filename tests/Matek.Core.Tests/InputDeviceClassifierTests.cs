using Matek.Core.Input;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>InputDeviceClassifier</c>: menebak jenis controller dari nama yang dilaporkan OS,
/// supaya UI bisa menampilkan ikon tombol yang benar (Cross/Circle vs A/B).
/// Fungsi ini hanya memproses string, jadi bisa dites tanpa controller fisik maupun MonoGame.
/// </summary>
public sealed class InputDeviceClassifierTests
{
    // [Theory] + [InlineData]: satu logika test, banyak data; tiap baris dilaporkan sebagai test sendiri.
    /// <summary>
    /// Memastikan nama yang mengandung penanda PlayStation (PS5, Sony, DualSense) dikenali sebagai PlayStation,
    /// sedangkan nama lain, termasuk <c>null</c>, jatuh ke default Xbox (layout paling umum di PC).
    /// </summary>
    [Theory]
    // Penanda "PS5" pada nama controller.
    [InlineData("PS5 Controller", InputDeviceKind.PlayStation)]
    // Nama vendor "Sony" (nama resmi di Linux/SDL untuk DualShock/DualSense).
    [InlineData("Sony Interactive Entertainment Wireless Controller", InputDeviceKind.PlayStation)]
    // Nama produk "DualSense" tanpa kata Sony.
    [InlineData("DualSense Wireless Controller", InputDeviceKind.PlayStation)]
    // Controller Xbox asli -> Xbox.
    [InlineData("Xbox Series X Controller", InputDeviceKind.Xbox)]
    // Gamepad generik tak dikenal -> default Xbox (XInput adalah standar umum).
    [InlineData("Generic USB Gamepad", InputDeviceKind.Xbox)]
    // Edge case: nama null (OS tidak memberi nama) tidak boleh melempar NullReferenceException.
    [InlineData(null, InputDeviceKind.Xbox)]
    public void FromGamePadName_DetectsPlayStationElseDefaultsToXbox(string? displayName, InputDeviceKind expectedKind)
    {
        // Act & Assert: digabung karena hanya satu panggilan; Assert.Equal(expected, actual) membandingkan enum.
        Assert.Equal(expectedKind, InputDeviceClassifier.FromGamePadName(displayName));
    }
}
