using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;

namespace Pralaya.Engine.UI.Screens;

/**
 * Menu radial pin saat bermain (tahan LB / L1 / Q), berpusat di pemain:
 * - Cincin utama = pin 1-10. Lepas tombol di pin = langsung pakai item itu (makan/minum/obat).
 * - A / Enter / klik kiri di pin = sub-menu aksi pin itu: USE, DROP, UNPIN.
 * Pemain tetap bisa berjalan selama menu terbuka (stik kiri / WASD); hanya panah dipakai menu.
 *
 * Kenapa dipisah:
 * - Data pin disimpan di `ItemPins` (`Pralaya.Core`), tampilan slot pin permanen di bawah layar digambar oleh `HudRenderer`,
 *   dan `QuickPinMenu` khusus menangani menu radial cepat saat tombol pin ditahan (memakai `UIRadialMenu`).
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` ketika pemain menahan tombol Quick Pin (`LB` / `L1` / `Q`) selama bermain.
 *
 * Contoh:
 * - Pemain menahan `Q`, mengarahkan kursor ke pin `1` (`WATER BOTTLE x2`), lalu melepas `Q` -> `Update` memanggil `survival.UsePin(0)`.
 * - Jika pemain menekan klik kiri / `A` pada pin `1`, `OpenedChild` membuka sub-menu `USE`, `DROP`, `UNPIN`.
 */
public sealed class QuickPinMenu
{
    public const string Title = "QUICK PINS";
    private const string EmptyLabel = "EMPTY";
    private const int CommandUse = 0;
    private const int CommandDrop = 1;
    private const int CommandUnpin = 2;
    // Nomor pin yang tampil (pin ke-10 ditekan dengan tombol 0 di keyboard).
    public static readonly string[] PinNumbers = ["1", "2", "3", "4", "5", "6", "7", "8", "9", "10"];

    private readonly UIRadialMenu _radial = new();

    public bool IsOpen => _radial.IsOpen;

    /**
     * Membuka menu radial pin di tengah layar dan mengisi 10 entri sesuai isi `world.Survival.Pins`.
     * Parameter: `viewport` menentukan titik tengah layar, `world` menyediakan data pin dan jumlah stok di inventory.
     */
    public void Open(Viewport viewport, SimulationWorld world)
    {
        _radial.Open(new Vector2(viewport.Width * 0.5f, viewport.Height * 0.5f), viewport, Title);
        var survival = world.Survival;
        for ( var pinIndex = 0; pinIndex < ItemPins.Count; pinIndex++ )
        {
            var item = survival.Pins[pinIndex];
            var count = item is null ? 0 : survival.Inventory.CountOf(item);
            var detail = _radial.AddEntry(item?.Name ?? EmptyLabel, pinIndex, hasChildren: item is not null, canChoose: item is { IsUsable: true } && count > 0);
            detail.Append(PinNumbers[pinIndex]);
            if ( item is not null )
            {
                detail.Append("   x").Append(count);
            }
        }
    }

    public void Close() => _radial.Close();

    /**
     * Memproses navigasi dan aksi menu radial pin untuk satu frame.
     * Parameter: `inputRouter` membaca arah/konfirmasi/lepas tombol, `elapsedSeconds` untuk timer radial,
     * dan `world` untuk menjalankan `UsePin`, `DropFromInventory`, atau `Unpin`.
     */
    public void Update(InputRouter inputRouter, float elapsedSeconds, SimulationWorld world)
    {
        var result = _radial.Update(inputRouter, elapsedSeconds);
        var survival = world.Survival;
        if ( result == RadialResult.OpenedChild )
        {
            var item = survival.Pins[_radial.ParentId];
            var count = item is null ? 0 : survival.Inventory.CountOf(item);
            _radial.AddEntry("USE", CommandUse, hasChildren: false, canChoose: item is { IsUsable: true } && count > 0);
            _radial.AddEntry("DROP", CommandDrop, hasChildren: false, canChoose: count > 0).Append("ONE STACK");
            _radial.AddEntry("UNPIN", CommandUnpin, hasChildren: false, canChoose: true).Append(PinNumbers[_radial.ParentId]);
            return;
        }

        if ( result != RadialResult.Chosen )
        {
            return;
        }

        // Dari cincin utama: ChosenId = nomor pin -> pakai. Dari sub-menu: ParentId = nomor pin, ChosenId = perintah.
        if ( _radial.ParentId < 0 )
        {
            survival.UsePin(_radial.ChosenId);
            return;
        }

        var pinIndex = _radial.ParentId;
        var pinned = survival.Pins[pinIndex];
        if ( _radial.ChosenId == CommandUse )
        {
            survival.UsePin(pinIndex);
        }
        else if ( _radial.ChosenId == CommandDrop && pinned is not null )
        {
            var slotIndex = survival.Inventory.FirstSlotOf(pinned);
            if ( slotIndex >= 0 )
            {
                world.DropFromInventory(slotIndex);
            }
        }
        else if ( _radial.ChosenId == CommandUnpin )
        {
            survival.Pins.Unpin(pinIndex);
        }
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont? uiFont, SpriteFont? smallFont, Viewport viewport, InputDeviceKind device)
    {
        if ( uiFont is not null )
        {
            _radial.Draw(spriteBatch, pixelTexture, uiFont, smallFont ?? uiFont, viewport, device);
        }
    }
}
