using System.Text;
using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Layar Main Menu bergaya panel taktis: latar dunia 3D yang di-blur, daftar menu rata kiri
/// dengan garis pemisah, dan highlight abu transparan + bar aksen oranye pada item aktif.
/// Mendukung Mouse (hover/klik), Keyboard (WASD/Panah + Enter), dan GamePad.
/// </summary>
public sealed class MainMenuScreen
{
    private const int MenuWidthPx = 292;
    private const int ItemHeightPx = 44;
    private const int ItemSpacingPx = 2;
    private const int AccentBarWidthPx = 5;
    private const int TextIndentPx = 26;
    private const float LabelTrackingPx = 2f;
    private const float TitleScale = 0.6f;
    private const float TitleTrackingPx = 4f;

    private static readonly Color AccentColor = new(232, 150, 40);
    private static readonly Color IdleTextColor = new(196, 196, 196);
    private static readonly Color MutedTextColor = new(150, 150, 150);

    // Pre-alokasi buffer sekali saat konstruksi agar tidak memicu Garbage Collector di dalam Draw()
    private readonly StringBuilder _lineBuffer = new(64);
    private readonly RectI[] _buttonRects = new RectI[MainMenuState.Labels.Length];

    public MainMenuState State { get; } = new();

    public MainMenuOption? Update(InputRouter inputRouter, Viewport viewport)
    {
        // Hitung ulang koordinat tombol tiap frame agar tetap pada posisinya jika window di-resize
        ComputeButtonLayout(viewport);

        // Navigasi naik/turun memakai Keyboard (W/S/Panah) atau GamePad (D-Pad/Stick)
        if (inputRouter.IsMenuUpPressed())
        {
            State.MoveSelection(-1);
        }
        else if (inputRouter.IsMenuDownPressed())
        {
            State.MoveSelection(1);
        }

        // Hit-test posisi kursor mouse terhadap kotak setiap tombol
        Point mousePoint = inputRouter.MousePosition;
        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            if (_buttonRects[buttonIndex].Contains(mousePoint.X, mousePoint.Y))
            {
                State.SetSelection(buttonIndex);
                if (inputRouter.IsLeftClickJustPressed)
                {
                    return State.CurrentOption;
                }
            }
        }

        // Konfirmasi pilihan dengan Enter, Space, atau tombol A di GamePad
        if (inputRouter.IsMenuConfirmPressed())
        {
            return State.CurrentOption;
        }

        return null;
    }

    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        Texture2D? blurredBackdrop,
        SpriteFont? titleFont,
        SpriteFont? terminalFont,
        Viewport viewport)
    {
        graphicsDevice.Clear(Color.Black);
        ComputeButtonLayout(viewport);

        // SamplerState.LinearClamp membuat backdrop resolusi rendah ter-upscale halus (efek blur)
        // sekaligus menghaluskan tepi huruf saat di-scale
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        var screenRectangle = new Rectangle(0, 0, viewport.Width, viewport.Height);
        if (blurredBackdrop is not null)
        {
            spriteBatch.Draw(blurredBackdrop, screenRectangle, Color.White);
        }

        // Lapisan gelap transparan agar teks tetap kontras di atas latar yang di-blur
        spriteBatch.Draw(pixelTexture, screenRectangle, new Color(8, 10, 14) * 0.55f);
        DrawEdgeTicks(spriteBatch, pixelTexture, viewport);

        // Highlight item aktif (abu transparan + bar aksen oranye) dan garis pemisah item lain
        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            RectI buttonBounds = _buttonRects[buttonIndex];
            if (buttonIndex == State.SelectedIndex)
            {
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(buttonBounds.X, buttonBounds.Y, buttonBounds.Width, buttonBounds.Height),
                    Color.White * 0.16f
                );
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(buttonBounds.X, buttonBounds.Y, AccentBarWidthPx, buttonBounds.Height),
                    AccentColor
                );
            }
            else
            {
                spriteBatch.Draw(
                    pixelTexture,
                    new Rectangle(buttonBounds.X, buttonBounds.Y + buttonBounds.Height - 1, buttonBounds.Width, 1),
                    Color.White * 0.22f
                );
            }
        }

        // Jika font belum tersedia, lewati teks dengan aman
        SpriteFont? bodyFont = terminalFont ?? titleFont;
        if (bodyFont is null)
        {
            spriteBatch.End();
            return;
        }

        RectI firstButton = _buttonRects[0];
        int menuLeft = firstButton.X;

        // Header: breadcrumb kecil, judul besar, lalu garis bawah tipis seperti panel taktis
        _lineBuffer.Clear();
        _lineBuffer.Append("ISOMETRIC SURVIVAL // ");
        var breadcrumbPosition = new Vector2(menuLeft, firstButton.Y - 128);
        DrawTrackedText(spriteBatch, bodyFont, _lineBuffer, breadcrumbPosition, MutedTextColor, 1f, LabelTrackingPx);

        float breadcrumbWidth = bodyFont.MeasureString(_lineBuffer).X + (_lineBuffer.Length * LabelTrackingPx);
        _lineBuffer.Clear();
        _lineBuffer.Append("MAIN MENU");
        DrawTrackedText(
            spriteBatch,
            bodyFont,
            _lineBuffer,
            breadcrumbPosition + new Vector2(breadcrumbWidth, 0f),
            AccentColor,
            1f,
            LabelTrackingPx
        );

        if (titleFont is not null)
        {
            _lineBuffer.Clear();
            _lineBuffer.Append("MATEK");
            DrawTrackedText(
                spriteBatch,
                titleFont,
                _lineBuffer,
                new Vector2(menuLeft, firstButton.Y - 106),
                Color.White,
                TitleScale,
                TitleTrackingPx
            );
        }

        spriteBatch.Draw(pixelTexture, new Rectangle(menuLeft, firstButton.Y - 40, MenuWidthPx, 1), Color.White * 0.22f);

        // Label menu rata kiri dengan indentasi, dipusatkan vertikal di dalam tiap item
        float labelHeight = bodyFont.LineSpacing;
        for (int buttonIndex = 0; buttonIndex < MainMenuState.Labels.Length; buttonIndex++)
        {
            bool isSelected = buttonIndex == State.SelectedIndex;
            RectI buttonBounds = _buttonRects[buttonIndex];

            _lineBuffer.Clear();
            _lineBuffer.Append(MainMenuState.Labels[buttonIndex]);
            DrawTrackedText(
                spriteBatch,
                bodyFont,
                _lineBuffer,
                new Vector2(buttonBounds.X + TextIndentPx, buttonBounds.Y + ((buttonBounds.Height - labelHeight) * 0.5f)),
                isSelected ? Color.White : IdleTextColor,
                1f,
                LabelTrackingPx
            );
        }

        // Petunjuk kontrol di pojok kiri bawah
        _lineBuffer.Clear();
        _lineBuffer.Append("[W/S] NAVIGATE     [ENTER] SELECT");
        DrawTrackedText(
            spriteBatch,
            bodyFont,
            _lineBuffer,
            new Vector2(menuLeft, viewport.Height - 56),
            MutedTextColor,
            1f,
            LabelTrackingPx
        );

        spriteBatch.End();
    }

    private void ComputeButtonLayout(Viewport viewport)
    {
        // Daftar menu menempel di sisi kiri, mulai dari tengah layar ke bawah
        int startX = Math.Max(40, (int)(viewport.Width * 0.07f));
        int startY = viewport.Height / 2;

        for (int buttonIndex = 0; buttonIndex < _buttonRects.Length; buttonIndex++)
        {
            _buttonRects[buttonIndex] = new RectI(
                startX,
                startY + (buttonIndex * (ItemHeightPx + ItemSpacingPx)),
                MenuWidthPx,
                ItemHeightPx
            );
        }
    }

    private static void DrawTrackedText(
        SpriteBatch spriteBatch,
        SpriteFont font,
        StringBuilder text,
        Vector2 position,
        Color color,
        float scale,
        float trackingPx)
    {
        // Tracking (jarak antar huruf) ditambah sementara lewat SpriteFont.Spacing; font dipakai bersama HUD
        // sehingga nilai aslinya dikembalikan. DrawString menghitung posisi glyph saat dipanggil, jadi aman.
        float originalSpacing = font.Spacing;
        font.Spacing = originalSpacing + (trackingPx / scale);
        spriteBatch.DrawString(font, text, position, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        font.Spacing = originalSpacing;
    }

    private static void DrawEdgeTicks(SpriteBatch spriteBatch, Texture2D pixelTexture, Viewport viewport)
    {
        // Garis-garis tick tipis di tepi kiri & kanan layar sebagai ornamen HUD
        const int tickStepPx = 54;
        Color tickColor = Color.White * 0.28f;

        for (int tickY = 40, tickIndex = 0; tickY < viewport.Height - 30; tickY += tickStepPx, tickIndex++)
        {
            int tickLength = tickIndex % 3 == 0 ? 34 : 20;
            spriteBatch.Draw(pixelTexture, new Rectangle(10, tickY, tickLength, 1), tickColor);
            spriteBatch.Draw(pixelTexture, new Rectangle(viewport.Width - 10 - tickLength, tickY, tickLength, 1), tickColor);
        }
    }
}
