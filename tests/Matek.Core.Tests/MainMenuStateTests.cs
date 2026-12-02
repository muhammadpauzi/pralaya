using Matek.Core.UI;

namespace Matek.Core.Tests;

/// <summary>
/// Unit test untuk <c>MainMenuState</c>: state murni menu utama (indeks item terpilih).
/// State dipisah dari renderer (MainMenuScreen di Matek.Engine), sehingga logika navigasi
/// bisa dites tanpa GraphicsDevice, keyboard, atau gamepad sungguhan.
/// </summary>
public sealed class MainMenuStateTests
{
    // [Fact]: test tunggal dengan skenario tetap, tanpa data parameter.
    /// <summary>
    /// Memastikan navigasi melingkar (wrap-around): naik dari item pertama lompat ke item terakhir,
    /// dan turun dari item terakhir kembali ke item pertama, jadi pemain tidak "mentok".
    /// </summary>
    [Fact]
    public void MoveSelection_WrapsAroundTopAndBottom()
    {
        // Arrange: menu baru harus mulai di item pertama (StartNewGame).
        var menuState = new MainMenuState();
        // Assert awal ini memvalidasi asumsi test; jika default berubah, kegagalannya jelas di sini.
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);

        // Act & Assert: wrap top -> bottom
        // -1 = naik satu; dari indeks 0 harus memutar ke item terakhir (Quit), bukan indeks negatif.
        menuState.MoveSelection(-1);
        Assert.Equal(MainMenuOption.Quit, menuState.CurrentOption);

        // Act & Assert: wrap bottom -> top
        // +1 = turun satu; dari item terakhir harus kembali ke indeks 0, bukan keluar batas array.
        menuState.MoveSelection(1);
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);
    }

    /// <summary>
    /// Memastikan SetSelection (dipakai saat mouse hover di item) menerima indeks valid
    /// dan mengabaikan indeks di luar rentang tanpa exception, sehingga pilihan lama tetap dipertahankan.
    /// </summary>
    [Fact]
    public void SetSelection_IgnoresOutOfRangeIndices()
    {
        // Arrange: menu baru dengan pilihan default.
        var menuState = new MainMenuState();

        // Act & Assert: beberapa langkah berurutan, tiap langkah langsung dicek hasilnya.
        // Indeks 1 valid -> pilihan pindah ke Settings.
        menuState.SetSelection(1);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);

        // Edge case: indeks 99 di luar rentang -> diabaikan, pilihan tetap Settings.
        menuState.SetSelection(99);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);
    }
}
