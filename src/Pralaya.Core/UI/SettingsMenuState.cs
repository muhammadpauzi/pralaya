using Pralaya.Core.Settings;

// Semua tipe di file ini masuk ke namespace Pralaya.Core.UI.
namespace Pralaya.Core.UI;

/**
 * Tab (kategori) di layar Settings. Nilai angkanya sama dengan urutan teks di SettingsMenuState.Labels
 * supaya nomor tab yang dipilih bisa langsung diubah menjadi nilai enum ini.
 * Penulisan ": byte" membuat ukurannya hemat (1 byte saja).
 */
public enum SettingsTab : byte
{
    // Urutan 0 = "GRAPHICS": mode layar, resolusi, VSync, batas FPS.
    Graphics = 0,
    // Urutan 1 = "AUDIO": volume utama, musik, dan efek suara.
    Audio = 1,
    // Urutan 2 = "CONTROLS": kepekaan zoom, area mati stik, dan daftar tombol.
    Controls = 2
}

/**
 * Penyimpan kondisi layar Settings (tanpa urusan gambar/GPU): tab yang aktif dan baris yang disorot di tab itu.
 * Kenapa dipisah: memisahkan state navigasi (tab & kursor baris) dari `SettingsCatalog` (daftar/aturan nilai) dan `SettingsScreen` (renderer MonoGame)
 * agar logika navigasi bisa diuji tanpa membuka jendela game.
 * Konteks: dipegang oleh `SettingsScreen` di Engine; diperbarui oleh `MoveTab`/`SetTab` (Q/E/LB/RB/klik) dan `MoveRow`/`SetRow` (W/S/Arrow/D-Pad/hover).
 * Dideklarasikan `sealed` karena state navigasi ini tidak dirancang untuk diwariskan.
 * Contoh: pada tab `Graphics`, baris indeks `0` adalah Header `"DISPLAY"` (tidak bisa dipilih), sehingga constructor otomatis memulai `SelectedRowIndex` di `1` (`"WINDOW MODE"`).
 */
public sealed class SettingsMenuState
{
    /**
     * Teks setiap tab, urutannya harus cocok dengan SettingsTab.
     * Dibuat sekali saja agar saat layar digambar tiap frame, game tidak memesan memori baru.
     */
    public static readonly string[] Labels = ["GRAPHICS", "AUDIO", "CONTROLS"];

    // Constructor langsung memilih baris pertama yang bisa dipilih agar sorotan tidak pernah berhenti di baris Header (indeks 0).
    public SettingsMenuState()
    {
        SelectedRowIndex = FirstSelectableRow(CurrentRows);
    }

    // Nomor urutan tab yang sedang aktif; "private set" agar nilainya tidak bisa keluar dari batas daftar.
    public int SelectedIndex { get; private set; }

    // Tab aktif dalam bentuk enum; aman karena nomor urutannya sama dengan Labels.
    public SettingsTab CurrentTab => ( SettingsTab )SelectedIndex;

    // Daftar baris milik tab aktif.
    public SettingsRow[] CurrentRows => SettingsCatalog.RowsFor(CurrentTab);

    // Nomor baris yang sedang disorot di tab aktif (selalu baris yang bisa dipilih, bukan Header).
    public int SelectedRowIndex { get; private set; }

    // Baris yang sedang disorot.
    public SettingsRow CurrentRow => CurrentRows[SelectedRowIndex];

    /**
     * Menggeser tab ke kiri (-1) atau kanan (+1) secara berputar. Di C#, sisa bagi angka negatif tetap negatif,
     * jadi Labels.Length ditambahkan sebelum % agar hasilnya selalu 0..2. Sorotan baris kembali ke baris pertama.
     */
    public void MoveTab(int delta) => SetTab(( SelectedIndex + delta + Labels.Length ) % Labels.Length);

    /**
     * Memilih tab langsung berdasarkan nomor urutan (misalnya saat diklik mouse). Nomor di luar daftar diabaikan:
     * mengubah int ke uint membuat angka negatif menjadi sangat besar, jadi satu perbandingan mencakup dua batas.
     */
    public void SetTab(int tabIndex)
    {
        if ( ( uint )tabIndex >= ( uint )Labels.Length || tabIndex == SelectedIndex )
        {
            return;
        }

        SelectedIndex = tabIndex;
        SelectedRowIndex = FirstSelectableRow(CurrentRows);
    }

    /**
     * Memindah sorotan baris naik (-1) atau turun (+1), melewati baris Header, dan berputar dari ujung ke ujung.
     * Paling banyak mencoba sebanyak jumlah baris agar tidak berputar selamanya jika tidak ada baris yang bisa dipilih.
     */
    public void MoveRow(int delta)
    {
        var rows = CurrentRows;
        var rowIndex = SelectedRowIndex;
        for ( var attempt = 0; attempt < rows.Length; attempt++ )
        {
            rowIndex = ( rowIndex + delta + rows.Length ) % rows.Length;
            if ( rows[rowIndex].IsSelectable )
            {
                SelectedRowIndex = rowIndex;
                return;
            }
        }
    }

    // Menyorot baris tertentu (misalnya saat mouse diarahkan ke baris itu). Header dan nomor di luar daftar diabaikan.
    public void SetRow(int rowIndex)
    {
        var rows = CurrentRows;
        if ( ( uint )rowIndex < ( uint )rows.Length && rows[rowIndex].IsSelectable )
        {
            SelectedRowIndex = rowIndex;
        }
    }

    // Mengembalikan ke tab pertama dan baris pertama, misalnya saat layar Settings dibuka ulang.
    public void Reset()
    {
        SelectedIndex = 0;
        SelectedRowIndex = FirstSelectableRow(CurrentRows);
    }

    // Nomor baris pertama yang bukan Header (0 jika semua Header, yang seharusnya tidak pernah terjadi).
    private static int FirstSelectableRow(SettingsRow[] rows)
    {
        for ( var rowIndex = 0; rowIndex < rows.Length; rowIndex++ )
        {
            if ( rows[rowIndex].IsSelectable )
            {
                return rowIndex;
            }
        }

        return 0;
    }
}
