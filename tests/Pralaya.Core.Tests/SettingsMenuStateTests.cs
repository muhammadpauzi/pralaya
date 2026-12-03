using Pralaya.Core.UI;

namespace Pralaya.Core.Tests;

/**
 * Pengujian SettingsMenuState: perpindahan tab harus berputar di kedua arah dan menolak nomor tab di luar daftar.
 *
 * Kenapa dipisah ke file sendiri dari GameSettingsTests? Karena file ini fokus menguji mesin status (state)
 * navigasi tab UI tanpa menyentuh file JSON atau logika penyimpanan, dan bisa berjalan tanpa MonoGame/GPU.
 * Konteks: Dipanggil oleh SettingsScreen saat pemain berpindah antar tab (Graphics, Audio, Controls) via tombol tab atau klik mouse.
 */
public sealed class SettingsMenuStateTests
{
    // Navigasi keyboard/gamepad memakai geseran relatif (-1/+1): dari tab pertama ke kiri melompat ke tab terakhir,
    // dan dari tab terakhir ke kanan kembali ke tab pertama agar pengguna tidak pernah mentok.
    // Contoh: Dari tab awal Graphics (0), MoveTab(-1) pindah ke Controls (2); MoveTab(1) kembali ke Graphics (0).
    [Fact]
    public void MoveTab_WrapsAroundInBothDirections()
    {
        var state = new SettingsMenuState();

        state.MoveTab(-1);
        Assert.Equal(SettingsTab.Controls, state.CurrentTab);

        state.MoveTab(1);
        Assert.Equal(SettingsTab.Graphics, state.CurrentTab);
    }

    // Klik mouse memakai indeks tab langsung (SetTab): nomor tab negatif atau di luar batas harus diabaikan
    // tanpa error sehingga tab aktif saat ini tetap aman.
    // Contoh: Sudah berada di tab Audio (1), lalu SetTab(-1) dan SetTab(3) dipanggil -> tab tetap Audio.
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
