using Matek.Core.UI;

namespace Matek.Core.Tests;

public sealed class MainMenuStateTests
{
    [Fact]
    public void MoveSelection_WrapsAroundTopAndBottom()
    {
        // Arrange
        var menuState = new MainMenuState();
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);

        // Act & Assert: wrap top -> bottom
        menuState.MoveSelection(-1);
        Assert.Equal(MainMenuOption.Quit, menuState.CurrentOption);

        // Act & Assert: wrap bottom -> top
        menuState.MoveSelection(1);
        Assert.Equal(MainMenuOption.StartNewGame, menuState.CurrentOption);
    }

    [Fact]
    public void SetSelection_IgnoresOutOfRangeIndices()
    {
        // Arrange
        var menuState = new MainMenuState();

        // Act & Assert
        menuState.SetSelection(1);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);

        menuState.SetSelection(99);
        Assert.Equal(MainMenuOption.Settings, menuState.CurrentOption);
    }
}
