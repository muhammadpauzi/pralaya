using System.Globalization;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Pralaya.Core.Input;
using Pralaya.Core.Simulation;
using Pralaya.Core.Survival;
using Pralaya.Core.UI;
using Pralaya.Engine.Input;
using Pralaya.Engine.UI.Components;
using Pralaya.Engine.UI.Hud;
using Pralaya.Engine.UI.Layout;
using Pralaya.Engine.UI.Theme;

namespace Pralaya.Engine.UI.Screens;

/**
 * Layar inventory yang TIDAK menghentikan permainan (seperti PUBG / Project Zomboid): stik kiri / WASD tetap berjalan,
 * jadi panel diletakkan di tepi kiri dan kanan layar dan bagian tengah (pemain) tetap terlihat.
 * Dua tab di atas, ganti dengan RB / R1 / E atau klik:
 * - INVENTORY: kiri = inventory pemain (grid 5 x 4), kanan = sumber dekat pemain (GROUND atau peti). Atas dari baris pertama
 *   grid kanan memfokus pemilih sumber; kiri/kanan di situ mengganti sumber.
 * - CRAFTING: kiri = daftar resep, kanan = kartu detail resep (bahan, alat, hasil, status).
 * Navigasi slot hanya D-pad / panah. Aksi cepat satu tombol: A = pindah tumpukan, X / F = pakai, R = pindah semua (keyboard),
 * angka 1-0 = pasang pin. Aksi lain lewat menu radial bertingkat (tahan LB / Q): USE, MOVE, MOVE ALL, DROP, PIN > 1-10.
 * Mouse: klik kiri = pindah ke panel seberang, klik kanan = aksi cepat (pakai jika bisa dipakai, selain itu pindah),
 * seret (drag & drop) = taruh di slot tertentu (tukar/gabung), ke slot pin HUD (pasang pin), atau ke luar panel (taruh di lantai).
 * Slot hanya berisi tempat gambar (masih kosong), jumlah, dan nomor pin; detail item tampil di kartu tooltip di samping panel.
 *
 * Kenapa dipisah:
 * - Logika fokus grid/tab/sumber berada di `InventoryMenuState` (`Pralaya.Core`) agar bisa diuji headless di `Pralaya.Core.Tests`.
 * - Operasi transfer/pin/craft berada di `ItemContainer`, `ItemPins`, dan `SurvivalState` (`Pralaya.Core`).
 * - `InventoryScreen` di `Pralaya.Engine` bertugas menghitung tata letak layar, menangani drag & drop mouse, dan menggambar panel/tooltip/radial.
 *
 * Konteks:
 * - Dipanggil oleh `SurvivalGame` setiap frame saat `IsVisible == true`: `Update` sebelum simulasi, `Draw` sebelum `HudRenderer`,
 *   dan `DrawOverlay` sesudah `HudRenderer` agar item yang diseret/menu radial tampil di paling atas.
 *
 * Contoh:
 * - `Open(world, crate)` dari menu konteks `OPEN` langsung membuka tab `INVENTORY` dengan panel kanan menampilkan isi `crate`.
 * - Menyeret item dari slot kiri ke kotak pin HUD ke-1 di bawah layar memanggil `survival.Pins.Pin(0, item)`.
 */
public sealed class InventoryScreen
{
    private const int SlotSizePx = 60;
    private const int SlotGapPx = 6;
    private const int SlotPaddingPx = 6;
    // Jarak panel dari tepi kiri/kanan layar dan ruang dalam latar panel (pixel).
    private const int SideMarginPx = 36;
    private const int PanelPaddingPx = 16;
    private const int HeaderHeightPx = 32;
    private const int HeaderGapPx = 12;
    private const int RecipeRowHeightPx = 40;
    private const int RecipeRowGapPx = 4;
    private const int TabTopPx = 22;
    // Ruang atas (panel kondisi tubuh HUD) dan bawah (progress aksi, pin HUD, bar petunjuk) yang tidak ditutup panel.
    private const int TopReservePx = 180;
    private const int BottomReservePx = 160;
    private const int TooltipGapPx = 14;
    private const int TooltipMinWidthPx = 250;
    private const int TooltipEdgePx = 8;
    private const int GroundSource = 0;
    private const int MaxSources = 1 + 16;
    private const int MaxRightSlots = 24;
    // shortcut: daftar resep tampil paling banyak 24 baris tanpa scroll, tambahkan UIScrollView jika resep lebih banyak.
    private const int MaxRecipes = 24;
    private const string InventoryTitle = "INVENTORY";
    private const string RecipesTitle = "RECIPES";
    private const string ReadyText = "READY";
    private const string MissingText = "MISSING";
    private const string EmptyPinText = "EMPTY";
    // Id perintah menu radial item.
    private const int CommandUse = 0;
    private const int CommandMove = 1;
    private const int CommandMoveAll = 2;
    private const int CommandDrop = 3;
    private const int CommandPin = 4;
    private const int CommandUnpin = 5;

    private static readonly int PanelWidthPx = ( InventoryMenuState.Columns * SlotSizePx ) + ( ( InventoryMenuState.Columns - 1 ) * SlotGapPx );
    private static readonly int LeftGridHeightPx = GridHeight(( InventoryMenuState.LeftCount + InventoryMenuState.Columns - 1 ) / InventoryMenuState.Columns);
    private static readonly string[] TabLabels = ["INVENTORY", "CRAFTING"];
    // Teks kategori, urutan sama dengan enum ItemCategory (ToString() enum membuat string baru tiap dipanggil).
    private static readonly string[] CategoryLabels = ["MATERIAL", "FOOD", "DRINK", "MEDICAL", "TOOL"];

    // Kotak tiap slot/baris di layar; dipakai bersama untuk menggambar dan mendeteksi mouse.
    private readonly RectI[] _leftRects = new RectI[InventoryMenuState.LeftCount];
    private readonly RectI[] _rightRects = new RectI[MaxRightSlots];
    private readonly RectI[] _recipeRects = new RectI[MaxRecipes];
    private int _rightCount;
    private int _recipeCount;
    private Rectangle _leftPanel;
    private Rectangle _rightPanel;
    private Rectangle _leftHeader;
    private Rectangle _rightHeader;

    // Daftar sumber kanan yang diisi ulang tiap frame tanpa memori baru.
    private readonly ItemContainer[] _sources = new ItemContainer[MaxSources];
    private int _sourceCount;
    // Tampilan GROUND saat belum ada tumpukan di kotak pemain (selalu kosong; tumpukan asli dibuat saat barang ditaruh).
    private readonly ItemContainer _emptyGround = new("GROUND", WorldContainer.GroundSlots);
    private readonly StringBuilder _textBuffer = new(32);
    private readonly UIDetailCard _card = new();
    private readonly UITabBar _tabBar = new(TabLabels.Length);
    // Menu radial item yang sedang difokus; _radialItem = item saat menu dibuka (aksi dibatalkan jika slotnya berubah).
    private readonly UIRadialMenu _radial = new();
    private ItemDefinition? _radialItem;
    private InputDeviceKind _activeDevice;
    // Panah judul kanan yang ditunjuk mouse (-1/+1, atau 0).
    private int _hoveredHeaderSide;

    /**
     * Drag & drop mouse. Tekan kiri di slot berisi mencatat asal (_dragContainer/_dragSlot); baru dianggap seret setelah
     * kursor bergeser lebih dari DragThresholdPx, supaya klik biasa tetap menjadi "pindah ke panel seberang".
     */
    private const int DragThresholdPx = 6;
    private ItemContainer? _dragContainer;
    private InventoryPanel _dragPanel;
    private int _dragSlot = -1;
    private Point _dragStart;
    private bool _isDragging;
    private Point _pointer;

    public InventoryMenuState State { get; } = new();

    public bool IsVisible { get; private set; }

    // Menu radial item terbuka: SurvivalGame memakai ini agar tombol panah tidak ikut menggerakkan pemain.
    public bool IsRadialOpen => _radial.IsOpen;

    /**
     * Membuka tab INVENTORY. preferred = wadah yang ingin langsung ditampilkan di panel kanan (OPEN dari menu konteks);
     * tanpa itu, peti/lantai berisi terdekat yang dipilih.
     */
    public void Open(SimulationWorld world, WorldContainer? preferred = null)
    {
        IsVisible = true;
        State.Reset();
        CancelDrag();
        RefreshSources(world);
        var sourceIndex = preferred is null ? -1 : Array.IndexOf(_sources, preferred.Items, 0, _sourceCount);
        if ( sourceIndex >= 0 )
        {
            State.SetSource(sourceIndex, _sourceCount);
        }
        else if ( world.NearbyContainers.Count > 0 )
        {
            State.SetSource(GroundSource + 1, _sourceCount);
        }
    }

    public void Close()
    {
        IsVisible = false;
        _radial.Close();
        CancelDrag();
    }

    // Kursor di atas panel inventory (klik kanan di luar panel diteruskan sebagai menu konteks dunia).
    public bool IsPointerOverPanels(Point pointer) => _leftPanel.Contains(pointer) || _rightPanel.Contains(pointer);

    // Memproses input satu frame. Gerak pemain diproses SurvivalGame terpisah, jadi layar ini tidak memakai WASD / stik kiri.
    public void Update(InputRouter inputRouter, Viewport viewport, SimulationWorld world, float elapsedSeconds)
    {
        _activeDevice = inputRouter.ActiveDevice;
        if ( !world.Player.IsAlive )
        {
            Close();
            return;
        }

        RefreshSources(world);
        ComputeLayout(viewport, world);
        State.Clamp(_sourceCount, _rightCount, _recipeCount);

        // Menu radial menelan semua input menu selama terbuka (B kembali, A memilih, dst.).
        if ( _radial.IsOpen )
        {
            HandleRadialResult(_radial.Update(inputRouter, elapsedSeconds), world);
            return;
        }

        if ( inputRouter.IsInventoryClosePressed() )
        {
            Close();
            return;
        }

        var clickedTab = _tabBar.FindPointerSelection(inputRouter);
        if ( clickedTab >= 0 && inputRouter.IsLeftClickJustPressed )
        {
            State.SetTab(( InventoryTab )clickedTab);
            return;
        }

        if ( inputRouter.IsTabNextPressed() )
        {
            State.NextTab();
            return;
        }

        if ( State.Tab == InventoryTab.Crafting )
        {
            UpdateCrafting(inputRouter, world);
            return;
        }

        var deltaX = inputRouter.IsNavLeftPressed() ? -1 : inputRouter.IsNavRightPressed() ? 1 : 0;
        var deltaY = inputRouter.IsNavUpPressed() ? -1 : inputRouter.IsNavDownPressed() ? 1 : 0;
        if ( deltaX != 0 || deltaY != 0 )
        {
            State.Move(deltaX, deltaY, _rightCount, _sourceCount);
        }

        var isPointerOnItem = UpdatePointer(inputRouter, viewport, world);
        var survival = world.Survival;
        var pinKey = inputRouter.PinKeyPressed();
        if ( pinKey >= 0 )
        {
            // Angka saat slot berisi difokus = pasang pin; slot kosong = pakai pin seperti saat bermain.
            var focused = FocusedStack(world);
            if ( focused.IsEmpty )
            {
                survival.UsePin(pinKey);
            }
            else
            {
                survival.Pins.Pin(pinKey, focused.Item!);
            }
        }

        if ( UpdateDrag(inputRouter, viewport, world, isPointerOnItem) )
        {
            return;
        }

        if ( inputRouter.IsRadialJustPressed() )
        {
            OpenItemRadial(viewport, world);
            return;
        }

        if ( isPointerOnItem && inputRouter.IsRightClickJustPressed )
        {
            QuickAction(world);
        }
        else if ( inputRouter.IsMenuConfirmPressed() )
        {
            MoveFocusedStack(world);
        }
        else if ( inputRouter.IsMoveAllPressed() )
        {
            MoveAll(world);
        }
        else if ( inputRouter.IsUseItemPressed() )
        {
            UseFocusedItem(world);
        }
    }

    // Menggambar panel di atas dunia 3D (tanpa menggelapkan seluruh layar, supaya pemain tetap terlihat). Di luar Begin/End.
    public void Draw(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont? uiFont, SpriteFont? smallFont, Viewport viewport, SimulationWorld world, float totalSeconds)
    {
        if ( !IsVisible || uiFont is null )
        {
            return;
        }

        var small = smallFont ?? uiFont;
        RefreshSources(world);
        ComputeLayout(viewport, world);
        State.Clamp(_sourceCount, _rightCount, _recipeCount);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        _tabBar.Layout(viewport.Width * 0.5f, TabTopPx, uiFont, TabLabels);
        _tabBar.Draw(spriteBatch, pixelTexture, uiFont, TabLabels, ( int )State.Tab, totalSeconds, small, null, NextTabKey(_activeDevice));

        if ( State.Tab == InventoryTab.Inventory )
        {
            DrawInventoryTab(spriteBatch, pixelTexture, uiFont, small, viewport, world);
        }
        else
        {
            DrawCraftingTab(spriteBatch, pixelTexture, uiFont, small, world);
        }

        // Petunjuk di bawah deretan tab (bukan di bawah layar, supaya tidak menimpa baris pin). Saat menu radial terbuka, petunjuknya sendiri yang tampil.
        if ( !_radial.IsOpen )
        {
            var hints = State.Tab == InventoryTab.Inventory ? ControlHints.Inventory(_activeDevice) : ControlHints.Crafting(_activeDevice);
            ControlHintBar.DrawMenuHints(spriteBatch, pixelTexture, small, hints, viewport);
        }

        spriteBatch.End();
    }

    /**
     * Lapisan paling atas, digambar setelah HUD: menu radial item, atau item yang sedang diseret (mengikuti kursor)
     * beserta garis tepi slot pin HUD yang ditunjuk sebagai sasaran.
     */
    public void DrawOverlay(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont? uiFont, SpriteFont? smallFont, Viewport viewport)
    {
        if ( !IsVisible || uiFont is null )
        {
            return;
        }

        var small = smallFont ?? uiFont;
        _radial.Draw(spriteBatch, pixelTexture, uiFont, small, viewport, _activeDevice);
        if ( !_isDragging || _dragContainer is null )
        {
            return;
        }

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        var pinIndex = PinSlotAt(viewport, _pointer);
        if ( pinIndex >= 0 )
        {
            DrawOutline(spriteBatch, pixelTexture, HudRenderer.PinSlotBounds(viewport, pinIndex), UITheme.TextActive);
        }

        // Salinan slot setengah transparan, berpusat di kursor.
        var ghost = new RectI(_pointer.X - ( SlotSizePx / 2 ), _pointer.Y - ( SlotSizePx / 2 ), SlotSizePx, SlotSizePx);
        spriteBatch.Draw(pixelTexture, new Rectangle(ghost.X, ghost.Y, ghost.Width, ghost.Height), Color.Black * 0.5f);
        DrawSlot(spriteBatch, pixelTexture, small, ghost, _dragContainer[_dragSlot], pins: null, isFocused: true);
        spriteBatch.End();
    }

    // Tab CRAFTING: atas/bawah memilih resep, A / Enter / klik memasukkan crafting ke antrean.
    private void UpdateCrafting(InputRouter inputRouter, SimulationWorld world)
    {
        var deltaY = inputRouter.IsNavUpPressed() ? -1 : inputRouter.IsNavDownPressed() ? 1 : 0;
        if ( deltaY != 0 )
        {
            State.MoveRecipe(deltaY, _recipeCount);
        }

        var pointerIndex = UILayout.FindContainingIndex(_recipeRects, inputRouter.MousePosition);
        var isPointerOnRecipe = pointerIndex >= 0 && pointerIndex < _recipeCount;
        if ( isPointerOnRecipe && ( inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed ) )
        {
            State.FocusRecipe(pointerIndex, _recipeCount);
        }

        var pinKey = inputRouter.PinKeyPressed();
        if ( pinKey >= 0 )
        {
            world.Survival.UsePin(pinKey);
        }

        if ( _recipeCount > 0 && ( inputRouter.IsMenuConfirmPressed() || ( isPointerOnRecipe && inputRouter.IsLeftClickJustPressed ) ) )
        {
            world.Survival.QueueCraft(world.Database.Recipes[State.RecipeIndex], world.CraftSources);
        }
    }

    /**
     * Mengisi daftar sumber kanan: GROUND (tumpukan di kotak pemain atau tampilan kosong), lalu wadah di dekat pemain.
     * Urutannya mengikuti SimulationWorld.NearbyContainers sehingga stabil selama pemain diam.
     */
    private void RefreshSources(SimulationWorld world)
    {
        _sources[GroundSource] = world.PlayerTilePile?.Items ?? _emptyGround;
        _sourceCount = GroundSource + 1;
        var nearby = world.NearbyContainers;
        for ( var nearbyIndex = 0; nearbyIndex < nearby.Count && _sourceCount < MaxSources; nearbyIndex++ )
        {
            _sources[_sourceCount++] = nearby[nearbyIndex].Items;
        }
    }

    /**
     * Tata letak: panel kiri menempel tepi kiri, panel kanan menempel tepi kanan, tengah dibiarkan kosong untuk melihat pemain.
     * Tinggi acuan = grid inventory (tetap), jadi panel tidak melompat saat sumber atau tab berganti.
     * Dihitung di Update dan Draw dengan ukuran tetap (tanpa font) agar area klik mouse selalu sama dengan gambar.
     */
    private void ComputeLayout(Viewport viewport, SimulationWorld world)
    {
        var source = _sources[State.SourceIndex];
        _rightCount = Math.Min(source.SlotCount, MaxRightSlots);
        _recipeCount = Math.Min(world.Database.Recipes.Length, MaxRecipes);

        var blockHeight = HeaderHeightPx + HeaderGapPx + LeftGridHeightPx;
        var freeHeight = viewport.Height - TopReservePx - BottomReservePx;
        var top = TopReservePx + Math.Max(0, ( freeHeight - blockHeight ) / 2);
        var panelTop = top + HeaderHeightPx + HeaderGapPx;
        var leftX = SideMarginPx + PanelPaddingPx;
        var rightX = viewport.Width - SideMarginPx - PanelPaddingPx - PanelWidthPx;

        _leftHeader = new Rectangle(leftX, top, PanelWidthPx, HeaderHeightPx);
        _rightHeader = new Rectangle(rightX, top, PanelWidthPx, HeaderHeightPx);
        ArrangeGrid(_leftRects, _leftRects.Length, leftX, panelTop);
        ArrangeGrid(_rightRects, _rightCount, rightX, panelTop);
        Array.Clear(_rightRects, _rightCount, _rightRects.Length - _rightCount);

        for ( var rowIndex = 0; rowIndex < _recipeCount; rowIndex++ )
        {
            _recipeRects[rowIndex] = new RectI(leftX, panelTop + ( rowIndex * ( RecipeRowHeightPx + RecipeRowGapPx ) ), PanelWidthPx, RecipeRowHeightPx);
        }

        // Daftar resep hanya bisa diklik di tab CRAFTING, slot hanya di tab INVENTORY.
        if ( State.Tab == InventoryTab.Inventory )
        {
            Array.Clear(_recipeRects);
        }

        var rightHeight = GridHeight(( _rightCount + InventoryMenuState.Columns - 1 ) / InventoryMenuState.Columns);
        var recipesHeight = ( _recipeCount * ( RecipeRowHeightPx + RecipeRowGapPx ) ) - RecipeRowGapPx;
        var leftContentHeight = State.Tab == InventoryTab.Inventory ? LeftGridHeightPx : recipesHeight;
        _leftPanel = PanelBounds(leftX, top, HeaderHeightPx + HeaderGapPx + leftContentHeight);
        _rightPanel = PanelBounds(rightX, top, HeaderHeightPx + HeaderGapPx + rightHeight);
    }

    private static Rectangle PanelBounds(int contentX, int contentTop, int contentHeight) =>
        new(contentX - PanelPaddingPx, contentTop - PanelPaddingPx, PanelWidthPx + ( PanelPaddingPx * 2 ), contentHeight + ( PanelPaddingPx * 2 ));

    private static int GridHeight(int rows) => rows <= 0 ? 0 : ( rows * SlotSizePx ) + ( ( rows - 1 ) * SlotGapPx );

    private static void ArrangeGrid(RectI[] rects, int count, int left, int top)
    {
        for ( var slotIndex = 0; slotIndex < count; slotIndex++ )
        {
            var column = slotIndex % InventoryMenuState.Columns;
            var row = slotIndex / InventoryMenuState.Columns;
            rects[slotIndex] = new RectI(left + ( column * ( SlotSizePx + SlotGapPx ) ), top + ( row * ( SlotSizePx + SlotGapPx ) ), SlotSizePx, SlotSizePx);
        }
    }

    /**
     * Mouse: fokus pindah ke slot di bawah kursor saat mouse bergerak atau diklik; klik panah judul kanan mengganti sumber.
     * Mengembalikan true jika kursor sedang di atas slot dan aktif (klik kiri/kanan lalu diproses sebagai aksi).
     */
    private bool UpdatePointer(InputRouter inputRouter, Viewport viewport, SimulationWorld world)
    {
        var mouse = inputRouter.MousePosition;
        _hoveredHeaderSide = _rightHeader.Contains(mouse) ? UIOptionSelector.SideAt(_rightHeader, mouse.X) : 0;
        if ( _hoveredHeaderSide != 0 && inputRouter.IsLeftClickJustPressed )
        {
            // Sumber berganti: susun ulang panel kanan sekarang juga agar sisa frame ini memakai isi yang baru.
            State.MoveSource(_hoveredHeaderSide, _sourceCount);
            ComputeLayout(viewport, world);
            State.Clamp(_sourceCount, _rightCount, _recipeCount);
            return false;
        }

        var isPointerActive = inputRouter.HasMouseMoved || inputRouter.IsLeftClickJustPressed || inputRouter.IsRightClickJustPressed;
        var leftIndex = UILayout.FindContainingIndex(_leftRects, mouse);
        if ( leftIndex >= 0 )
        {
            if ( isPointerActive )
            {
                State.Focus(InventoryPanel.Left, leftIndex);
            }

            return isPointerActive;
        }

        var rightIndex = UILayout.FindContainingIndex(_rightRects, mouse);
        if ( rightIndex >= 0 && rightIndex < _rightCount )
        {
            if ( isPointerActive )
            {
                State.Focus(InventoryPanel.Right, rightIndex);
            }

            return isPointerActive;
        }

        return false;
    }

    // Isi slot yang difokus (kosong jika fokus di pemilih sumber).
    private ItemStack FocusedStack(SimulationWorld world) => State.Panel switch
    {
        InventoryPanel.Left => world.Survival.Inventory[State.LeftIndex],
        InventoryPanel.Right => _sources[State.SourceIndex][State.RightIndex],
        _ => default
    };

    /**
     * Menu radial untuk item yang difokus. Isi cincin utama tergantung panel:
     * inventory = USE, MOVE, MOVE ALL, DROP, PIN > (1-10), UNPIN; sumber kanan = TAKE, TAKE ALL, PIN >, UNPIN.
     * Pusat menu di tengah layar, dijepit agar muat di layar.
     */
    private void OpenItemRadial(Viewport viewport, SimulationWorld world)
    {
        var stack = FocusedStack(world);
        if ( stack.IsEmpty )
        {
            return;
        }

        var item = stack.Item!;
        // Di tengah layar (sama seperti menu pin) supaya cincin tidak menutupi panel.
        var center = new Vector2(viewport.Width * 0.5f, viewport.Height * 0.5f);
        _radialItem = item;
        _radial.Open(center, viewport, item.Name);

        var sourceName = _sources[State.SourceIndex].Name;
        if ( State.Panel == InventoryPanel.Left )
        {
            _radial.AddEntry("USE", CommandUse, hasChildren: false, canChoose: item.IsUsable);
            _radial.AddEntry("MOVE", CommandMove, hasChildren: false, canChoose: true).Append("TO ").Append(sourceName);
            _radial.AddEntry("MOVE ALL", CommandMoveAll, hasChildren: false, canChoose: true).Append("TO ").Append(sourceName);
            _radial.AddEntry("DROP", CommandDrop, hasChildren: false, canChoose: true).Append("ON GROUND");
        }
        else
        {
            _radial.AddEntry("TAKE", CommandMove, hasChildren: false, canChoose: true).Append("TO ").Append(InventoryTitle);
            _radial.AddEntry("TAKE ALL", CommandMoveAll, hasChildren: false, canChoose: true).Append("FROM ").Append(sourceName);
        }

        var pinIndex = world.Survival.Pins.IndexOf(item);
        var pinDetail = _radial.AddEntry("PIN", CommandPin, hasChildren: true, canChoose: false);
        if ( pinIndex >= 0 )
        {
            pinDetail.Append("NOW ").Append(QuickPinMenu.PinNumbers[pinIndex]);
            _radial.AddEntry("UNPIN", CommandUnpin, hasChildren: false, canChoose: true).Append(QuickPinMenu.PinNumbers[pinIndex]);
        }
        else
        {
            pinDetail.Append("1 - 10");
        }
    }

    // Menjalankan pilihan menu radial. Slot yang isinya sudah berubah (dipakai/dipindah selama menu terbuka) diabaikan.
    private void HandleRadialResult(RadialResult result, SimulationWorld world)
    {
        var survival = world.Survival;
        if ( result == RadialResult.OpenedChild && _radial.ParentId == CommandPin )
        {
            for ( var pinIndex = 0; pinIndex < ItemPins.Count; pinIndex++ )
            {
                _radial.AddEntry(QuickPinMenu.PinNumbers[pinIndex], pinIndex, hasChildren: false, canChoose: true)
                    .Append(survival.Pins[pinIndex]?.Name ?? EmptyPinText);
            }

            return;
        }

        if ( result != RadialResult.Chosen || _radialItem is null )
        {
            return;
        }

        if ( _radial.ParentId == CommandPin )
        {
            survival.Pins.Pin(_radial.ChosenId, _radialItem);
            return;
        }

        if ( _radial.ChosenId == CommandUnpin )
        {
            var pinIndex = survival.Pins.IndexOf(_radialItem);
            if ( pinIndex >= 0 )
            {
                survival.Pins.Unpin(pinIndex);
            }

            return;
        }

        if ( FocusedStack(world).Item != _radialItem )
        {
            return;
        }

        switch ( _radial.ChosenId )
        {
            case CommandUse:
                UseFocusedItem(world);
                break;
            case CommandMove:
                MoveFocusedStack(world);
                break;
            case CommandMoveAll:
                MoveAll(world);
                break;
            case CommandDrop when State.Panel == InventoryPanel.Left:
                world.DropFromInventory(State.LeftIndex);
                break;
        }
    }

    /**
     * Drag & drop mouse. Mengembalikan true jika frame ini dipakai drag (aksi lain dilewati).
     * Lepas tanpa sempat menyeret = klik biasa: tumpukan pindah ke panel seberang (sama seperti A / Enter).
     */
    private bool UpdateDrag(InputRouter inputRouter, Viewport viewport, SimulationWorld world, bool isPointerOnItem)
    {
        _pointer = inputRouter.MousePosition;
        if ( _dragSlot < 0 )
        {
            var focused = FocusedStack(world);
            if ( !isPointerOnItem || !inputRouter.IsLeftClickJustPressed || focused.IsEmpty )
            {
                return false;
            }

            _dragPanel = State.Panel;
            _dragContainer = State.Panel == InventoryPanel.Left ? world.Survival.Inventory : _sources[State.SourceIndex];
            _dragSlot = State.Panel == InventoryPanel.Left ? State.LeftIndex : State.RightIndex;
            _dragStart = _pointer;
            _isDragging = false;
            return true;
        }

        // Isi slot asal hilang selama ditahan (mis. dipakai antrean): batalkan.
        if ( _dragContainer is null || _dragContainer[_dragSlot].IsEmpty )
        {
            CancelDrag();
            return false;
        }

        if ( inputRouter.IsLeftButtonDown )
        {
            var offsetX = _pointer.X - _dragStart.X;
            var offsetY = _pointer.Y - _dragStart.Y;
            _isDragging |= ( offsetX * offsetX ) + ( offsetY * offsetY ) > DragThresholdPx * DragThresholdPx;
            return true;
        }

        if ( _isDragging )
        {
            Drop(viewport, world);
        }
        else
        {
            State.Focus(_dragPanel, _dragSlot);
            MoveFocusedStack(world);
        }

        CancelDrag();
        return true;
    }

    /**
     * Item dilepas di: slot panel kiri/kanan (taruh di slot itu, tukar/gabung), slot pin HUD (pasang pin),
     * atau di luar panel (taruh di lantai kotak pemain). Dilepas di bagian panel yang bukan slot = batal.
     */
    private void Drop(Viewport viewport, SimulationWorld world)
    {
        var survival = world.Survival;
        var item = _dragContainer![_dragSlot].Item!;
        var pinIndex = PinSlotAt(viewport, _pointer);
        if ( pinIndex >= 0 )
        {
            survival.Pins.Pin(pinIndex, item);
            return;
        }

        var leftIndex = UILayout.FindContainingIndex(_leftRects, _pointer);
        if ( leftIndex >= 0 )
        {
            ItemContainer.MoveToSlot(_dragContainer, _dragSlot, survival.Inventory, leftIndex);
            State.Focus(InventoryPanel.Left, leftIndex);
            return;
        }

        var rightIndex = UILayout.FindContainingIndex(_rightRects, _pointer);
        if ( rightIndex >= 0 && rightIndex < _rightCount )
        {
            ItemContainer.MoveToSlot(_dragContainer, _dragSlot, ResolveTarget(world), rightIndex);
            State.Focus(InventoryPanel.Right, rightIndex);
            return;
        }

        if ( IsPointerOverPanels(_pointer) )
        {
            return;
        }

        var pile = world.GetOrCreateGroundPile(world.PlayerTileX, world.PlayerTileZ).Items;
        var stack = _dragContainer[_dragSlot];
        if ( ItemContainer.Transfer(_dragContainer, _dragSlot, pile, stack.Count) == 0 && !ReferenceEquals(_dragContainer, pile) )
        {
            survival.ShowMessage(SurvivalMessage.InventoryFull);
        }
    }

    private void CancelDrag()
    {
        _dragSlot = -1;
        _dragContainer = null;
        _isDragging = false;
    }

    private bool IsDragSource(ItemContainer container, int slotIndex) =>
        _isDragging && _dragSlot == slotIndex && ReferenceEquals(_dragContainer, container);

    private static int PinSlotAt(Viewport viewport, Point pointer)
    {
        for ( var pinIndex = 0; pinIndex < ItemPins.Count; pinIndex++ )
        {
            if ( HudRenderer.PinSlotBounds(viewport, pinIndex).Contains(pointer) )
            {
                return pinIndex;
            }
        }

        return -1;
    }

    // Klik kanan di slot: item inventory yang bisa dipakai = pakai; selain itu pindah ke panel seberang.
    private void QuickAction(SimulationWorld world)
    {
        var stack = FocusedStack(world);
        if ( State.Panel == InventoryPanel.Left && stack.Item is { IsUsable: true } )
        {
            UseFocusedItem(world);
            return;
        }

        MoveFocusedStack(world);
    }

    // A / Enter / klik kiri: kiri = pindah satu tumpukan ke sumber kanan, kanan = ambil tumpukan ke inventory.
    private void MoveFocusedStack(SimulationWorld world)
    {
        var survival = world.Survival;
        if ( State.Panel == InventoryPanel.Left )
        {
            var stack = survival.Inventory[State.LeftIndex];
            if ( !stack.IsEmpty && ItemContainer.Transfer(survival.Inventory, State.LeftIndex, ResolveTarget(world), stack.Count) == 0 )
            {
                survival.ShowMessage(SurvivalMessage.InventoryFull);
            }

            return;
        }

        if ( State.Panel != InventoryPanel.Right )
        {
            return;
        }

        var source = _sources[State.SourceIndex];
        var rightStack = source[State.RightIndex];
        if ( !rightStack.IsEmpty && ItemContainer.Transfer(source, State.RightIndex, survival.Inventory, rightStack.Count) == 0 )
        {
            survival.ShowMessage(SurvivalMessage.InventoryFull);
        }
    }

    // R / radial MOVE ALL: pindah semua isi panel yang difokus ke panel seberang.
    private void MoveAll(SimulationWorld world)
    {
        if ( State.Panel == InventoryPanel.SourceHeader )
        {
            return;
        }

        var survival = world.Survival;
        var isFromInventory = State.Panel == InventoryPanel.Left;
        var from = isFromInventory ? survival.Inventory : _sources[State.SourceIndex];
        if ( from.IsEmpty )
        {
            return;
        }

        var to = isFromInventory ? ResolveTarget(world) : survival.Inventory;
        if ( ItemContainer.TransferAll(from, to) == 0 )
        {
            survival.ShowMessage(SurvivalMessage.InventoryFull);
        }
    }

    // X / F / radial USE: pakai item di inventory (masuk antrean). Item di peti harus diambil dulu.
    private void UseFocusedItem(SimulationWorld world)
    {
        var survival = world.Survival;
        var stack = State.Panel == InventoryPanel.Left ? survival.Inventory[State.LeftIndex] : default;
        if ( stack.IsEmpty )
        {
            survival.ShowMessage(SurvivalMessage.CannotUse);
            return;
        }

        survival.QueueUse(stack.Item!);
    }

    // Wadah tujuan saat menaruh dari inventory: GROUND berarti tumpukan di kotak pemain (dibuat jika belum ada).
    private ItemContainer ResolveTarget(SimulationWorld world)
    {
        if ( State.SourceIndex != GroundSource )
        {
            return _sources[State.SourceIndex];
        }

        var pile = world.GetOrCreateGroundPile(world.PlayerTileX, world.PlayerTileZ).Items;
        _sources[GroundSource] = pile;
        return pile;
    }

    private void DrawInventoryTab(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, Viewport viewport, SimulationWorld world)
    {
        DrawPanelBackground(spriteBatch, pixelTexture, _leftPanel);
        DrawPanelBackground(spriteBatch, pixelTexture, _rightPanel);

        // Judul kiri: INVENTORY + berat total.
        _textBuffer.Clear();
        _textBuffer.Append(CultureInfo.InvariantCulture, $"{world.Survival.Inventory.TotalWeight:0.0} KG");
        DrawHeaderText(spriteBatch, uiFont, smallFont, _leftHeader, InventoryTitle, _textBuffer);

        // Judul kanan: pemilih sumber < CRATE > (disorot saat difokus D-pad).
        var isHeaderFocused = State.Panel == InventoryPanel.SourceHeader;
        if ( isHeaderFocused )
        {
            spriteBatch.Draw(pixelTexture, _rightHeader, Color.White * 0.1f);
        }

        var emphasis = isHeaderFocused || _hoveredHeaderSide != 0 ? 1f : 0.6f;
        UIOptionSelector.Draw(spriteBatch, uiFont, _rightHeader, _sources[State.SourceIndex].Name, emphasis, _hoveredHeaderSide);

        var survival = world.Survival;
        for ( var slotIndex = 0; slotIndex < _leftRects.Length; slotIndex++ )
        {
            var isFocused = State.Panel == InventoryPanel.Left && State.LeftIndex == slotIndex;
            var stack = IsDragSource(survival.Inventory, slotIndex) ? default : survival.Inventory[slotIndex];
            DrawSlot(spriteBatch, pixelTexture, smallFont, _leftRects[slotIndex], stack, survival.Pins, isFocused);
        }

        var source = _sources[State.SourceIndex];
        for ( var slotIndex = 0; slotIndex < _rightCount; slotIndex++ )
        {
            var isFocused = State.Panel == InventoryPanel.Right && State.RightIndex == slotIndex;
            var stack = IsDragSource(source, slotIndex) ? default : source[slotIndex];
            DrawSlot(spriteBatch, pixelTexture, smallFont, _rightRects[slotIndex], stack, survival.Pins, isFocused);
        }

        DrawItemTooltip(spriteBatch, pixelTexture, uiFont, smallFont, viewport, world);
    }

    private void DrawCraftingTab(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, SimulationWorld world)
    {
        DrawPanelBackground(spriteBatch, pixelTexture, _leftPanel);
        _textBuffer.Clear();
        _textBuffer.Append(_recipeCount);
        DrawHeaderText(spriteBatch, uiFont, smallFont, _leftHeader, RecipesTitle, _textBuffer);

        for ( var rowIndex = 0; rowIndex < _recipeCount; rowIndex++ )
        {
            DrawRecipeRow(spriteBatch, pixelTexture, uiFont, smallFont, _recipeRects[rowIndex], world.Database.Recipes[rowIndex], world, State.RecipeIndex == rowIndex);
        }

        if ( _recipeCount == 0 )
        {
            return;
        }

        // Kartu detail resep sejajar panel kanan (lebar tetap = lebar panel).
        BuildRecipeCard(world.Database.Recipes[State.RecipeIndex], world);
        var size = _card.Measure(uiFont, smallFont, _rightPanel.Width);
        _card.Draw(spriteBatch, pixelTexture, uiFont, smallFont, new Rectangle(_rightPanel.X, _rightPanel.Y, size.X, size.Y));
    }

    private static void DrawPanelBackground(SpriteBatch spriteBatch, Texture2D pixelTexture, Rectangle bounds) =>
        spriteBatch.Draw(pixelTexture, bounds, Color.Black * 0.68f);

    // Judul panel: teks besar kiri dan info kecil redup kanan, sejajar tengah tinggi judul.
    private static void DrawHeaderText(SpriteBatch spriteBatch, SpriteFont uiFont, SpriteFont smallFont, Rectangle header, string title, StringBuilder info)
    {
        var titleTop = MathF.Round(header.Y + ( ( header.Height - uiFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(uiFont, title, new Vector2(header.X, titleTop), UITheme.TextActive);
        var infoWidth = smallFont.MeasureString(info).X;
        var infoTop = MathF.Round(header.Y + ( ( header.Height - smallFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(smallFont, info, new Vector2(MathF.Round(header.Right - infoWidth), infoTop), UITheme.TextMuted);
    }

    /**
     * Satu slot: kotak putih tipis (lebih terang saat difokus, ditambah garis tepi putih), nomor pin di kiri atas,
     * dan jumlah di kanan bawah. Tempat gambar item sengaja dibiarkan kosong sampai ikon tersedia.
     */
    private void DrawSlot(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont smallFont, RectI rect, ItemStack stack, ItemPins? pins, bool isFocused)
    {
        var bounds = new Rectangle(rect.X, rect.Y, rect.Width, rect.Height);
        spriteBatch.Draw(pixelTexture, bounds, Color.White * ( isFocused ? 0.18f : stack.IsEmpty ? 0.04f : 0.09f ));
        if ( isFocused )
        {
            DrawOutline(spriteBatch, pixelTexture, bounds, Color.White * 0.75f);
        }

        if ( stack.IsEmpty )
        {
            return;
        }

        var textColor = isFocused ? UITheme.TextActive : UITheme.TextMuted;
        var pinIndex = pins?.IndexOf(stack.Item!) ?? -1;
        if ( pinIndex >= 0 )
        {
            spriteBatch.DrawString(smallFont, QuickPinMenu.PinNumbers[pinIndex], new Vector2(bounds.X + SlotPaddingPx, bounds.Y + SlotPaddingPx - 2), textColor);
        }

        // Tampilkan nama singkat item di tengah slot agar item (termasuk jumlah 1) langsung terlihat jelas.
        DrawSlotItemLabel(spriteBatch, smallFont, bounds, stack.Item!.Name, textColor);

        if ( stack.Count > 1 )
        {
            _textBuffer.Clear();
            _textBuffer.Append('x').Append(stack.Count);
            var countSize = smallFont.MeasureString(_textBuffer);
            spriteBatch.DrawString(
                smallFont,
                _textBuffer,
                new Vector2(MathF.Round(bounds.Right - SlotPaddingPx - countSize.X), MathF.Round(bounds.Bottom - SlotPaddingPx - smallFont.LineSpacing)),
                textColor
            );
        }
    }

    private void DrawSlotItemLabel(SpriteBatch spriteBatch, SpriteFont smallFont, Rectangle bounds, string itemName, Color textColor)
    {
        var maxWidth = bounds.Width - ( SlotPaddingPx * 2 );
        _textBuffer.Clear();
        _textBuffer.Append(itemName);
        while ( _textBuffer.Length > 1 && smallFont.MeasureString(_textBuffer).X > maxWidth )
        {
            _textBuffer.Length--;
        }

        var labelSize = smallFont.MeasureString(_textBuffer);
        var labelX = MathF.Round(bounds.X + ( ( bounds.Width - labelSize.X ) * 0.5f ));
        var labelY = MathF.Round(bounds.Y + ( ( bounds.Height - smallFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(smallFont, _textBuffer, new Vector2(labelX, labelY), textColor);
    }

    private static void DrawOutline(SpriteBatch spriteBatch, Texture2D pixelTexture, Rectangle bounds, Color color)
    {
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Y, bounds.Width, 1), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Bottom - 1, bounds.Width, 1), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.X, bounds.Y, 1, bounds.Height), color);
        spriteBatch.Draw(pixelTexture, new Rectangle(bounds.Right - 1, bounds.Y, 1, bounds.Height), color);
    }

    // Satu baris resep: nama di kiri, READY/MISSING di kanan sesuai bahan yang terjangkau sekarang.
    private static void DrawRecipeRow(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, RectI rect, Recipe recipe, SimulationWorld world, bool isFocused)
    {
        var bounds = new Rectangle(rect.X, rect.Y, rect.Width, rect.Height);
        spriteBatch.Draw(pixelTexture, bounds, Color.White * ( isFocused ? 0.14f : 0.04f ));
        if ( isFocused )
        {
            DrawOutline(spriteBatch, pixelTexture, bounds, Color.White * 0.75f);
        }

        var canCraft = CraftingRules.CanCraft(recipe, world.CraftSources);
        var nameTop = MathF.Round(bounds.Y + ( ( bounds.Height - uiFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(uiFont, recipe.Name, new Vector2(bounds.X + 14, nameTop), isFocused ? UITheme.TextActive : UITheme.TextMuted);

        var status = canCraft ? ReadyText : MissingText;
        var statusWidth = smallFont.MeasureString(status).X;
        var statusTop = MathF.Round(bounds.Y + ( ( bounds.Height - smallFont.LineSpacing ) * 0.5f ));
        spriteBatch.DrawString(smallFont, status, new Vector2(MathF.Round(bounds.Right - 14 - statusWidth), statusTop), canCraft ? UITheme.TextActive : UITheme.TextMuted);
    }

    /**
     * Kartu tooltip item yang difokus (mouse, keyboard, atau gamepad), diletakkan di LUAR panel (kanan panel kiri /
     * kiri panel kanan) sejajar baris slotnya, jadi tidak pernah menutupi slot lain. Slot kosong tidak punya tooltip.
     */
    private void DrawItemTooltip(SpriteBatch spriteBatch, Texture2D pixelTexture, SpriteFont uiFont, SpriteFont smallFont, Viewport viewport, SimulationWorld world)
    {
        var stack = FocusedStack(world);
        if ( stack.IsEmpty || _radial.IsOpen || _isDragging )
        {
            return;
        }

        BuildItemCard(stack, world.Survival.Pins);
        var size = _card.Measure(uiFont, smallFont, TooltipMinWidthPx);
        var isLeft = State.Panel == InventoryPanel.Left;
        var anchor = isLeft ? _leftRects[State.LeftIndex] : _rightRects[State.RightIndex];
        var boxX = isLeft ? _leftPanel.Right + TooltipGapPx : _rightPanel.X - TooltipGapPx - size.X;
        var boxY = Math.Clamp(anchor.Y - UIDetailCard.PaddingPx, TooltipEdgePx, Math.Max(TooltipEdgePx, viewport.Height - TooltipEdgePx - size.Y));
        _card.Draw(spriteBatch, pixelTexture, uiFont, smallFont, new Rectangle(boxX, boxY, size.X, size.Y));
    }

    // Isi kartu item: nama, kategori + berat tumpukan, efek (+15 FOOD), lama pakai, isi tumpukan, nomor pin.
    private void BuildItemCard(ItemStack stack, ItemPins pins)
    {
        var item = stack.Item!;
        _card.Clear();
        _card.AddTitle().Append(item.Name);
        _card.AddSubtitle().Append(CategoryLabels[( int )item.Category]);
        _card.RightOfLast().Append(CultureInfo.InvariantCulture, $"{item.Weight * stack.Count:0.##} KG");
        _card.AddDivider();
        AppendEffectRow("FOOD", item.Hunger);
        AppendEffectRow("WATER", item.Thirst);
        AppendEffectRow("HEALTH", item.Health);
        if ( item.IsUsable )
        {
            _card.AddRow("USE TIME", UITheme.TextActive).Append(CultureInfo.InvariantCulture, $"{item.UseSeconds:0.#}S");
        }

        _card.AddRow("STACK", UITheme.TextActive).Append(stack.Count).Append(" / ").Append(item.MaxStack);
        var pinIndex = pins.IndexOf(item);
        if ( pinIndex >= 0 )
        {
            _card.AddFooter(UITheme.TextMuted).Append("PINNED TO ").Append(QuickPinMenu.PinNumbers[pinIndex]);
        }
    }

    // Baris efek seperti "FOOD  +15" (dilewati jika nilainya 0).
    private void AppendEffectRow(string label, float amount)
    {
        if ( amount != 0f )
        {
            _card.AddRow(label, UITheme.TextActive).Append(amount > 0f ? "+" : string.Empty).Append(( int )MathF.Round(amount));
        }
    }

    // Isi kartu resep: waktu, bahan (TERSEDIA/BUTUH, putih jika cukup), alat, hasil, lalu status siap/kurang.
    private void BuildRecipeCard(Recipe recipe, SimulationWorld world)
    {
        var sources = world.CraftSources;
        _card.Clear();
        _card.AddTitle().Append(recipe.Name);
        _card.AddSubtitle().Append("RECIPE");
        _card.RightOfLast().Append(CultureInfo.InvariantCulture, $"{recipe.CraftSeconds:0.#}S");
        _card.AddDivider();
        _card.AddSection().Append("INGREDIENTS");
        foreach ( var ingredient in recipe.Ingredients )
        {
            var available = CraftingRules.CountAvailable(sources, ingredient.Item);
            _card.AddRow(ingredient.Item.Name, available >= ingredient.Count ? UITheme.TextActive : UITheme.TextMuted)
                .Append(Math.Min(available, ingredient.Count)).Append(" / ").Append(ingredient.Count);
        }

        if ( recipe.Tools.Length > 0 )
        {
            _card.AddSection().Append("TOOLS");
            foreach ( var tool in recipe.Tools )
            {
                var hasTool = CraftingRules.CountAvailable(sources, tool) > 0;
                _card.AddRow(tool.Name, hasTool ? UITheme.TextActive : UITheme.TextMuted).Append(hasTool ? "OK" : MissingText);
            }
        }

        _card.AddSection().Append("RESULT");
        _card.AddRow(recipe.Result.Name, UITheme.TextActive).Append('x').Append(recipe.ResultCount);
        _card.AddDivider();
        var canCraft = CraftingRules.CanCraft(recipe, sources);
        _card.AddFooter(canCraft ? UITheme.TextActive : UITheme.TextMuted).Append(canCraft ? "READY TO CRAFT" : "MISSING INGREDIENTS");
    }

    // Nama tombol ganti tab sesuai perangkat (hanya "berikutnya", karena LB dipakai menu radial).
    private static string NextTabKey(InputDeviceKind device) => device switch
    {
        InputDeviceKind.Xbox => "RB",
        InputDeviceKind.PlayStation => "R1",
        _ => "E"
    };
}
