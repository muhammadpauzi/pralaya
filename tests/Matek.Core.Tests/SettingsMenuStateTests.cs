using Matek.Core.UI;

namespace Matek.Core.Tests;

/**
 * Pengujian SettingsMenuState: perpindahan tab harus berputar di kedua arah dan menolak nomor tab di luar daftar.
 */
public sealed class SettingsMenuStateTests
{
    // Dari tab pertama ke kiri harus melompat ke tab terakhir, dan dari tab terakhir ke kanan kembali ke pertama.
    [Fact]
    public void MoveTab_WrapsAroundInBothDirections()
    {
        var state = new SettingsMenuState();

        state.MoveTab(-1);
        Assert.Equal(SettingsTab.Controls, state.CurrentTab);

        state.MoveTab(1);
        Assert.Equal(SettingsTab.Graphics, state.CurrentTab);
    }

    // Nomor tab negatif atau terlalu besar diabaikan sehingga tab aktif tidak berubah.
    [Fact]
    public void SetTab_IgnoresOutOfRangeIndex()
    {
        var state = new SettingsMenuState();
        state.SetTab(1);

        state.SetTab(-1);
        state.SetTab(3);

        Assert.Equal(SettingsTab.Audio, state.CurrentTab);
    }
}
