using Matek.Core.Input;
using Matek.Core.Settings;
using Matek.Core.UI;
using Matek.Engine.Input;
using Matek.Engine.UI.Components;
using Matek.Engine.UI.Theme;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI.Screens;

/**
 * Layar Settings yang berfungsi penuh:
 * - Atas: label "SETTINGS" dan tab GRAPHICS | AUDIO | CONTROLS (UITabBar ukuran Small) dengan garis pemisah.
 * - Tengah: isi tab dalam UIScrollView (bisa di-scroll), tiap baris digambar oleh UISettingRow.
 * - Bawah: bar petunjuk tombol.
 * Nilai disimpan di GameSettings milik SurvivalGame; layar ini hanya mengubahnya lewat SettingsCatalog
 * dan melaporkan pengaturan yang berubah agar SurvivalGame bisa langsung menerapkannya.
 * Kontrol: Q/E atau LB/RB pindah tab, atas/bawah pilih baris, kiri/kanan ubah nilai, Enter membalik saklar,
 * mouse: arahkan untuk memilih, klik saklar/panah, seret slider, roda untuk scroll. Esc/B kembali.
 */
public sealed class SettingsScreen
{
    // Jarak tepi (pixel): bar atas dari tepi atas, label dari tepi kiri, dan bar petunjuk dari tepi bawah.
    private const int TopMarginPx = 18;
    private const int SideMarginPx = 32;
    private const int HintBottomMarginPx = 18;
    // Jarak garis pemisah ke area isi, dan lebar maksimal kolom isi (pixel).
    private const int ContentGapPx = 24;
    private const int MaxContentWidthPx = 720;
    private const string TitleText = "SETTINGS";

    // Jumlah baris terbanyak di antara semua tab, untuk ukuran array animasi (dibuat sekali).
    private static readonly int MaxRowCount = Math.Max(
        SettingsCatalog.GraphicsRows.Length,
        Math.Max(SettingsCatalog.AudioRows.Length, SettingsCatalog.ControlsRows.Length)
    );

    private readonly UITabBar _tabBar = new(SettingsMenuState.Labels.Length, UISize.Small);
    private readonly UIScrollView _scrollView = new();
    private readonly UISettingRow _rowRenderer = new();
    // Animasi sorotan tiap baris dan posisi saklar tiap baris Toggle.
    private readonly UIHoverAnimator _rowHighlight = new(MaxRowCount);
    private readonly UIHoverAnimator _toggleAmounts = new(MaxRowCount);
    // Posisi Y sisi atas tiap baris di dalam isi (koordinat content), dihitung ulang di ComputeLayout.
    private readonly float[] _rowTops = new float[MaxRowCount];

    private InputDeviceKind _activeDevice;
    // Font dari Draw terakhir, dipakai Update untuk menghitung lebar tab.
    private SpriteFont? _lastUiFont;
    // Tinggi bar petunjuk perkiraan sebelum font dimuat.
    private int _hintHeight = 22;
    private float _tabTop;
    private float _dividerY;
    // Status mouse: panah pemilih yang ditunjuk (-1/+1/0) dan apakah slider sedang diseret.
    private int _hoveredSide;
    private bool _isDraggingSlider;
    // Perlu menyamakan animasi saklar tanpa transisi pada frame berikutnya (setelah dibuka atau ganti tab).
    private bool _snapAnimations = true;

    // Menyimpan tab dan baris yang sedang aktif.
    public SettingsMenuState State { get; } = new();

    // Dipanggil saat layar dibuka: kembali ke tab pertama, isi paling atas, tanpa sisa animasi.
    public void Open()
    {
        State.Reset();
        _scrollView.ResetToTop();
        _isDraggingSlider = false;
        _snapAnimations = true;
    }

    /**
     * Memproses input satu frame. Mengembalikan true jika pemain minta kembali (Esc/Start/B).
     * changedSetting berisi pengaturan yang berubah frame ini (SettingId.None jika tidak ada),
     * supaya SurvivalGame bisa menerapkan grafis/suara saat itu juga.
     */
    public bool Update(InputRouter inputRouter, Viewport viewport, GameSettings settings, out SettingId changedSetting)
    {
        changedSetting = SettingId.None;
        _activeDevice = inputRouter.ActiveDevice;
        ComputeLayout(viewport);

        if ( inputRouter.IsMenuBackPressed() )
        {
            _isDraggingSlider = false;
            return true;
        }

        UpdateTabs(inputRouter);
        UpdateRowNavigation(inputRouter);
        UpdatePointer(inputRouter, settings, ref changedSetting);
        UpdateKeyboardAdjust(inputRouter, settings, ref changedSetting);
        return false;
    }

    // Menggambar seluruh layar Settings untuk satu frame; layar dibersihkan hitam karena tidak menampilkan dunia 3D.
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? uiFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds,
        GameSettings settings)
    {
        graphicsDevice.Clear(Color.Black);
        _lastUiFont = uiFont;
        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
        {
            _hintHeight = ControlHintBar.Height(hintFont);
        }

        ComputeLayout(viewport);
        UpdateAnimations(settings, totalSeconds);

        // Lapisan 1: latar debu emas, bar atas (judul + tab), dan garis pemisah.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);
        if ( uiFont is not null )
        {
            spriteBatch.DrawString(uiFont, TitleText, new Vector2(SideMarginPx, MathF.Round(_tabTop + ( ( _tabBar.Height - uiFont.LineSpacing ) * 0.5f ))), UITheme.TextActive);
            // Key-cap pindah tab di kiri/kanan deretan tab, mengikuti perangkat yang sedang dipakai (Q/E, LB/RB, L1/R1).
            var (previousKey, nextKey) = TabKeys(_activeDevice);
            _tabBar.Draw(spriteBatch, pixelTexture, uiFont, SettingsMenuState.Labels, State.SelectedIndex, totalSeconds, hintFont, previousKey, nextKey);
        }

        spriteBatch.Draw(pixelTexture, new Rectangle(0, ( int )_dividerY, viewport.Width, 1), UITheme.LineSubtle);
        spriteBatch.End();

        // Lapisan 2: isi tab di dalam area scroll yang terpotong (scissor).
        if ( uiFont is not null && hintFont is not null )
        {
            _scrollView.BeginClip(spriteBatch);
            DrawRows(spriteBatch, pixelTexture, uiFont, hintFont, settings);
            UIScrollView.EndClip(spriteBatch);
        }

        // Lapisan 3: scrollbar + bayangan tepi area scroll, lalu bar petunjuk tombol.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        _scrollView.DrawOverlay(spriteBatch, pixelTexture, Color.Black);
        if ( hintFont is not null )
        {
            ControlHintBar.DrawCenteredAtBottom(spriteBatch, pixelTexture, hintFont, ControlHints.Settings(_activeDevice), viewport, HintBottomMarginPx);
        }

        spriteBatch.End();
    }

    // Nama tombol pindah tab untuk key-cap di samping deretan tab.
    private static (string Previous, string Next) TabKeys(InputDeviceKind device) => device switch
    {
        InputDeviceKind.Xbox => ("LB", "RB"),
        InputDeviceKind.PlayStation => ("L1", "R1"),
        _ => ("Q", "E")
    };

    // Q/E, LB/RB, atau klik tab untuk berpindah tab.
    private void UpdateTabs(InputRouter inputRouter)
    {
        var previousTab = State.SelectedIndex;
        if ( inputRouter.IsTabPreviousPressed() )
        {
            State.MoveTab(-1);
        }
        else if ( inputRouter.IsTabNextPressed() )
        {
            State.MoveTab(1);
        }

        var pointerTab = _tabBar.FindPointerSelection(inputRouter);
        if ( pointerTab >= 0 && inputRouter.IsLeftClickJustPressed )
        {
            State.SetTab(pointerTab);
        }

        // Tab berganti: isi kembali ke atas, tata letak baris dihitung ulang, animasi disamakan tanpa transisi.
        if ( State.SelectedIndex != previousTab )
        {
            _scrollView.ResetToTop();
            _isDraggingSlider = false;
            _snapAnimations = true;
            ComputeRowLayout();
        }
    }

    // Atas/bawah memindah sorotan baris dan menggeser isi agar baris itu terlihat.
    private void UpdateRowNavigation(InputRouter inputRouter)
    {
        var delta = inputRouter.IsMenuUpPressed() ? -1 : inputRouter.IsMenuDownPressed() ? 1 : 0;
        if ( delta == 0 )
        {
            return;
        }

        State.MoveRow(delta);
        _isDraggingSlider = false;
        var rowIndex = State.SelectedRowIndex;
        _scrollView.EnsureVisible(_rowTops[rowIndex], _rowTops[rowIndex] + UISettingRow.HeightOf(State.CurrentRow));
    }

    /**
     * Mouse: roda untuk scroll, arahkan untuk menyorot baris, klik saklar/panah pemilih, tekan dan seret slider.
     * Selama slider diseret, nilai mengikuti posisi X mouse meskipun kursor keluar dari baris.
     */
    private void UpdatePointer(InputRouter inputRouter, GameSettings settings, ref SettingId changedSetting)
    {
        if ( inputRouter.ScrollWheelDelta != 0 )
        {
            _scrollView.ScrollByWheel(inputRouter.ScrollWheelDelta);
        }

        var mouse = inputRouter.MousePosition;
        if ( _isDraggingSlider )
        {
            if ( !inputRouter.IsLeftButtonDown )
            {
                _isDraggingSlider = false;
                return;
            }

            var row = State.CurrentRow;
            if ( SettingsCatalog.SetSliderAmount(settings, row.Id, UISlider.AmountAt(UISettingRow.SliderRect(RowScreenBounds(State.SelectedRowIndex)), mouse.X)) )
            {
                changedSetting = row.Id;
            }

            return;
        }

        var hoveredRow = _scrollView.Bounds.Contains(mouse) ? RowIndexAtContentY(_scrollView.ScreenToContentY(mouse.Y)) : -1;
        // Sorotan pindah ke baris di bawah kursor hanya saat mouse bergerak/diklik (sama seperti menu lain).
        if ( hoveredRow >= 0 && ( inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed ) )
        {
            State.SetRow(hoveredRow);
        }

        _hoveredSide = 0;
        if ( hoveredRow < 0 || hoveredRow != State.SelectedRowIndex )
        {
            return;
        }

        var current = State.CurrentRow;
        var rowBounds = RowScreenBounds(hoveredRow);
        var control = UISettingRow.ControlRect(rowBounds);
        if ( current.Kind == SettingsRowKind.Choice && control.Contains(mouse) )
        {
            _hoveredSide = UIOptionSelector.SideAt(control, mouse.X);
        }

        if ( !inputRouter.IsLeftClickJustPressed )
        {
            return;
        }

        switch ( current.Kind )
        {
            // Klik di mana saja pada baris saklar membaliknya.
            case SettingsRowKind.Toggle:
                SettingsCatalog.Adjust(settings, current.Id, 1);
                changedSetting = current.Id;
                break;
            // Klik setengah kiri pemilih = mundur, setengah kanan atau label = maju.
            case SettingsRowKind.Choice:
                SettingsCatalog.Adjust(settings, current.Id, _hoveredSide != 0 ? _hoveredSide : 1);
                changedSetting = current.Id;
                break;
            // Klik pada jalur slider langsung melompat ke posisi itu dan mulai menyeret.
            case SettingsRowKind.Slider:
                var sliderBounds = UISettingRow.SliderRect(rowBounds);
                if ( sliderBounds.Contains(mouse) )
                {
                    _isDraggingSlider = true;
                    if ( SettingsCatalog.SetSliderAmount(settings, current.Id, UISlider.AmountAt(sliderBounds, mouse.X)) )
                    {
                        changedSetting = current.Id;
                    }
                }

                break;
        }
    }

    // Kiri/kanan mengubah nilai satu langkah; Enter/Space/A membalik saklar atau memajukan pilihan.
    private void UpdateKeyboardAdjust(InputRouter inputRouter, GameSettings settings, ref SettingId changedSetting)
    {
        var row = State.CurrentRow;
        if ( row.Id == SettingId.None )
        {
            return;
        }

        var direction = inputRouter.IsMenuLeftPressed() ? -1 : inputRouter.IsMenuRightPressed() ? 1 : 0;
        if ( direction == 0 && inputRouter.IsMenuConfirmPressed() && row.Kind != SettingsRowKind.Slider )
        {
            direction = 1;
        }

        if ( direction != 0 && SettingsCatalog.Adjust(settings, row.Id, direction) )
        {
            changedSetting = row.Id;
        }
    }

    // Menyamakan target animasi dengan kondisi terbaru: baris terpilih menyala, saklar menuju ON/OFF.
    private void UpdateAnimations(GameSettings settings, float totalSeconds)
    {
        var rows = State.CurrentRows;
        for ( var rowIndex = 0; rowIndex < MaxRowCount; rowIndex++ )
        {
            var isOn = rowIndex < rows.Length && rows[rowIndex].Kind == SettingsRowKind.Toggle && SettingsCatalog.GetToggle(settings, rows[rowIndex].Id);
            _toggleAmounts.SetTarget(rowIndex, isOn ? 1f : 0f);
        }

        _rowHighlight.Update(totalSeconds, State.SelectedRowIndex);
        _toggleAmounts.Update(totalSeconds);
        if ( _snapAnimations )
        {
            _toggleAmounts.Snap();
            _snapAnimations = false;
        }

        _scrollView.Animate(totalSeconds);
    }

    // Menggambar baris yang terlihat di area scroll (baris di luar area dilewati agar hemat).
    private void DrawRows(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, GameSettings settings)
    {
        var rows = State.CurrentRows;
        var viewBounds = _scrollView.Bounds;
        for ( var rowIndex = 0; rowIndex < rows.Length; rowIndex++ )
        {
            var rowBounds = RowScreenBounds(rowIndex);
            if ( rowBounds.Bottom < viewBounds.Y || rowBounds.Y > viewBounds.Bottom )
            {
                continue;
            }

            _rowRenderer.Draw(
                spriteBatch,
                pixelTexture,
                uiFont,
                smallFont,
                rows[rowIndex],
                settings,
                rowBounds,
                _rowHighlight[rowIndex],
                _toggleAmounts[rowIndex],
                rowIndex == State.SelectedRowIndex ? _hoveredSide : 0
            );
        }
    }

    /**
     * Tata letak: bar tab di atas, garis pemisah di bawahnya, area isi di tengah (lebar maks 720 px, rata tengah)
     * yang memanjang sampai di atas bar petunjuk. Dipanggil di Update dan Draw agar selalu sama dengan ukuran jendela.
     */
    private void ComputeLayout(Viewport viewport)
    {
        _tabTop = TopMarginPx;
        _tabBar.Layout(viewport.Width * 0.5f, _tabTop, _lastUiFont, SettingsMenuState.Labels);
        _dividerY = _tabTop + _tabBar.Height + 8;

        var contentWidth = Math.Min(MaxContentWidthPx, viewport.Width - ( SideMarginPx * 2 ));
        var contentTop = ( int )_dividerY + ContentGapPx;
        var contentBottom = viewport.Height - _hintHeight - ( HintBottomMarginPx * 2 );
        var bounds = new Rectangle(( viewport.Width - contentWidth ) / 2, contentTop, contentWidth, Math.Max(0, contentBottom - contentTop));
        _scrollView.Layout(bounds, ComputeRowLayout());
    }

    // Mengisi _rowTops (posisi tiap baris di dalam isi) dan mengembalikan tinggi total isi.
    private float ComputeRowLayout()
    {
        var rows = State.CurrentRows;
        var cursorY = 0f;
        for ( var rowIndex = 0; rowIndex < rows.Length; rowIndex++ )
        {
            _rowTops[rowIndex] = cursorY;
            cursorY += UISettingRow.HeightOf(rows[rowIndex]);
        }

        return cursorY;
    }

    // Kotak baris ke-i di layar (sudah memperhitungkan jarak scroll).
    private Rectangle RowScreenBounds(int rowIndex)
    {
        var viewBounds = _scrollView.Bounds;
        return new Rectangle(
            viewBounds.X,
            _scrollView.ContentToScreenY(_rowTops[rowIndex]),
            viewBounds.Width,
            UISettingRow.HeightOf(State.CurrentRows[rowIndex])
        );
    }

    // Nomor baris yang berisi posisi contentY (koordinat isi), atau -1.
    private int RowIndexAtContentY(float contentY)
    {
        var rows = State.CurrentRows;
        for ( var rowIndex = 0; rowIndex < rows.Length; rowIndex++ )
        {
            if ( contentY >= _rowTops[rowIndex] && contentY < _rowTops[rowIndex] + UISettingRow.HeightOf(rows[rowIndex]) )
            {
                return rowIndex;
            }
        }

        return -1;
    }
}
