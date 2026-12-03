using Pralaya.Core.Survival;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

// Tab layar inventory, berganti dengan RB / R1 / E (seperti tab Settings).
public enum InventoryTab : byte
{
    Inventory = 0,
    Crafting = 1
}

// Bagian yang difokus di tab INVENTORY: grid kiri, grid kanan, atau pemilih sumber di judul kanan.
public enum InventoryPanel : byte
{
    Left = 0,
    Right = 1,
    SourceHeader = 2
}

/**
 * Kondisi fokus layar inventory (tanpa gambar/GPU) supaya navigasi D-pad, keyboard, dan mouse bisa diuji.
 * Kenapa dipisah: dipisah dari `PlayerSurvival` (data barang) dan `InventoryScreen` (renderer MonoGame) agar aturan perpindahan kursor antar grid dan tab murni di Core.
 * Konteks: dipegang oleh `InventoryScreen` di Engine; diperbarui dari input D-Pad/Arrow/Mouse, memanggil `Clamp` saat jarak peti/isi berubah, dan dibaca untuk menggambar highlight slot.
 * Tab INVENTORY: dua grid 5 kolom. Kanan dari kolom terakhir grid kiri pindah ke grid kanan di baris yang sama (dan sebaliknya).
 * Atas dari baris pertama grid kanan memfokus pemilih sumber (GROUND / peti); di situ kiri/kanan mengganti sumber,
 * jadi tidak perlu tombol khusus (LB dipakai menu radial, RB dipakai ganti tab).
 * Tab CRAFTING: daftar resep satu kolom (RecipeIndex).
 * Contoh: saat `Panel == Left` dan `LeftIndex == 4` (ujung kanan baris 0), `Move(1, 0, rightCount: 12, sourceCount: 2)` memindahkan fokus ke `Panel = Right`, `RightIndex = 0`.
 */
public sealed class InventoryMenuState
{
    public const int Columns = 5;
    public const int LeftCount = PlayerSurvival.InventorySlots;
    private const int LeftRows = ( LeftCount + Columns - 1 ) / Columns;

    public InventoryTab Tab { get; private set; }
    public InventoryPanel Panel { get; private set; }
    // Slot terpilih di grid kiri dan grid kanan.
    public int LeftIndex { get; private set; }
    public int RightIndex { get; private set; }
    // Sumber grid kanan yang aktif (0 = GROUND, 1.. = wadah di dekat pemain).
    public int SourceIndex { get; private set; }
    // Resep terpilih di tab CRAFTING.
    public int RecipeIndex { get; private set; }

    // Kembali ke tab INVENTORY, slot pertama, dan sumber pertama (saat layar dibuka).
    public void Reset()
    {
        Tab = InventoryTab.Inventory;
        Panel = InventoryPanel.Left;
        LeftIndex = 0;
        RightIndex = 0;
        SourceIndex = 0;
        RecipeIndex = 0;
    }

    // Hanya ada dua tab, jadi "tab berikutnya" cukup bergantian.
    public void NextTab() => Tab = Tab == InventoryTab.Inventory ? InventoryTab.Crafting : InventoryTab.Inventory;

    public void SetTab(InventoryTab tab) => Tab = tab;

    // Ganti sumber kanan secara berputar; pilihan kanan kembali ke awal.
    public void MoveSource(int delta, int sourceCount)
    {
        if ( sourceCount <= 0 )
        {
            return;
        }

        SetSource(( ( SourceIndex + delta ) % sourceCount + sourceCount ) % sourceCount, sourceCount);
    }

    public void SetSource(int sourceIndex, int sourceCount)
    {
        if ( ( uint )sourceIndex >= ( uint )sourceCount || sourceIndex == SourceIndex )
        {
            return;
        }

        SourceIndex = sourceIndex;
        RightIndex = 0;
    }

    // Menjaga pilihan tetap sah saat jumlah sumber, isi kanan, atau resep berubah (mis. pemain berjalan menjauh dari peti).
    public void Clamp(int sourceCount, int rightCount, int recipeCount)
    {
        SourceIndex = Math.Clamp(SourceIndex, 0, Math.Max(0, sourceCount - 1));
        RightIndex = Math.Clamp(RightIndex, 0, Math.Max(0, rightCount - 1));
        RecipeIndex = Math.Clamp(RecipeIndex, 0, Math.Max(0, recipeCount - 1));
        if ( rightCount == 0 && Panel == InventoryPanel.Right )
        {
            Panel = InventoryPanel.Left;
        }
    }

    // Fokus langsung ke slot tertentu (mouse diarahkan ke sana).
    public void Focus(InventoryPanel panel, int index)
    {
        Panel = panel;
        if ( panel == InventoryPanel.Left )
        {
            LeftIndex = Math.Clamp(index, 0, LeftCount - 1);
        }
        else if ( panel == InventoryPanel.Right )
        {
            RightIndex = Math.Max(0, index);
        }
    }

    public void FocusRecipe(int index, int recipeCount) => RecipeIndex = Math.Clamp(index, 0, Math.Max(0, recipeCount - 1));

    // Naik/turun di daftar resep, berhenti di ujung.
    public void MoveRecipe(int deltaY, int recipeCount) => FocusRecipe(RecipeIndex + deltaY, recipeCount);

    /**
     * Memindah fokus deltaX kolom dan deltaY baris di tab INVENTORY. rightCount = jumlah slot grid kanan,
     * sourceCount = jumlah sumber (dipakai saat fokus di pemilih sumber).
     */
    public void Move(int deltaX, int deltaY, int rightCount, int sourceCount)
    {
        if ( Panel == InventoryPanel.Left )
        {
            MoveLeftPanel(deltaX, deltaY, rightCount);
        }
        else if ( Panel == InventoryPanel.Right )
        {
            MoveRightPanel(deltaX, deltaY, rightCount);
        }
        else
        {
            MoveSourceHeader(deltaX, deltaY, rightCount, sourceCount);
        }
    }

    private void MoveLeftPanel(int deltaX, int deltaY, int rightCount)
    {
        var column = LeftIndex % Columns;
        var row = Math.Clamp(( LeftIndex / Columns ) + deltaY, 0, LeftRows - 1);
        var newColumn = column + deltaX;
        if ( newColumn >= Columns && rightCount > 0 )
        {
            Panel = InventoryPanel.Right;
            RightIndex = Math.Min(row * Columns, rightCount - 1);
            return;
        }

        LeftIndex = Math.Min(( row * Columns ) + Math.Clamp(newColumn, 0, Columns - 1), LeftCount - 1);
    }

    private void MoveRightPanel(int deltaX, int deltaY, int rightCount)
    {
        var column = RightIndex % Columns;
        var row = RightIndex / Columns;
        if ( column + deltaX < 0 || rightCount == 0 )
        {
            Panel = InventoryPanel.Left;
            LeftIndex = ( Math.Min(row, LeftRows - 1) * Columns ) + ( Columns - 1 );
            return;
        }

        if ( row == 0 && deltaY < 0 )
        {
            Panel = InventoryPanel.SourceHeader;
            return;
        }

        // Geser kolom lalu baris; langkah yang keluar dari isi grid diabaikan.
        var next = RightIndex;
        if ( column + deltaX < Columns && next + deltaX < rightCount )
        {
            next += deltaX;
        }

        var nextRow = next + ( deltaY * Columns );
        if ( nextRow >= 0 && nextRow < rightCount )
        {
            next = nextRow;
        }

        RightIndex = next;
    }

    private void MoveSourceHeader(int deltaX, int deltaY, int rightCount, int sourceCount)
    {
        if ( deltaX != 0 )
        {
            MoveSource(deltaX, sourceCount);
        }

        if ( deltaY > 0 && rightCount > 0 )
        {
            Panel = InventoryPanel.Right;
            RightIndex = 0;
        }
    }
}
