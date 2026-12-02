using Matek.Core.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NumericVector2 = System.Numerics.Vector2;

namespace Matek.Engine.Input;

/// <summary>
/// Router input terpadu tanpa alokasi GC yang mendukung Keyboard (WASD/Panah + Enter/Esc),
/// Mouse (hover/klik), dan GamePad.
/// </summary>
public sealed class InputRouter
{
    private KeyboardState _previousKeyboardState;
    private KeyboardState _currentKeyboardState;
    private MouseState _previousMouseState;
    private MouseState _currentMouseState;
    private GamePadState _previousGamePadState;
    private GamePadState _currentGamePadState;
    private InputDeviceKind _connectedGamePadKind = InputDeviceKind.Xbox;

    public Point MousePosition => _currentMouseState.Position;

    /// <summary>
    /// True hanya pada frame mouse bergeser. Hover memakai ini supaya kursor yang diam di atas tombol
    /// tidak terus-menerus merebut pilihan dari keyboard/GamePad.
    /// </summary>
    public bool HasMouseMoved => _currentMouseState.Position != _previousMouseState.Position;

    /// <summary>Perangkat yang terakhir disentuh pemain; dipakai UI untuk memilih label petunjuk kontrol.</summary>
    public InputDeviceKind ActiveDevice { get; private set; } = InputDeviceKind.KeyboardMouse;

    public bool IsLeftClickJustPressed =>
        _currentMouseState.LeftButton == ButtonState.Pressed &&
        _previousMouseState.LeftButton == ButtonState.Released;

    public void Update()
    {
        _previousKeyboardState = _currentKeyboardState;
        _previousMouseState = _currentMouseState;
        _previousGamePadState = _currentGamePadState;

        _currentKeyboardState = Keyboard.GetState();
        _currentMouseState = Mouse.GetState();
        _currentGamePadState = GamePad.GetState(PlayerIndex.One);

        UpdateActiveDevice();
    }

    private void UpdateActiveDevice()
    {
        // Merek GamePad cukup dibaca sekali saat tersambung, bukan setiap frame
        if ( _currentGamePadState.IsConnected && !_previousGamePadState.IsConnected )
        {
            _connectedGamePadKind = InputDeviceClassifier.FromGamePadName(GamePad.GetCapabilities(PlayerIndex.One).DisplayName);
        }

        bool isGamePadTouched = _currentGamePadState.IsConnected && (
            _currentGamePadState.Buttons != _previousGamePadState.Buttons ||
            _currentGamePadState.DPad != _previousGamePadState.DPad ||
            _currentGamePadState.ThumbSticks.Left.LengthSquared() > 0.25f
        );

        if ( isGamePadTouched )
        {
            ActiveDevice = _connectedGamePadKind;
        }
        else if ( _currentKeyboardState.GetPressedKeyCount() > 0 ||
                  _currentMouseState.Position != _previousMouseState.Position ||
                  _currentMouseState.LeftButton == ButtonState.Pressed )
        {
            ActiveDevice = InputDeviceKind.KeyboardMouse;
        }
    }

    public bool IsPauseTogglePressed() =>
        IsKeyJustPressed(Keys.Escape) ||
        IsButtonJustPressed(Buttons.Start);

    public bool IsMenuUpPressed() =>
        IsKeyJustPressed(Keys.W) ||
        IsKeyJustPressed(Keys.Up) ||
        IsButtonJustPressed(Buttons.DPadUp) ||
        ( _currentGamePadState.ThumbSticks.Left.Y > 0.5f && _previousGamePadState.ThumbSticks.Left.Y <= 0.5f );

    public bool IsMenuDownPressed() =>
        IsKeyJustPressed(Keys.S) ||
        IsKeyJustPressed(Keys.Down) ||
        IsButtonJustPressed(Buttons.DPadDown) ||
        ( _currentGamePadState.ThumbSticks.Left.Y < -0.5f && _previousGamePadState.ThumbSticks.Left.Y >= -0.5f );

    public bool IsMenuConfirmPressed() =>
        IsKeyJustPressed(Keys.Enter) ||
        IsKeyJustPressed(Keys.Space) ||
        IsButtonJustPressed(Buttons.A);

    public NumericVector2 GetIsometricMoveVector()
    {
        float inputX = 0f;
        float inputY = 0f;

        if ( _currentKeyboardState.IsKeyDown(Keys.W) || _currentKeyboardState.IsKeyDown(Keys.Up) )
        {
            inputY -= 1f;
        }

        if ( _currentKeyboardState.IsKeyDown(Keys.S) || _currentKeyboardState.IsKeyDown(Keys.Down) )
        {
            inputY += 1f;
        }

        if ( _currentKeyboardState.IsKeyDown(Keys.A) || _currentKeyboardState.IsKeyDown(Keys.Left) )
        {
            inputX -= 1f;
        }

        if ( _currentKeyboardState.IsKeyDown(Keys.D) || _currentKeyboardState.IsKeyDown(Keys.Right) )
        {
            inputX += 1f;
        }

        if ( _currentGamePadState.IsConnected )
        {
            Vector2 leftStick = _currentGamePadState.ThumbSticks.Left;
            if ( leftStick.LengthSquared() > 0.04f )
            {
                inputX = leftStick.X;
                inputY = -leftStick.Y;
            }
        }

        if ( inputX == 0f && inputY == 0f )
        {
            return NumericVector2.Zero;
        }

        // Putar vektor input layar sebesar 45 derajat agar selaras dengan sudut kamera isometrik
        const float inverseSqrt2 = 0.70710678f;
        float worldX = ( inputX + inputY ) * inverseSqrt2;
        float worldZ = ( inputY - inputX ) * inverseSqrt2;
        return new NumericVector2(worldX, worldZ);
    }

    private bool IsKeyJustPressed(Keys key) =>
        _currentKeyboardState.IsKeyDown(key) && !_previousKeyboardState.IsKeyDown(key);

    private bool IsButtonJustPressed(Buttons button) =>
        _currentGamePadState.IsButtonDown(button) && !_previousGamePadState.IsButtonDown(button);
}
