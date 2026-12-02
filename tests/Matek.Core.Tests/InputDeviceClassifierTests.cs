using Matek.Core.Input;

namespace Matek.Core.Tests;

public sealed class InputDeviceClassifierTests
{
    [Theory]
    [InlineData("PS5 Controller", InputDeviceKind.PlayStation)]
    [InlineData("Sony Interactive Entertainment Wireless Controller", InputDeviceKind.PlayStation)]
    [InlineData("DualSense Wireless Controller", InputDeviceKind.PlayStation)]
    [InlineData("Xbox Series X Controller", InputDeviceKind.Xbox)]
    [InlineData("Generic USB Gamepad", InputDeviceKind.Xbox)]
    [InlineData(null, InputDeviceKind.Xbox)]
    public void FromGamePadName_DetectsPlayStationElseDefaultsToXbox(string? displayName, InputDeviceKind expectedKind)
    {
        // Act & Assert
        Assert.Equal(expectedKind, InputDeviceClassifier.FromGamePadName(displayName));
    }
}
