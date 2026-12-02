using Matek.Core.UI;

namespace Matek.Core.Tests;

public sealed class StartScreenArgumentsTests
{
    [Theory]
    [InlineData(new string[0], GameScreenId.MainMenu)]
    [InlineData(new[] { "--screen", "gameplay" }, GameScreenId.Gameplay)]
    [InlineData(new[] { "--screen", "Splash" }, GameScreenId.Splash)]
    [InlineData(new[] { "--screen" }, GameScreenId.MainMenu)]
    [InlineData(new[] { "--screen", "nope" }, GameScreenId.MainMenu)]
    [InlineData(new[] { "--screen", "7" }, GameScreenId.MainMenu)]
    public void Parse_ReturnsRequestedScreenOrFallback(string[] arguments, GameScreenId expectedScreen)
    {
        // Act
        GameScreenId startScreen = StartScreenArguments.Parse(arguments, GameScreenId.MainMenu);

        // Assert
        Assert.Equal(expectedScreen, startScreen);
    }
}
