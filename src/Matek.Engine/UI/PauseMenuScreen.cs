using System.Text;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Menu jeda ASCII taktis yang terpusat secara matematis terhadap viewport.
/// Mendukung Mouse, Keyboard, dan GamePad tanpa PNG eksternal maupun alokasi per-frame.
/// </summary>
public sealed class PauseMenuScreen
{
    private const int PanelWidthPx = 360;
    private const int PanelHeightPx = 220;
    private const int PanelCharsWide = 34;
    private const int ButtonWidthPx = 280;
    private const int RowHeightPx = 34;

    private readonly StringBuilder _lineBuffer = new(64);
    private readonly RectI[] _buttonRects = new RectI[PauseMenuState.Labels.Length];

    public PauseMenuState State { get; } = new();
    public bool IsVisible => State.IsVisible;

    public PauseMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        if ( inputRouter.IsPauseTogglePressed() )
        {
            State.Toggle();
            return null;
        }

        if ( !State.IsVisible )
        {
            return null;
        }

        ComputeButtonLayout(viewport);

        if ( inputRouter.IsMenuUpPressed() )
        {
            State.MoveSelection(-1);
        }
        else if ( inputRouter.IsMenuDownPressed() )
        {
            State.MoveSelection(1);
        }

        Point mousePoint = inputRouter.MousePosition;
        for ( int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++ )
        {
            if ( _buttonRects[buttonIndex].Contains(mousePoint.X, mousePoint.Y) )
            {
                // Hover hanya merebut pilihan saat mouse bergerak, jadi navigasi keyboard tidak dibatalkan paksa
                if ( inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed )
                {
                    State.SetSelection(buttonIndex);
                }

                if ( inputRouter.IsLeftClickJustPressed )
                {
                    return HandleConfirm();
                }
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
        Viewport viewport,
        Effect? pauseButtonEffect = null,
        float totalSeconds = 0f)
    {
        if ( !State.IsVisible )
        {
            return;
        }

        ComputeButtonLayout(viewport);

        // Gelapkan latar gameplay di belakang menu jeda
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.65f);

        RectI panelBounds = TerminalLayout.CenterRect(viewport.Width, viewport.Height, PanelWidthPx, PanelHeightPx);
        var panelRectangle = new Rectangle(panelBounds.X, panelBounds.Y, panelBounds.Width, panelBounds.Height);

        spriteBatch.Draw(pixelTexture, panelRectangle, new Color(12, 18, 16, 235));
        DrawBorderRect(spriteBatch, pixelTexture, panelRectangle, new Color(90, 210, 150), 2);
        spriteBatch.End();

        // Gambar setiap tombol menu (memakai shader PauseButton.fx jika tersedia)
        for ( int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++ )
        {
            bool isSelected = buttonIndex == State.SelectedIndex;
            RectI buttonBounds = _buttonRects[buttonIndex];
            var buttonRectangle = new Rectangle(buttonBounds.X, buttonBounds.Y, buttonBounds.Width, buttonBounds.Height);

            if ( pauseButtonEffect is not null )
            {
                pauseButtonEffect.Parameters["Time"]?.SetValue(totalSeconds);
                pauseButtonEffect.Parameters["Hovered"]?.SetValue(isSelected ? 1.0f : 0.0f);
                spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, effect: pauseButtonEffect);
                spriteBatch.Draw(pixelTexture, buttonRectangle, Color.White);
                spriteBatch.End();
            }
            else
            {
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
                Color backgroundColor = isSelected ? new Color(36, 84, 62, 240) : new Color(18, 28, 24, 210);
                Color borderColor = isSelected ? new Color(120, 255, 190) : new Color(55, 110, 85);
                spriteBatch.Draw(pixelTexture, buttonRectangle, backgroundColor);
                DrawBorderRect(spriteBatch, pixelTexture, buttonRectangle, borderColor, 1);
                spriteBatch.End();
            }
        }

        if ( terminalFont is null )
        {
            return;
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);

        _lineBuffer.Clear();
        TerminalLayout.AppendBoxedLine(_lineBuffer, "SYSTEM PAUSED", PanelCharsWide - 2);
        Vector2 titleSize = terminalFont.MeasureString(_lineBuffer);
        spriteBatch.DrawString(
            terminalFont,
            _lineBuffer,
            new Vector2(panelBounds.X + ( panelBounds.Width - titleSize.X ) * 0.5f, panelBounds.Y + 18f),
            new Color(140, 255, 195)
        );

        for ( int buttonIndex = 0; buttonIndex < PauseMenuState.Labels.Length; buttonIndex++ )
        {
            bool isSelected = buttonIndex == State.SelectedIndex;
            _lineBuffer.Clear();
            _lineBuffer.Append(isSelected ? "> " : "  ");
            _lineBuffer.Append(PauseMenuState.Labels[buttonIndex]);
            _lineBuffer.Append(isSelected ? " <" : "  ");

            Vector2 labelSize = terminalFont.MeasureString(_lineBuffer);
            RectI buttonBounds = _buttonRects[buttonIndex];
            spriteBatch.DrawString(
                terminalFont,
                _lineBuffer,
                new Vector2(
                    buttonBounds.X + ( buttonBounds.Width - labelSize.X ) * 0.5f,
                    buttonBounds.Y + ( buttonBounds.Height - labelSize.Y ) * 0.5f
                ),
                isSelected ? new Color(190, 255, 220) : new Color(110, 175, 145)
            );
        }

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

    private void ComputeButtonLayout(Viewport viewport)
    {
        RectI panelBounds = TerminalLayout.CenterRect(viewport.Width, viewport.Height, PanelWidthPx, PanelHeightPx);
        int startX = panelBounds.X + ( ( panelBounds.Width - ButtonWidthPx ) / 2 );
        int startY = panelBounds.Y + 66;

        for ( int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++ )
        {
            _buttonRects[buttonIndex] = new RectI(
                startX,
                startY + ( buttonIndex * ( RowHeightPx + 10 ) ),
                ButtonWidthPx,
                RowHeightPx
            );
        }
    }

    private static void DrawBorderRect(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        Rectangle rectangle,
        Color color,
        int thickness)
    {
        spriteBatch.Draw(pixelTexture, new Rectangle(rectangle.X, rectangle.Y, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(rectangle.X, rectangle.Bottom - thickness, rectangle.Width, thickness), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(rectangle.X, rectangle.Y, thickness, rectangle.Height), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(rectangle.Right - thickness, rectangle.Y, thickness, rectangle.Height), color);
    }
}
