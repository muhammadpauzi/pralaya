using System.Text;
using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Menu jeda bergaya terminal amber, konsisten dengan Main Menu: dunia 3D digelapkan, grid noise
/// ASCII tipis, judul "SYSTEM PAUSED" ber-glitch, daftar tombol <see cref="TerminalMenuList"/>,
/// scanline CRT, dan bar key-cap kontrol di dasar layar. Tanpa PNG maupun alokasi per-frame.
/// </summary>
public sealed class PauseMenuScreen
{
    private const int HintBottomMarginPx = 18;
    private const string TitleText = "SYSTEM PAUSED";
    private const string SubtitleText = "// SIMULATION HALTED";

    private readonly StringBuilder _lineBuffer = new(256);
    private readonly TerminalMenuList _menuList = new(PauseMenuState.Labels.Length);
    private InputDeviceKind _activeDevice;
    private SpriteFont? _lastFont;
    private float _titleTop;

    public PauseMenuState State { get; } = new();
    public bool IsVisible => State.IsVisible;

    public PauseMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;

        if ( inputRouter.IsPauseTogglePressed() )
        {
            State.Toggle();
            return null;
        }

        if ( !State.IsVisible )
        {
            return null;
        }

        ComputeLayout(viewport, _lastFont);

        if ( inputRouter.IsMenuUpPressed() )
        {
            State.MoveSelection(-1);
        }
        else if ( inputRouter.IsMenuDownPressed() )
        {
            State.MoveSelection(1);
        }

        int pointerIndex = _menuList.FindPointerSelection(inputRouter);
        if ( pointerIndex >= 0 )
        {
            State.SetSelection(pointerIndex);
            if ( inputRouter.IsLeftClickJustPressed )
            {
                return HandleConfirm();
            }
        }

        if ( inputRouter.IsMenuConfirmPressed() )
        {
            return HandleConfirm();
        }

        return null;
    }

    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? terminalFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        if ( !State.IsVisible )
        {
            return;
        }

        _lastFont = terminalFont;
        ComputeLayout(viewport, terminalFont);

        float glitchIntensity = AsciiGlitch.BurstIntensity(totalSeconds);
        uint glitchSeed = ( uint )( totalSeconds * 24f );
        float centerX = viewport.Width * 0.5f;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, null, null);

        // Dunia 3D tetap terlihat samar di belakang, digelapkan agar menu kontras
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.8f);

        if ( terminalFont is not null )
        {
            TerminalTheme.DrawNoiseField(spriteBatch, terminalFont, _lineBuffer, viewport, totalSeconds, glitchIntensity, baseOpacity: 0.04f);

            _lineBuffer.Clear();
            AsciiGlitch.AppendGlitched(_lineBuffer, TitleText, 0.3f * glitchIntensity, glitchSeed, AsciiGlitch.NoiseGlyphs);
            TerminalTheme.DrawCenteredTrackedText(spriteBatch, terminalFont, _lineBuffer, centerX, _titleTop, TerminalTheme.Amber);

            _lineBuffer.Clear();
            _lineBuffer.Append(SubtitleText);
            TerminalTheme.DrawCenteredTrackedText(
                spriteBatch,
                terminalFont,
                _lineBuffer,
                centerX,
                _titleTop + terminalFont.LineSpacing,
                TerminalTheme.AmberDim
            );

            _menuList.Draw(
                spriteBatch,
                pixelTexture,
                terminalFont,
                PauseMenuState.Labels,
                State.SelectedIndex,
                totalSeconds,
                glitchIntensity,
                glitchSeed
            );
        }

        SpriteFont? hintFont = smallFont ?? terminalFont;
        if ( hintFont is not null )
        {
            ControlHintBar.DrawCenteredAtBottom(
                spriteBatch,
                pixelTexture,
                hintFont,
                ControlHints.PauseMenu(_activeDevice),
                viewport,
                HintBottomMarginPx
            );
        }

        TerminalTheme.DrawCrtOverlay(spriteBatch, pixelTexture, viewport, glitchIntensity);
        spriteBatch.End();
    }

    private PauseMenuOption HandleConfirm()
    {
        PauseMenuOption chosenOption = State.CurrentOption;
        if ( chosenOption == PauseMenuOption.Resume )
        {
            State.IsVisible = false;
        }

        return chosenOption;
    }

    private void ComputeLayout(Viewport viewport, SpriteFont? font)
    {
        // Blok = judul + subjudul + jeda 1.5 baris + tombol, dipusatkan vertikal
        float lineHeight = font?.LineSpacing ?? 17f;
        float headerHeight = lineHeight * 3.5f;
        float blockHeight = headerHeight + _menuList.Height(font);

        _titleTop = MathF.Round(Math.Max(20f, ( viewport.Height - blockHeight ) * 0.5f));
        _menuList.Layout(viewport.Width * 0.5f, _titleTop + headerHeight, font);
    }
}
