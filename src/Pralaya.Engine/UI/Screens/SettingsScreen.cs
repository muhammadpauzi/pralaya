using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.Settings;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Screens;

/**
 * Hasil Update layar Settings untuk `SurvivalGame`: memberi tahu pemanggil apakah ada perubahan yang
 * harus diterapkan/disimpan (`Apply`), pengguna batal/kembali (`Back`), atau belum ada keputusan (`None`).
 * Dipisah sebagai enum agar `SettingsScreen` tidak perlu memegang referensi langsung ke `GameSettingsStore` atau `GameSettingsApplier`.
 */
public enum SettingsScreenAction : byte
{
    None = 0,
    Apply = 1,
    Back = 2
}

/**
 * Layar Settings yang berfungsi penuh:
 * - Atas: label "SETTINGS" dan tab GRAPHICS | AUDIO | CONTROLS (UITabBar ukuran Small), dengan jarak atas yang lega.
 * - Tengah: isi tab dalam UIScrollView (bisa di-scroll), tiap baris digambar oleh UISettingRow, lalu tombol APPLY.
 * - Bawah: bar petunjuk tombol dengan jarak bawah dua kali lipat.
 * Kelompok penting (VOLUME, CAMERA, GAMEPAD) punya teks RESET di kanan judulnya, muncul hanya jika ada nilai yang
 * bukan bawaan; klik atau tekan R/X (kelompok baris yang disorot) untuk mengembalikannya. Reset juga masuk Draft (perlu APPLY).
 * Perubahan TIDAK langsung diterapkan: layar ini mengubah salinan (Draft), dan baru saat APPLY (tombol, F, atau Y)
 * SurvivalGame menyalin Draft ke pengaturan aktif, menerapkannya, dan menyimpannya. Kembali tanpa APPLY membuang perubahan.
 * Kontrol: Q/E atau LB/RB pindah tab, atas/bawah pilih baris, kiri/kanan ubah nilai, Enter membalik saklar,
 * mouse: arahkan untuk memilih, klik saklar/panah, seret slider, roda untuk scroll. Esc/B kembali.
 *
 * Alasan pemisahan & komposisi: `SettingsScreen` bertindak sebagai koordinator yang merakit komponen reusable
 * (`UITabBar`, `UIScrollView`, `UISettingRow`, `UIHoverAnimator`) sementara data dan aturan nilai tetap di `Pralaya.Core.Settings`.
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` ketika pemain membuka Settings dari `MainMenuScreen` atau `PauseMenuScreen`.
 *
 * Contoh:
 * - Pemain mengubah volume di `Draft` lalu menekan `Esc` -> `Update` mengembalikan `SettingsScreenAction.Back` dan perubahan dibuang.
 * - Pemain menekan `APPLY` -> `Update` mengembalikan `SettingsScreenAction.Apply`, lalu `SurvivalGame` menerapkan `Draft` via `GameSettingsApplier` dan menyimpannya via `GameSettingsStore`.
 */
public sealed class SettingsScreen
{
    // Jarak tepi (pixel): bar atas dari tepi atas dan label dari tepi kiri (lega, seperti desain referensi).
    private const int TopMarginPx = 56;
    private const int SideMarginPx = 64;
    // Jarak bar tab ke area isi, lebar maksimal kolom isi, dan jarak isi ke tombol APPLY (pixel).
    private const int ContentGapPx = 40;
    private const int MaxContentWidthPx = 640;
    private const int ApplyGapPx = 20;
    private const int ApplyWidthPx = 160;
    private const string TitleText = "SETTINGS";
    private const string ApplyText = "APPLY";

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
    // Kepekatan teks RESET tiap Header (0 = tersembunyi, redup = ada nilai bukan bawaan, penuh = di-hover).
    private readonly UIHoverAnimator _resetOpacity = new(MaxRowCount);
    // Nomor baris Header yang RESET-nya sedang ditunjuk mouse, atau -1.
    private int _hoveredResetRow = -1;
    // Posisi Y sisi atas tiap baris di dalam isi (koordinat content), dihitung ulang di ComputeLayout.
    private readonly float[] _rowTops = new float[MaxRowCount];

    private InputDeviceKind _activeDevice;
    // Font dari Draw terakhir, dipakai Update untuk menghitung lebar tab.
    private SpriteFont? _lastUiFont;
    // Tinggi bar petunjuk perkiraan sebelum font dimuat.
    private int _hintHeight = 22;
    private float _tabTop;
    // Kotak tombol APPLY di layar, dan animasi kemunculannya (0 = tersembunyi saat tidak ada perubahan, 1 = tampil penuh).
    private Rectangle _applyBounds;
    private readonly UIHoverAnimator _applyHighlight = new(1);
    private bool _isApplyHovered;
    // True jika Draft sudah diubah sejak dibuka / sejak APPLY terakhir.
    private bool _hasPendingChanges;
    // Status mouse: panah pemilih yang ditunjuk (-1/+1/0) dan apakah slider sedang diseret.
    private int _hoveredSide;
    private bool _isDraggingSlider;
    // Perlu menyamakan animasi saklar tanpa transisi pada frame berikutnya (setelah dibuka atau ganti tab).
    private bool _snapAnimations = true;

    // Menyimpan tab dan baris yang sedang aktif.
    public SettingsMenuState State { get; } = new();

    // Salinan pengaturan yang sedang diedit; baru berlaku di game setelah APPLY.
    public GameSettings Draft { get; private set; } = new();

    /**
     * Dipanggil saat layar dibuka: menyalin pengaturan aktif ke Draft, kembali ke tab pertama dan isi paling atas,
     * tanpa sisa animasi. Clone hanya dibuat sekali di sini (bukan tiap frame).
     */
    public void Open(GameSettings current)
    {
        Draft = current.Clone();
        _hasPendingChanges = false;
        State.Reset();
        _scrollView.ResetToTop();
        _isDraggingSlider = false;
        _snapAnimations = true;
    }

    /**
     * Memproses input satu frame dan mengembalikan aksi untuk SurvivalGame:
     * Back (Esc/Start/B), Apply (tombol APPLY, F, atau Y saat ada perubahan), atau None.
     */
    public SettingsScreenAction Update(InputRouter inputRouter, Viewport viewport)
    {
        _activeDevice = inputRouter.ActiveDevice;
        ComputeLayout(viewport);

        if ( inputRouter.IsMenuBackPressed() )
        {
            _isDraggingSlider = false;
            return SettingsScreenAction.Back;
        }

        var changedSetting = SettingId.None;
        UpdateTabs(inputRouter);
        UpdateRowNavigation(inputRouter);
        UpdatePointer(inputRouter, Draft, ref changedSetting);
        UpdateKeyboardAdjust(inputRouter, Draft, ref changedSetting);
        var hasReset = UpdateReset(inputRouter, Draft);
        if ( changedSetting != SettingId.None || hasReset )
        {
            _hasPendingChanges = true;
        }

        // APPLY hanya berarti jika ada perubahan; setelah diterapkan tombol kembali redup.
        _isApplyHovered = _applyBounds.Contains(inputRouter.MousePosition);
        var isApplyRequested = inputRouter.IsApplyPressed() || ( _isApplyHovered && inputRouter.IsLeftClickJustPressed );
        if ( isApplyRequested && _hasPendingChanges && !_isDraggingSlider )
        {
            _hasPendingChanges = false;
            return SettingsScreenAction.Apply;
        }

        return SettingsScreenAction.None;
    }

    // Menggambar seluruh layar Settings untuk satu frame; layar dibersihkan hitam karena tidak menampilkan dunia 3D.
    public void Draw(
        GraphicsDevice graphicsDevice,
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? uiFont,
        SpriteFont? smallFont,
        Viewport viewport,
        float totalSeconds)
    {
        var settings = Draft;
        graphicsDevice.Clear(Color.Black);
        _lastUiFont = uiFont;
        var hintFont = smallFont ?? uiFont;
        if ( hintFont is not null )
        {
            _hintHeight = ControlHintBar.Height(hintFont);
        }

        ComputeLayout(viewport);
        UpdateAnimations(settings, totalSeconds);

        // Lapisan 1: latar debu emas dan bar atas (judul + tab).
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        UIParticleField.Draw(spriteBatch, pixelTexture, viewport, totalSeconds);
        if ( uiFont is not null )
        {
            spriteBatch.DrawString(uiFont, TitleText, new Vector2(SideMarginPx, MathF.Round(_tabTop + ( ( _tabBar.Height - uiFont.LineSpacing ) * 0.5f ))), UITheme.TextActive);
            // Key-cap pindah tab di kiri/kanan deretan tab, mengikuti perangkat yang sedang dipakai (Q/E, LB/RB, L1/R1).
            var (previousKey, nextKey) = TabKeys(_activeDevice);
            _tabBar.Draw(spriteBatch, pixelTexture, uiFont, SettingsMenuState.Labels, State.SelectedIndex, totalSeconds, hintFont, previousKey, nextKey);
        }

        spriteBatch.End();

        // Lapisan 2: isi tab di dalam area scroll yang terpotong (scissor).
        if ( uiFont is not null && hintFont is not null )
        {
            _scrollView.BeginClip(spriteBatch);
            DrawRows(spriteBatch, pixelTexture, uiFont, hintFont, settings);
            UIScrollView.EndClip(spriteBatch);
        }

        // Lapisan 3: scrollbar + bayangan tepi area scroll, tombol APPLY, lalu bar petunjuk tombol.
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        _scrollView.DrawOverlay(spriteBatch, pixelTexture, Color.Black);
        // APPLY hanya muncul jika ada perubahan; nilai animasi dipakai sebagai kepekatan sehingga tombol memudar masuk/keluar.
        var applyOpacity = _applyHighlight[0];
        if ( uiFont is not null && applyOpacity > 0.01f )
        {
            UITheme.DrawCenteredText(
                spriteBatch,
                uiFont,
                ApplyText,
                _applyBounds.Center.X,
                _applyBounds.Y + ( ( _applyBounds.Height - uiFont.LineSpacing ) * 0.5f ),
                UITheme.TextActive * applyOpacity
            );
        }
        if ( hintFont is not null )
        {
            ControlHintBar.DrawAtBottomLeft(spriteBatch, pixelTexture, hintFont, ControlHints.Settings(_activeDevice), viewport);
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

    // Kiri/kanan mengubah nilai satu langkah (slider: ditahan = terus bergeser); Enter/Space/A membalik saklar atau memajukan pilihan.
    private void UpdateKeyboardAdjust(InputRouter inputRouter, GameSettings settings, ref SettingId changedSetting)
    {
        var row = State.CurrentRow;
        if ( row.Id == SettingId.None )
        {
            return;
        }

        var direction = inputRouter.IsMenuLeftPressed() ? -1 : inputRouter.IsMenuRightPressed() ? 1 : 0;
        // Slider ikut bergeser terus selama tombol kiri/kanan ditahan; pilihan dan saklar tidak, agar tidak berputar liar.
        if ( direction == 0 && row.Kind == SettingsRowKind.Slider )
        {
            direction = inputRouter.MenuHorizontalRepeat;
        }
        if ( direction == 0 && inputRouter.IsMenuConfirmPressed() && row.Kind != SettingsRowKind.Slider )
        {
            direction = 1;
        }

        if ( direction != 0 && SettingsCatalog.Adjust(settings, row.Id, direction) )
        {
            changedSetting = row.Id;
        }
    }

    /**
     * RESET kelompok: klik teks RESET di Header, atau R/X untuk kelompok baris yang sedang disorot.
     * Mengembalikan true jika ada nilai Draft yang berubah. Kelompok yang sudah bawaan / tanpa CanReset diabaikan.
     */
    private bool UpdateReset(InputRouter inputRouter, GameSettings settings)
    {
        var rows = State.CurrentRows;
        var mouse = inputRouter.MousePosition;
        _hoveredResetRow = -1;
        if ( !_isDraggingSlider && _scrollView.Bounds.Contains(mouse) )
        {
            // IsGroupDefault bernilai true untuk baris non-Header, jadi hanya Header dengan RESET terlihat yang bisa di-hover.
            var rowIndex = RowIndexAtContentY(_scrollView.ScreenToContentY(mouse.Y));
            if ( rowIndex >= 0 && !SettingsCatalog.IsGroupDefault(settings, rows, rowIndex) && UISettingRow.ResetRect(RowScreenBounds(rowIndex)).Contains(mouse) )
            {
                _hoveredResetRow = rowIndex;
            }
        }

        var headerIndex = inputRouter.IsResetPressed()
            ? SettingsCatalog.GroupHeaderOf(rows, State.SelectedRowIndex)
            : _hoveredResetRow >= 0 && inputRouter.IsLeftClickJustPressed ? _hoveredResetRow : -1;
        if ( headerIndex < 0 )
        {
            return false;
        }

        _isDraggingSlider = false;
        return SettingsCatalog.ResetGroup(settings, rows, headerIndex);
    }

    // Menyamakan target animasi dengan kondisi terbaru: baris terpilih menyala, saklar menuju ON/OFF.
    private void UpdateAnimations(GameSettings settings, float totalSeconds)
    {
        var rows = State.CurrentRows;
        for ( var rowIndex = 0; rowIndex < MaxRowCount; rowIndex++ )
        {
            var isOn = rowIndex < rows.Length && rows[rowIndex].Kind == SettingsRowKind.Toggle && SettingsCatalog.GetToggle(settings, rows[rowIndex].Id);
            _toggleAmounts.SetTarget(rowIndex, isOn ? 1f : 0f);
            var hasReset = rowIndex < rows.Length && !SettingsCatalog.IsGroupDefault(settings, rows, rowIndex);
            _resetOpacity.SetTarget(rowIndex, hasReset ? ( rowIndex == _hoveredResetRow ? 1f : 0.4f ) : 0f);
        }

        _rowHighlight.Update(totalSeconds, State.SelectedRowIndex);
        _toggleAmounts.Update(totalSeconds);
        _resetOpacity.Update(totalSeconds);
        if ( _snapAnimations )
        {
            _toggleAmounts.Snap();
            _resetOpacity.Snap();
            _snapAnimations = false;
        }

        _scrollView.Animate(totalSeconds);

        // APPLY: tersembunyi (0) tanpa perubahan, tampil 85% saat ada perubahan, penuh saat di-hover.
        var applyTarget = _hasPendingChanges ? ( _isApplyHovered ? 1f : 0.85f ) : 0f;
        _applyHighlight.SetTarget(0, applyTarget);
        _applyHighlight.Update(totalSeconds);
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
                rowIndex == State.SelectedRowIndex ? _hoveredSide : 0,
                _resetOpacity[rowIndex]
            );
        }
    }

    /**
     * Tata letak: bar tab di atas, area isi di tengah (lebar maks 640 px, rata tengah), tombol APPLY di bawah isi,
     * lalu bar petunjuk. Dipanggil di Update dan Draw agar selalu sama dengan ukuran jendela.
     */
    private void ComputeLayout(Viewport viewport)
    {
        _tabTop = TopMarginPx;
        _tabBar.Layout(viewport.Width * 0.5f, _tabTop, _lastUiFont, SettingsMenuState.Labels);

        var contentWidth = Math.Min(MaxContentWidthPx, viewport.Width - ( SideMarginPx * 2 ));
        var contentTop = ( int )_tabTop + _tabBar.Height + ContentGapPx;
        // Tombol APPLY duduk di atas bar petunjuk; area isi berhenti di atas tombol APPLY.
        var applyHeight = UIButton.DefaultHeight;
        var applyTop = viewport.Height - _hintHeight - ( ControlHintBar.EdgeMarginPx * 2 ) - applyHeight;
        _applyBounds = new Rectangle(( viewport.Width - ApplyWidthPx ) / 2, applyTop, ApplyWidthPx, applyHeight);
        var contentBottom = applyTop - ApplyGapPx;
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
