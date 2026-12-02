// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// Pilihan di menu jeda (Pause). Nilainya sama dengan indeks di <see cref="PauseMenuState.Labels"/>
/// supaya indeks terpilih bisa langsung di-cast ke enum.
/// </summary>
public enum PauseMenuOption : byte
{
    // Indeks 0 = "RESUME": tutup menu, lanjutkan simulasi.
    Resume = 0,
    // Indeks 1 = "OPTIONS": buka pengaturan.
    Options = 1,
    // Indeks 2 = "QUIT TO DESKTOP": keluar dari game.
    QuitToDesktop = 2
}

/// <summary>
/// State menu jeda tanpa ketergantungan platform. Simulasi berhenti bersih saat IsVisible bernilai true.
/// </summary>
/// <remarks>
/// Game loop membaca <see cref="IsVisible"/> lalu meneruskannya sebagai <c>isPaused</c> ke
/// <c>SimulationWorld.Update</c>. Jadi simulasi tidak perlu tahu apa-apa soal menu atau input,
/// cukup satu boolean. Rendering menu (PauseMenuScreen) ada di layer Engine.
/// </remarks>
public sealed class PauseMenuState
{
    /// <summary>
    /// Teks setiap pilihan, urutannya harus cocok dengan <see cref="PauseMenuOption"/>.
    /// <c>static readonly</c> agar string dibuat sekali dan Draw() tidak mengalokasi setiap frame.
    /// </summary>
    public static readonly string[] Labels =
    [
        // Indeks 0 -> PauseMenuOption.Resume
        "RESUME",
        // Indeks 1 -> PauseMenuOption.Options
        "OPTIONS",
        // Indeks 2 -> PauseMenuOption.QuitToDesktop
        "QUIT TO DESKTOP"
    ];

    /// <summary>True saat menu jeda tampil; sekaligus menjadi sinyal "pause" untuk simulasi.</summary>
    public bool IsVisible { get; set; }
    /// <summary>Indeks pilihan yang di-highlight; hanya bisa diubah lewat method kelas ini agar selalu valid.</summary>
    public int SelectedIndex { get; private set; }
    /// <summary>Jumlah pilihan menu, diambil langsung dari panjang <see cref="Labels"/>.</summary>
    public int ItemCount => Labels.Length;

    /// <summary>Membuka/menutup menu jeda (mis. saat tombol Esc atau Start ditekan).</summary>
    public void Toggle()
    {
        // Balik nilai boolean: true jadi false, false jadi true.
        IsVisible = !IsVisible;
        // Setiap kali menu dibuka, highlight mulai dari "RESUME" agar pemain bisa langsung lanjut.
        if ( IsVisible )
        {
            SelectedIndex = 0;
        }
    }

    /// <summary>Menggeser pilihan dengan wrap-around (bawah ke atas, atas ke bawah).</summary>
    /// <param name="delta">+1 turun, -1 naik.</param>
    public void MoveSelection(int delta)
    {
        // Guard: cegah pembagian dengan nol pada % jika daftar kosong.
        if ( ItemCount <= 0 )
        {
            return;
        }

        // Modulo membuat indeks berputar: (2 + 1) % 3 = 0.
        SelectedIndex = ( SelectedIndex + delta ) % ItemCount;
        // % di C# bisa negatif: (0 - 1) % 3 = -1. Tambah ItemCount agar menjadi 2 (item terakhir).
        if ( SelectedIndex < 0 )
        {
            SelectedIndex += ItemCount;
        }
    }

    /// <summary>Memilih item langsung (mis. mouse hover). Indeks di luar rentang diabaikan.</summary>
    /// <param name="itemIndex">Indeks item tujuan.</param>
    public void SetSelection(int itemIndex)
    {
        // Trik cast (uint): angka negatif berubah jadi angka unsigned sangat besar,
        // jadi satu perbandingan ini sama dengan "itemIndex >= 0 && itemIndex < ItemCount".
        if ( ( uint )itemIndex < ( uint )ItemCount )
        {
            SelectedIndex = itemIndex;
        }
    }

    /// <summary>Pilihan aktif sebagai enum; cast aman karena nilai enum = indeks <see cref="Labels"/>.</summary>
    public PauseMenuOption CurrentOption => ( PauseMenuOption )SelectedIndex;
}
