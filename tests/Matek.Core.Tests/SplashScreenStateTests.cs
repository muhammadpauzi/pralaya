using Matek.Core.UI;

namespace Matek.Core.Tests;

public sealed class SplashScreenStateTests
{
    [Fact]
    public void Update_FadesInHoldsFadesOut_AndFinishes()
    {
        // Arrange
        var splashState = new SplashScreenState(fadeInSeconds: 0.5f, holdSeconds: 1.0f, fadeOutSeconds: 0.5f);

        // Act & Assert: fade-in
        splashState.Update(0.25f);
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: hold
        splashState.Update(0.50f);
        Assert.Equal(1.0f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: fade-out
        splashState.Update(1.00f);
        Assert.Equal(0.5f, splashState.Alpha, precision: 3);
        Assert.False(splashState.IsFinished);

        // Act & Assert: finished
        splashState.Update(0.30f);
        Assert.Equal(0.0f, splashState.Alpha, precision: 3);
        Assert.True(splashState.IsFinished);
    }

    [Fact]
    public void Skip_ImmediatelyFinishesSplash()
    {
        // Arrange
        var splashState = new SplashScreenState();

        // Act
        splashState.Skip();

        // Assert
        Assert.True(splashState.IsFinished);
        Assert.Equal(0f, splashState.Alpha);
    }
}
