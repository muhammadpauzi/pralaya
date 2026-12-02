using Matek.Core.Input;
using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Components;
using Matek.Engine.UI.Layout;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Screens;

/**
 * Layar Settings: judul "SETTINGS", tiga tab di atas (GRAPHICS, AUDIO, CONTROLS), area isi tab,
 * dan bar petunjuk tombol. Semuanya rata tengah di atas latar hitam.
 * Isi tiap tab belum dibuat (hanya tulisan penanda); kerangka tab, input, dan tata letaknya sudah siap dipakai.
 * Tab aktif disimpan di SettingsMenuState (Matek.Core); kelas ini hanya mengurus input dan menggambar.
 */
public sealed class SettingsScreen
{
    // Jarak bar petunjuk tombol dari tepi bawah layar (pixel), disamakan dengan layar lain.
    private const int HintBottomMarginPx = 18;
    // Jarak judul ke tab, dan tab ke isi (pixel).
    private const float TitleGapPx = 28f;
    private const float ContentGapPx = 48f;
    private const string TitleText = "SETTINGS";
    private const string PlaceholderText = "COMING SOON";

    private readonly UITabBar _tabBar = new(SettingsMenuState.Labels.Length);
    private InputDeviceKind _activeDevice;
    // Tinggi baris font perkiraan sebelum font asli dimuat, agar Update bisa menghitung area klik tab.
    private float _titleLineHeight = 77f;
    private float _contentLineHeight = 22f;
    // Hasil perhitungan tata letak: garis tengah X dan sisi atas judul, tab, dan isi (pixel).
    private float _centerX;
    private float _titleTop;
    private float _tabTop;
    private float _contentTop;

    // Menyimpan tab yang sedang aktif.
    public SettingsMenuState State { get; } = new();

    /**
     * Memproses input satu frame. Mengembalikan true jika pemain minta kembali (Esc/Start),
     * supaya SurvivalGame yang memutuskan layar tujuannya.
     */
    public bool Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;
        ComputeLayout(viewport);

        // Pindah tab lewat A/D, panah kiri/kanan, D-Pad, atau stik kiri; berputar dari ujung ke ujung.
        if ( inputRouter.IsMenuLeftPressed() )
        {
            State.MoveTab(-1);
        }
        else if ( inputRouter.IsMenuRightPressed() )
        {
            State.MoveTab(1);
        }

        // Mouse: klik tab untuk berpindah (hover saja tidak berpindah, supaya tidak berpindah tak sengaja).
        var pointerIndex = _tabBar.FindPointerSelection(inputRouter);
        if ( pointerIndex >= 0 && inputRouter.IsLeftClickJustPressed )
        {
            State.SetTab(pointerIndex);
        }

        // Esc atau Start berarti kembali.
        return inputRouter.IsPauseTogglePressed();
    }

    // Menggambar seluruh layar Settings untuk satu frame; layar dibersihkan hitam karena tidak menampilkan dunia 3D.
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? titleFont,
        SpriteFont? uiFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        graphicsDevice.Clear(Color.Black);

        if ( titleFont is not null )
        {
            _titleLineHeight = titleFont.LineSpacing;
        }

        if ( uiFont is not null )
        {
            _contentLineHeight = uiFont.LineSpacing;
        }

        ComputeLayout(viewport);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);

        // Efek latar: debu emas melayang di belakang semua elemen.
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);

        if ( titleFont is not null )
        {
            UITheme.DrawCenteredText(spriteBatch, titleFont, TitleText, _centerX, _titleTop, UITheme.GoldLight);
        }

        if ( uiFont is not null )
        {
            _tabBar.Draw(spriteBatch, uiFont, SettingsMenuState.Labels, State.SelectedIndex, totalSeconds);
            UITheme.DrawCenteredText(spriteBatch, uiFont, PlaceholderText, _centerX, _contentTop, UITheme.GoldMuted);
        }

        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
        {
            ControlHintBar.DrawCenteredAtBottom(
                spriteBatch,
                pixelTexture,
                hintFont,
                ControlHints.Settings(_activeDevice),
                viewport,
                HintBottomMarginPx
            );
        }

        spriteBatch.End();
    }

    // Menghitung posisi judul, tab, dan isi agar seluruh blok berada tepat di tengah layar secara vertikal.
    private void ComputeLayout(Viewport viewport)
    {
        var blockHeight = _titleLineHeight + TitleGapPx + UITabBar.Height + ContentGapPx + _contentLineHeight;

        _centerX = viewport.Width * 0.5f;
        _titleTop = UILayout.CenteredTop(viewport.Height, blockHeight);
        _tabTop = _titleTop + _titleLineHeight + TitleGapPx;
        _contentTop = _tabTop + UITabBar.Height + ContentGapPx;
        _tabBar.Layout(_centerX, _tabTop);
    }
}
