using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Entities;
using Pralaya.Core.Input;
using Pralaya.Core.Interaction;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;

namespace Pralaya.Engine.UI.Screens;

/**
 * Menu radial konteks dunia (pengganti menu klik kanan Project Zomboid):
 * - Klik kanan pada pemain, peti, tumpukan lantai, karakter lain, atau lantai kosong (menu muncul di kursor).
 * - Tanpa mouse: E / A untuk wadah terdekat dalam jangkauan, atau diri sendiri (menu di tengah layar).
 *
 * Kenapa dipisah:
 * - Aturan pilihan dan eksekusi aksi (jarak jangkauan, status luka, ambil item) berada di `ContextActions` (`Pralaya.Core`)
 *   agar bisa diuji headless tanpa GPU; komponen visual cincin radial berada di `UIRadialMenu` (`UI/Components`);
 *   kelas ini hanya menjembatani keduanya.
 * - `OPEN` tidak bisa dijalankan oleh Core karena membuka layar UI, jadi diteruskan lewat `ContainerToOpen` ke `SurvivalGame`.
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` saat mode bermain aktif (bukan pause/inventory) ketika pemain klik kanan di dunia
 *   atau menekan E / A tanpa target UI lain.
 *
 * Contoh:
 * - Pemain klik kanan pada peti di dekatnya -> `Open(viewport, world, target, mousePos)` mengisi entri `OPEN`, `TAKE ALL`.
 * - Jika pemain memilih `OPEN`, `Update` menyetel `ContainerToOpen = _target.Container`, lalu `SurvivalGame` membukanya di `InventoryScreen`.
 */
public sealed class ContextActionMenu
{
    private readonly UIRadialMenu _radial = new();
    private readonly ContextOption[] _options = new ContextOption[ContextActions.MaxOptions];
    private ContextTarget _target;

    public bool IsOpen => _radial.IsOpen;

    // Diisi saat OPEN dipilih; SurvivalGame membuka inventory dengan wadah ini lalu mengosongkannya.
    public WorldContainer? ContainerToOpen { get; set; }

    /**
     * Membuka menu radial untuk target dunia tertentu dan mengisi seluruh opsinya dari `ContextActions.Build`.
     * Parameter: `viewport` untuk membatasi posisi cincin agar tidak terpotong tepi layar, `world` untuk mengecek kondisi
     * pemain/wadah, `target` berisi entitas/wadah/ubin yang diklik, dan `center` adalah titik pusat cincin (kursor atau tengah layar).
     * Contoh: `Open(viewport, world, ContextTarget.ForTile(10, 12), mousePos)` menampilkan opsi `WALK HERE` dan `RUN HERE`.
     */
    public void Open(Viewport viewport, SimulationWorld world, in ContextTarget target, Vector2 center)
    {
        _target = target;
        _radial.Open(center, viewport, TitleOf(target));
        var count = ContextActions.Build(world, target, _options);
        for ( var optionIndex = 0; optionIndex < count; optionIndex++ )
        {
            var option = _options[optionIndex];
            var detail = _radial.AddEntry(LabelOf(option.Action, target), optionIndex, hasChildren: false, canChoose: option.IsEnabled);
            if ( !option.IsEnabled )
            {
                detail.Append(ReasonText(option.BlockReason));
            }
            else if ( option.Item is not null )
            {
                detail.Append(option.Item.Name);
            }
        }
    }

    public void Close() => _radial.Close();

    /**
     * Memproses navigasi dan pilihan pada menu radial untuk satu frame.
     * Parameter: `inputRouter` membaca arah/klik/konfirmasi, `elapsedSeconds` untuk animasi/tahan tombol radial,
     * dan `world` untuk mengeksekusi aksi terpilih via `ContextActions.Execute`.
     */
    public void Update(InputRouter inputRouter, float elapsedSeconds, SimulationWorld world)
    {
        if ( _radial.Update(inputRouter, elapsedSeconds) != RadialResult.Chosen )
        {
            return;
        }

        if ( ContextActions.Execute(world, _target, _options[_radial.ChosenId]) == ContextResult.OpenInventory )
        {
            ContainerToOpen = _target.Container;
        }
    }

    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont? uiFont, SpriteFont? smallFont, Viewport viewport, InputDeviceKind device)
    {
        if ( uiFont is not null )
        {
            _radial.Draw(spriteBatch, pixelTexture, uiFont, smallFont ?? uiFont, viewport, device);
        }
    }

    private static string TitleOf(in ContextTarget target) => target.Kind switch
    {
        ContextTargetKind.Self => "YOU",
        ContextTargetKind.Character => target.Entity!.Kind == EntityKind.Zombie ? "ZOMBIE" : "SURVIVOR",
        ContextTargetKind.Container => target.Container!.Items.Name,
        _ => "FLOOR"
    };

    // Tumpukan lantai memakai kata "PICK UP", peti memakai "TAKE".
    private static string LabelOf(ContextAction action, in ContextTarget target) => action switch
    {
        ContextAction.Sit => "SIT",
        ContextAction.StandUp => "STAND UP",
        ContextAction.Eat => "EAT",
        ContextAction.Drink => "DRINK",
        ContextAction.Treat => "TREAT",
        ContextAction.Open => "OPEN",
        ContextAction.TakeAll => target.Container?.Kind == WorldContainerKind.GroundPile ? "PICK UP ALL" : "TAKE ALL",
        ContextAction.WalkHere => "WALK HERE",
        _ => "RUN HERE"
    };

    private static string ReasonText(ContextBlockReason reason) => reason switch
    {
        ContextBlockReason.TooFar => "TOO FAR",
        ContextBlockReason.Empty => "EMPTY",
        ContextBlockReason.NotHurt => "NOT HURT",
        _ => string.Empty
    };
}
