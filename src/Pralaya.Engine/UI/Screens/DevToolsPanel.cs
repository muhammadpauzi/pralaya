using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.DevTools;
using Pralaya.Core.Input;
using Pralaya.Core.Simulation;
using Pralaya.Core.UI;
using Pralaya.Core.World;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Layout;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Screens;

/**
 * Panel DevTools di kanan atas (F1 / Back), tidak menghentikan permainan:
 * - TIME (slider 00:00..24:00), PHASE (lompat ke pagi / siang / sore / malam), TIME SPEED (berhenti .. 1 jam per detik).
 * - FOG (AUTO = ikut jam, MANUAL = pakai FOG DENSITY), FOG DENSITY (menggeser slider otomatis pindah ke MANUAL).
 * - COLLIDERS (F3) dan WIREFRAME (F4).
 * Keyboard/gamepad: atas/bawah pilih baris, kiri/kanan ubah (slider bergeser terus selama ditahan), Enter / A = saklar.
 * Mouse: arahkan untuk memilih, klik/seret slider, klik sisi pemilih untuk ganti, klik baris saklar untuk ON/OFF.
 *
 * Kenapa dipisah:
 * - Status debug (`ShowColliders`, `ShowWireframe`, `IsFogOverridden`, `FogDensityOverride`) disimpan di `DevToolsState`
 *   (`Pralaya.Core`) agar bisa dibaca oleh sistem simulasi/renderer secara terpisah, sedangkan kelas ini khusus merender
 *   panel kontrol di `Pralaya.Engine` dan menerjemahkan input menjadi perubahan `WorldClock` / `DevToolsState`.
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` setiap frame saat `IsOpen == true`; digambar di atas HUD tanpa menghentikan simulasi dunia.
 *
 * Contoh:
 * - Menekan kanan pada baris `PHASE` saat `MORNING` melompatkan `world.Clock` ke preset `DAY` (12:00).
 * - Menggeser slider `FOG DENSITY` saat mode `AUTO` otomatis mengaktifkan mode `MANUAL` mulai dari nilai `automaticFogDensity`.
 */
public sealed class DevToolsPanel
{
    private enum Row : byte
    {
        Time = 0,
        Phase,
        Speed,
        Fog,
        FogDensity,
        Colliders,
        Wireframe
    }

    private const int RowCount = 7;
    private const int PanelWidthPx = 430;
    private const int MarginPx = 18;
    // Di bawah penghitung FPS kanan atas.
    private const int TopPx = 44;
    private const int PaddingPx = 16;
    private const int HeaderHeightPx = 56;
    private const int RowHeightPx = 36;
    private const int ValueWidthPx = 74;
    private const int ControlWidthPx = 170;
    // Kecepatan slider saat tombol arah ditahan (per detik nyata).
    private const float TimeHoursPerSecond = 3f;
    private const float FogDensityPerSecond = 0.04f;

    private static readonly string[] RowLabels = ["TIME", "PHASE", "TIME SPEED", "FOG", "FOG DENSITY", "COLLIDERS", "WIREFRAME"];
    // Urutan sama dengan enum DayPhase.
    private static readonly string[] PhaseLabels = ["NIGHT", "MORNING", "DAY", "EVENING"];
    private static readonly string[] SpeedLabels = ["PAUSED", "1 MIN / S", "10 MIN / S", "1 HOUR / S"];
    private static readonly float[] SpeedOptions = [0f, WorldClock.DefaultGameMinutesPerSecond, 10f, 60f];
    private static readonly string[] FogModeLabels = ["AUTO", "MANUAL"];

    private readonly RectI[] _rowRects = new RectI[RowCount];
    private readonly UISlider _timeSlider = new();
    private readonly UISlider _fogSlider = new();
    private readonly UIToggle _collidersToggle = new();
    private readonly UIToggle _wireframeToggle = new();
    private readonly StringBuilder _textBuffer = new(32);
    private Rectangle _panelBounds;
    private int _selectedRow;
    // Slider yang sedang diseret mouse (-1 = tidak ada).
    private int _draggingRow = -1;
    private int _hoveredSide;
    private InputDeviceKind _activeDevice;

    public bool IsOpen { get; private set; }

    public void Toggle()
    {
        IsOpen = !IsOpen;
        _draggingRow = -1;
    }

    public void Close()
    {
        IsOpen = false;
        _draggingRow = -1;
    }

    // Kursor di atas panel (klik di sini tidak diteruskan ke dunia).
    public bool IsPointerOver(Point pointer) => IsOpen && _panelBounds.Contains(pointer);

    /**
     * Memproses input panel. automaticFogDensity = kabut otomatis saat ini, dipakai sebagai titik awal saat pindah ke MANUAL
     * supaya kabut tidak meloncat.
     */
    public void Update(InputRouter inputRouter, Viewport viewport, SimulationWorld world, DevToolsState devTools, float automaticFogDensity, float elapsedSeconds)
    {
        _activeDevice = inputRouter.ActiveDevice;
        ComputeLayout(viewport);
        if ( inputRouter.IsMenuBackPressed() )
        {
            Close();
            return;
        }

        var deltaY = inputRouter.IsNavUpPressed() ? -1 : inputRouter.IsNavDownPressed() ? 1 : 0;
        _selectedRow = Math.Clamp(_selectedRow + deltaY, 0, RowCount - 1);

        UpdatePointer(inputRouter, world, devTools, automaticFogDensity);

        var step = inputRouter.IsNavLeftPressed() ? -1 : inputRouter.IsNavRightPressed() ? 1 : 0;
        var held = inputRouter.NavHorizontalHeld;
        var clock = world.Clock;
        switch ( ( Row )_selectedRow )
        {
            case Row.Time when held != 0:
                clock.SetTime(clock.TimeOfDayHours + ( held * TimeHoursPerSecond * elapsedSeconds ));
                break;
            case Row.Phase when step != 0:
                var phase = ( ( int )clock.Phase + step + PhaseLabels.Length ) % PhaseLabels.Length;
                clock.SetTime(WorldClock.PresetHour(( DayPhase )phase));
                break;
            case Row.Speed when step != 0:
                clock.GameMinutesPerSecond = SpeedOptions[Math.Clamp(SpeedIndex(clock) + step, 0, SpeedOptions.Length - 1)];
                break;
            case Row.Fog when step != 0 || inputRouter.IsMenuConfirmPressed():
                SetFogOverridden(devTools, !devTools.IsFogOverridden, automaticFogDensity);
                break;
            case Row.FogDensity when held != 0:
                SetFogOverridden(devTools, true, automaticFogDensity);
                devTools.SetFogDensityOverride(devTools.FogDensityOverride + ( held * FogDensityPerSecond * elapsedSeconds ));
                break;
            case Row.Colliders when step != 0 || inputRouter.IsMenuConfirmPressed():
                devTools.ToggleColliders();
                break;
            case Row.Wireframe when step != 0 || inputRouter.IsMenuConfirmPressed():
                devTools.ToggleWireframe();
                break;
        }
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont? uiFont, SpriteFont? smallFont, Viewport viewport, SimulationWorld world, DevToolsState devTools, float fogDensity)
    {
        if ( !IsOpen || uiFont is null )
        {
            return;
        }

        var small = smallFont ?? uiFont;
        ComputeLayout(viewport);
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        spriteBatch.Draw(pixelTexture, _panelBounds, Color.Black * 0.78f);

        // Judul + key-cap pembuka, lalu baris jam: "DAY 1   07:30   MORNING".
        var left = _panelBounds.X + PaddingPx;
        var right = _panelBounds.Right - PaddingPx;
        var top = _panelBounds.Y + PaddingPx;
        spriteBatch.DrawString(uiFont, "DEVTOOLS", new Vector2(left, top), UITheme.TextActive);
        var key = OpenKey(_activeDevice);
        UIKeyCap.Draw(spriteBatch, pixelTexture, small, key, new Vector2(right - UIKeyCap.Width(small, key), top));
        var clock = world.Clock;
        _textBuffer.Clear();
        _textBuffer.Append("DAY ").Append(clock.Day).Append("   ");
        AppendClockTime(_textBuffer, clock.TimeOfDayHours);
        _textBuffer.Append("   ").Append(PhaseLabels[( int )clock.Phase]);
        spriteBatch.DrawString(small, _textBuffer, new Vector2(left, top + uiFont.LineSpacing + 4), UITheme.TextMuted);

        for ( var rowIndex = 0; rowIndex < RowCount; rowIndex++ )
        {
            DrawRow(spriteBatch, pixelTexture, uiFont, small, rowIndex, world, devTools, fogDensity);
        }

        var hintsTop = _rowRects[RowCount - 1].Y + RowHeightPx + 12;
        ControlHintBar.Draw(spriteBatch, pixelTexture, small, ControlHints.DevTools(_activeDevice), new Vector2(left, hintsTop), UITheme.HintText);
        spriteBatch.End();
    }

    private void ComputeLayout(Viewport viewport)
    {
        var panelX = viewport.Width - MarginPx - PanelWidthPx;
        var rowsTop = TopPx + PaddingPx + HeaderHeightPx;
        for ( var rowIndex = 0; rowIndex < RowCount; rowIndex++ )
        {
            _rowRects[rowIndex] = new RectI(panelX + PaddingPx, rowsTop + ( rowIndex * RowHeightPx ), PanelWidthPx - ( PaddingPx * 2 ), RowHeightPx);
        }

        // Tinggi: judul + baris + bar petunjuk (tinggi key-cap kira-kira 22 px) + ruang bawah.
        var height = PaddingPx + HeaderHeightPx + ( RowCount * RowHeightPx ) + 12 + 22 + PaddingPx;
        _panelBounds = new Rectangle(panelX, TopPx, PanelWidthPx, height);
    }

    // Kotak kontrol (slider / pemilih / saklar) di kanan baris, sebelum kolom nilai.
    private static Rectangle ControlBounds(RectI row) =>
        new(row.X + row.Width - ValueWidthPx - ControlWidthPx, row.Y, ControlWidthPx, row.Height);

    private void UpdatePointer(InputRouter inputRouter, SimulationWorld world, DevToolsState devTools, float automaticFogDensity)
    {
        var pointer = inputRouter.MousePosition;
        if ( _draggingRow >= 0 )
        {
            if ( !inputRouter.IsLeftButtonDown )
            {
                _draggingRow = -1;
                return;
            }

            ApplySlider(_draggingRow, UISlider.AmountAt(ControlBounds(_rowRects[_draggingRow]), pointer.X), world, devTools, automaticFogDensity);
            return;
        }

        var hoveredRow = UILayout.FindContainingIndex(_rowRects, pointer);
        _hoveredSide = hoveredRow >= 0 ? UIOptionSelector.SideAt(ControlBounds(_rowRects[hoveredRow]), pointer.X) : 0;
        if ( hoveredRow < 0 )
        {
            return;
        }

        if ( inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed )
        {
            _selectedRow = hoveredRow;
        }

        if ( !inputRouter.IsLeftClickJustPressed )
        {
            return;
        }

        var clock = world.Clock;
        switch ( ( Row )hoveredRow )
        {
            case Row.Time:
            case Row.FogDensity:
                _draggingRow = hoveredRow;
                ApplySlider(hoveredRow, UISlider.AmountAt(ControlBounds(_rowRects[hoveredRow]), pointer.X), world, devTools, automaticFogDensity);
                break;
            case Row.Phase:
                var phase = ( ( int )clock.Phase + _hoveredSide + PhaseLabels.Length ) % PhaseLabels.Length;
                clock.SetTime(WorldClock.PresetHour(( DayPhase )phase));
                break;
            case Row.Speed:
                clock.GameMinutesPerSecond = SpeedOptions[Math.Clamp(SpeedIndex(clock) + _hoveredSide, 0, SpeedOptions.Length - 1)];
                break;
            case Row.Fog:
                SetFogOverridden(devTools, !devTools.IsFogOverridden, automaticFogDensity);
                break;
            case Row.Colliders:
                devTools.ToggleColliders();
                break;
            case Row.Wireframe:
                devTools.ToggleWireframe();
                break;
        }
    }

    private static void ApplySlider(int row, float amount, SimulationWorld world, DevToolsState devTools, float automaticFogDensity)
    {
        if ( ( Row )row == Row.Time )
        {
            world.Clock.SetTime(amount * WorldClock.HoursPerDay);
            return;
        }

        SetFogOverridden(devTools, true, automaticFogDensity);
        devTools.SetFogDensityOverride(amount * DevToolsState.MaxFogDensity);
    }

    // Pindah ke MANUAL memakai kepekatan otomatis saat ini sebagai nilai awal (kabut tidak meloncat).
    private static void SetFogOverridden(DevToolsState devTools, bool isOverridden, float automaticFogDensity)
    {
        if ( isOverridden && !devTools.IsFogOverridden )
        {
            devTools.SetFogDensityOverride(automaticFogDensity);
        }

        devTools.IsFogOverridden = isOverridden;
    }

    private void DrawRow(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, int rowIndex, SimulationWorld world, DevToolsState devTools, float fogDensity)
    {
        var row = _rowRects[rowIndex];
        var bounds = new Rectangle(row.X, row.Y, row.Width, row.Height);
        var isSelected = rowIndex == _selectedRow;
        if ( isSelected )
        {
            spriteBatch.Draw(pixelTexture, bounds, Color.White * 0.08f);
        }

        var emphasis = isSelected ? 1f : 0.55f;
        var labelTop = MathF.Round(bounds.Y + ( ( bounds.Height - smallFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(smallFont, RowLabels[rowIndex], new Vector2(bounds.X + 10, labelTop), isSelected ? UITheme.TextActive : UITheme.TextMuted);

        var control = ControlBounds(row);
        var hoveredSide = isSelected ? _hoveredSide : 0;
        var clock = world.Clock;
        _textBuffer.Clear();
        switch ( ( Row )rowIndex )
        {
            case Row.Time:
                _timeSlider.Draw(spriteBatch, pixelTexture, control, clock.TimeOfDayHours / WorldClock.HoursPerDay, emphasis);
                AppendClockTime(_textBuffer, clock.TimeOfDayHours);
                break;
            case Row.Phase:
                UIOptionSelector.Draw(spriteBatch, smallFont, control, PhaseLabels[( int )clock.Phase], emphasis, hoveredSide);
                break;
            case Row.Speed:
                UIOptionSelector.Draw(spriteBatch, smallFont, control, SpeedLabels[SpeedIndex(clock)], emphasis, hoveredSide);
                break;
            case Row.Fog:
                UIOptionSelector.Draw(spriteBatch, smallFont, control, FogModeLabels[devTools.IsFogOverridden ? 1 : 0], emphasis, hoveredSide);
                break;
            case Row.FogDensity:
                // Saat AUTO slider menunjukkan nilai otomatis yang sedang berjalan (lebih redup).
                _fogSlider.Draw(spriteBatch, pixelTexture, control, fogDensity / DevToolsState.MaxFogDensity, devTools.IsFogOverridden ? emphasis : emphasis * 0.4f);
                _textBuffer.Append(( int )MathF.Round(fogDensity / DevToolsState.MaxFogDensity * 100f)).Append('%');
                break;
            case Row.Colliders:
                _collidersToggle.Draw(spriteBatch, ToggleOrigin(control), devTools.ShowColliders ? 1f : 0f);
                _textBuffer.Append("F3");
                break;
            case Row.Wireframe:
                _wireframeToggle.Draw(spriteBatch, ToggleOrigin(control), devTools.ShowWireframe ? 1f : 0f);
                _textBuffer.Append("F4");
                break;
        }

        if ( _textBuffer.Length == 0 )
        {
            return;
        }

        var valueWidth = smallFont.MeasureString(_textBuffer).X;
        spriteBatch.DrawString(smallFont, _textBuffer, new Vector2(MathF.Round(bounds.Right - 10 - valueWidth), labelTop), isSelected ? UITheme.TextActive : UITheme.TextMuted);
    }

    // Saklar rata kanan di kotak kontrol, tengah vertikal.
    private static Point ToggleOrigin(Rectangle control) =>
        new(control.Right - UIToggle.Width, control.Y + ( ( control.Height - UIToggle.Height ) / 2 ));

    // Pilihan kecepatan yang paling dekat dengan kecepatan jam sekarang.
    private static int SpeedIndex(WorldClock clock)
    {
        var nearest = 0;
        for ( var optionIndex = 1; optionIndex < SpeedOptions.Length; optionIndex++ )
        {
            if ( MathF.Abs(SpeedOptions[optionIndex] - clock.GameMinutesPerSecond) < MathF.Abs(SpeedOptions[nearest] - clock.GameMinutesPerSecond) )
            {
                nearest = optionIndex;
            }
        }

        return nearest;
    }

    // "07:30" dari jam pecahan, tanpa membuat string baru.
    private static void AppendClockTime(StringBuilder buffer, float hours)
    {
        var totalMinutes = ( int )( hours * 60f ) % ( 24 * 60 );
        var hour = totalMinutes / 60;
        var minute = totalMinutes % 60;
        buffer.Append(hour < 10 ? "0" : string.Empty).Append(hour).Append(':').Append(minute < 10 ? "0" : string.Empty).Append(minute);
    }

    private static string OpenKey(InputDeviceKind device) => device switch
    {
        InputDeviceKind.Xbox => "VIEW",
        InputDeviceKind.PlayStation => "SHARE",
        _ => "F1"
    };
}
