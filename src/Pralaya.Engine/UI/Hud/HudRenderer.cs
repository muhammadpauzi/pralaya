using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Screens;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Hud;

/**
 * Tampilan info pemain (HUD) saat bermain, gaya "simple" yang sama dengan menu:
 * Dipisah dari SimulationWorld (karena Core tidak boleh tahu cara menggambar) dan dari SurvivalGame
 * agar koordinator utama tidak dipenuhi rumus tata letak bar HP, aksi, dan pesan. Dibuat "sealed"
 * karena merupakan satu-satunya renderer HUD.
 *
 * Konteks: dipegang oleh `SurvivalGame` dan dipanggil pada tahap `Draw()` hanya saat berada di state gameplay
 * (setelah dunia 3D dirender, sebelum menu overlay seperti `InventoryScreen`, `UIRadialMenu`, atau `PauseMenuScreen`).
 *
 * - Kiri atas: panel kondisi tubuh HP / FOOD / WATER / STAMINA memakai UIProgressBar (label + angka di atas bar tipis);
 *   label menyala putih saat nilainya rendah (< 25%).
 * - Tengah bawah: pin 1-10 (hotbar), di atasnya aksi yang sedang berjalan (mis. "EATING APPLE") dengan UIProgressBar
 *   dan jumlah antrean, serta pesan singkat (mis. "NOT ENOUGH SPACE") yang memudar.
 * - Tanpa bar petunjuk tombol. Hanya prompt kontekstual: "OPEN NEARBY" di atas baris pin saat ada peti/barang lantai
 *   dalam jangkauan, dan "YOU DIED" + RESTART saat mati.
 * Semua teks dari konstanta atau StringBuilder yang dipakai ulang, jadi tidak memesan memori baru tiap frame.
 *
 * Contoh: pada layar 1280x720, panel vitals digambar di (18, 18) selebar 208 px; 10 slot pin berukuran 48x48 px
 * berpusat di bawah layar (Y = 720 - 24 - 48 = 648), dan bar aksi/prompt muncul tepat di atasnya (ActionGapPx = 18 px).
 */
public sealed class HudRenderer
{
    // Jarak panel dari tepi kiri dan atas layar, ruang dalam panel, lebar bar, dan jarak antar bar (pixel).
    private const int MarginPx = 18;
    private const int PanelPaddingPx = 14;
    private const int VitalBarWidthPx = 180;
    private const int VitalRowGapPx = 10;
    // Bar progress aksi di tengah bawah: lebar dan jarak dari baris pin (pixel).
    private const int ActionBarWidthPx = 280;
    private const int ActionGapPx = 18;
    // Baris pin (hotbar): ukuran slot, jarak antar slot, dan jarak dari bar petunjuk tombol (pixel).
    private const int PinSlotSizePx = 48;
    private const int PinSlotGapPx = 6;
    private const int PinPaddingPx = 5;
    private const int PinBarOffsetPx = 14;
    // Nilai di bawah ini (0..1) dianggap rendah: label baris menyala putih sebagai peringatan.
    private const float LowRatio = PlayerVitals.LowThreshold / PlayerVitals.Maximum;
    private const string DeadText = "YOU DIED";

    private static readonly string[] VitalLabels = ["HP", "FOOD", "WATER", "STAMINA"];
    private static readonly string[] PinNumbers = QuickPinMenu.PinNumbers;

    // Penampung teks label, angka, dan rasio 4 bar yang dibuat sekali lalu dipakai ulang tiap frame (zero allocation di Draw).
    private readonly StringBuilder _labelBuffer = new(48);
    private readonly StringBuilder _valueBuffer = new(16);
    private readonly float[] _vitalRatios = new float[4];

    /**
     * Menggambar HUD untuk satu frame.
     * Parameter:
     * - spriteBatch & pixelTexture: alat gambar 2D dan tekstur putih 1x1 dari SurvivalGame untuk menggambar kotak/bar tanpa file PNG.
     * - uiFont & smallFont: font yang dimuat di LoadContent (boleh null jika gagal muat; jika null, HUD dilewati dengan aman).
     * - simulationWorld: sumber data status pemain & aksi (hanya dibaca, tidak pernah diubah di sini).
     * - viewport: ukuran layar aktif untuk menaruh bar di tengah bawah dan pojok kiri bawah.
     * - activeDevice: menentukan label petunjuk tombol (Keyboard/Mouse vs Xbox/PlayStation).
     * - showPrompts: false saat inventory / menu radial terbuka, jadi prompt "OPEN NEARBY" tidak tampil.
     */
    public void Draw(
        SpriteBatch spriteBatch,
        Texture2D pixelTexture,
        SpriteFont? uiFont,
        SpriteFont? smallFont,
        SimulationWorld simulationWorld,
        Viewport viewport,
        InputDeviceKind activeDevice,
        bool showPrompts)
    {
        var hudFont = smallFont ?? uiFont;
        if ( hudFont is null || uiFont is null )
        {
            return;
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        var survival = simulationWorld.Survival;
        DrawVitals(spriteBatch, pixelTexture, hudFont, simulationWorld);

        /**
         * Tidak ada bar petunjuk tombol saat bermain (mengganggu dan bukan kebiasaan game): yang tampil hanya prompt kontekstual,
         * yaitu "OPEN NEARBY" saat ada peti/barang lantai dalam jangkauan dan "RESTART" saat mati.
         */
        var pinTop = PinSlotBounds(viewport, 0).Y;
        DrawPins(spriteBatch, pixelTexture, hudFont, survival, viewport);
        var actionTop = pinTop - ActionGapPx - UIProgressBar.Height(hudFont);
        DrawAction(spriteBatch, pixelTexture, hudFont, survival.Actions, viewport.Width * 0.5f, actionTop);
        DrawMessage(spriteBatch, hudFont, survival, viewport.Width * 0.5f, actionTop - hudFont.LineSpacing - 10);

        var isDead = !simulationWorld.Player.IsAlive;
        if ( isDead )
        {
            spriteBatch.Draw(pixelTexture, new Rectangle(0, 0, viewport.Width, viewport.Height), Color.Black * 0.6f);
            var deadTop = ( viewport.Height - uiFont.LineSpacing ) * 0.5f;
            UITheme.DrawCenteredText(spriteBatch, uiFont, DeadText, viewport.Width * 0.5f, deadTop, UITheme.TextActive);
            DrawCenteredPrompt(spriteBatch, pixelTexture, hudFont, ControlHints.Dead(activeDevice), viewport.Width * 0.5f, deadTop + uiFont.LineSpacing + 16);
        }
        else if ( showPrompts && survival.Actions.IsEmpty && ( simulationWorld.NearbyContainers.Count > 0 || simulationWorld.PlayerTilePile is { Items.IsEmpty: false } ) )
        {
            // Di tempat progress aksi (kosong saat tidak ada aksi), tepat di atas baris pin.
            DrawCenteredPrompt(spriteBatch, pixelTexture, hudFont, ControlHints.Nearby(activeDevice), viewport.Width * 0.5f, pinTop - ActionGapPx - ControlHintBar.Height(hudFont));
        }

        spriteBatch.End();
    }

    // Prompt tombol kontekstual rata tengah (teks aksi putih penuh agar terbaca di atas tanah yang terang).
    private static void DrawCenteredPrompt(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, ControlHint[] hints, float centerX, float top)
    {
        var left = MathF.Round(centerX - ( ControlHintBar.Width(font, hints) * 0.5f ));
        ControlHintBar.Draw(spriteBatch, pixelTexture, font, hints, new Vector2(left, MathF.Round(top)), UITheme.TextActive);
    }

    // Panel kiri atas: satu UIProgressBar per kondisi, ditumpuk ke bawah di atas latar hitam transparan.
    private void DrawVitals(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, SimulationWorld world)
    {
        var vitals = world.Survival.Vitals;
        _vitalRatios[0] = world.Player.HealthRatio;
        _vitalRatios[1] = vitals.Hunger / PlayerVitals.Maximum;
        _vitalRatios[2] = vitals.Thirst / PlayerVitals.Maximum;
        _vitalRatios[3] = vitals.Stamina / PlayerVitals.Maximum;

        var rowHeight = UIProgressBar.Height(font);
        var rowsHeight = ( VitalLabels.Length * rowHeight ) + ( ( VitalLabels.Length - 1 ) * VitalRowGapPx );
        var panel = new Rectangle(MarginPx, MarginPx, VitalBarWidthPx + ( PanelPaddingPx * 2 ), rowsHeight + ( PanelPaddingPx * 2 ));
        spriteBatch.Draw(pixelTexture, panel, Color.Black * 0.6f);

        for ( var rowIndex = 0; rowIndex < VitalLabels.Length; rowIndex++ )
        {
            var ratio = Math.Clamp(_vitalRatios[rowIndex], 0f, 1f);
            _labelBuffer.Clear();
            _labelBuffer.Append(VitalLabels[rowIndex]);
            _valueBuffer.Clear();
            _valueBuffer.Append(( int )MathF.Ceiling(ratio * 100f));
            var rowTop = panel.Y + PanelPaddingPx + ( rowIndex * ( rowHeight + VitalRowGapPx ) );
            UIProgressBar.Draw(spriteBatch, pixelTexture, font, _labelBuffer, _valueBuffer, new Vector2(panel.X + PanelPaddingPx, rowTop), VitalBarWidthPx, ratio, isEmphasized: ratio < LowRatio);
        }
    }

    /**
     * Kotak slot pin ke-pinIndex di layar (rata tengah bawah). Publik karena inventory memakainya sebagai sasaran
     * drag & drop (seret item ke slot pin = pasang pin), jadi posisinya harus sama persis dengan yang digambar.
     */
    public static Rectangle PinSlotBounds(Viewport viewport, int pinIndex)
    {
        var totalWidth = ( ItemPins.Count * PinSlotSizePx ) + ( ( ItemPins.Count - 1 ) * PinSlotGapPx );
        var left = ( int )MathF.Round(( viewport.Width - totalWidth ) * 0.5f);
        var top = viewport.Height - ControlHintBar.EdgeMarginPx - PinSlotSizePx;
        return new Rectangle(left + ( pinIndex * ( PinSlotSizePx + PinSlotGapPx ) ), top, PinSlotSizePx, PinSlotSizePx);
    }

    /**
     * Baris pin 1-10 rata tengah: tiap slot = tempat gambar (masih kosong), nomor pin kiri atas, jumlah di inventory kanan bawah.
     * Pin yang itemnya habis digambar redup (pin tetap tersimpan sampai di-UNPIN).
     */
    private void DrawPins(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, PlayerSurvival survival, Viewport viewport)
    {
        for ( var pinIndex = 0; pinIndex < ItemPins.Count; pinIndex++ )
        {
            var item = survival.Pins[pinIndex];
            var count = item is null ? 0 : survival.Inventory.CountOf(item);
            var bounds = PinSlotBounds(viewport, pinIndex);
            spriteBatch.Draw(pixelTexture, bounds, Color.Black * 0.6f);
            spriteBatch.Draw(pixelTexture, bounds, Color.White * ( count > 0 ? 0.1f : 0.03f ));
            var textColor = count > 0 ? UITheme.TextActive : UITheme.TextMuted;
            spriteBatch.DrawString(font, PinNumbers[pinIndex], new Vector2(bounds.X + PinPaddingPx, bounds.Y + PinPaddingPx - 2), textColor);
            if ( item is null )
            {
                continue;
            }

            _valueBuffer.Clear();
            _valueBuffer.Append('x').Append(count);
            var countWidth = font.MeasureString(_valueBuffer).X;
            spriteBatch.DrawString(
                font,
                _valueBuffer,
                new Vector2(MathF.Round(bounds.Right - PinPaddingPx - countWidth), bounds.Bottom - PinPaddingPx - font.LineSpacing),
                textColor
            );
        }
    }

    /**
     * Aksi pertama di antrean sebagai UIProgressBar rata tengah: label "EATING APPLE", angka = persen selesai,
     * ditambah "+N" jika masih ada aksi lain di antrean.
     */
    private void DrawAction(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont font, ActionQueue actions, float centerX, float top)
    {
        if ( actions.IsEmpty )
        {
            return;
        }

        var action = actions.Current;
        _labelBuffer.Clear();
        _labelBuffer.Append(VerbOf(action)).Append(' ').Append(action.Name);
        _valueBuffer.Clear();
        if ( actions.Count > 1 )
        {
            _valueBuffer.Append('+').Append(actions.Count - 1).Append("   ");
        }

        _valueBuffer.Append(( int )( actions.CurrentProgress * 100f )).Append('%');
        var left = MathF.Round(centerX - ( ActionBarWidthPx * 0.5f ));
        UIProgressBar.Draw(spriteBatch, pixelTexture, font, _labelBuffer, _valueBuffer, new Vector2(left, top), ActionBarWidthPx, actions.CurrentProgress, isEmphasized: true);
    }

    // Pesan singkat dari sistem survival; memudar di 0.5 detik terakhir.
    private static void DrawMessage(SpriteBatch spriteBatch, SpriteFont font, PlayerSurvival survival, float centerX, float top)
    {
        if ( survival.MessageSecondsLeft <= 0f || survival.Message == SurvivalMessage.None )
        {
            return;
        }

        var opacity = Math.Clamp(survival.MessageSecondsLeft / 0.5f, 0f, 1f);
        UITheme.DrawCenteredText(spriteBatch, font, MessageText(survival.Message), centerX, top, UITheme.TextActive * opacity);
    }

    // Kata kerja aksi sesuai jenisnya.
    private static string VerbOf(TimedAction action) => action.Kind == TimedActionKind.Craft
        ? "CRAFTING"
        : action.Item!.Category switch
        {
            ItemCategory.Food => "EATING",
            ItemCategory.Drink => "DRINKING",
            ItemCategory.Medical => "TREATING",
            _ => "USING"
        };

    private static string MessageText(SurvivalMessage message) => message switch
    {
        SurvivalMessage.InventoryFull => "NOT ENOUGH SPACE",
        SurvivalMessage.MissingIngredients => "MISSING INGREDIENTS",
        SurvivalMessage.QueueFull => "ACTION QUEUE FULL",
        SurvivalMessage.ActionCancelled => "ACTION CANCELLED",
        SurvivalMessage.CannotUse => "CANNOT USE THAT",
        SurvivalMessage.DroppedToGround => "NO SPACE, DROPPED ON GROUND",
        SurvivalMessage.Crafted => "CRAFTED",
        _ => string.Empty
    };
}
