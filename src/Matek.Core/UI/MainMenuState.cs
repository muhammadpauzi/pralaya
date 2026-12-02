// File-scoped namespace: semua tipe di bawah masuk ke Matek.Core.UI.
namespace Matek.Core.UI;

/// <summary>
/// Pilihan di Main Menu. Nilai angkanya sengaja sama dengan indeks di <see cref="MainMenuState.Labels"/>,
/// sehingga indeks terpilih bisa langsung di-cast menjadi enum (lihat <see cref="MainMenuState.CurrentOption"/>).
/// </summary>
/// <remarks><c>: byte</c> = enum berukuran 1 byte, cukup untuk sedikit pilihan.</remarks>
public enum MainMenuOption : byte
{
    // Indeks 0 = "START NEW GAME".
    StartNewGame = 0,
    // Indeks 1 = "SETTINGS".
    Settings = 1,
    // Indeks 2 = "QUIT".
    Quit = 2
}

/// <summary>
/// State murni Main Menu (tanpa ketergantungan GPU) dengan 3 pilihan utama:
/// START NEW GAME, SETTINGS, dan QUIT.
/// </summary>
/// <remarks>
/// Pola "pisahkan state dari rendering": kelas ini hanya tahu indeks mana yang terpilih.
/// Kode MonoGame di layer Engine yang membaca input dan menggambar teks. Karena Core tidak
/// mereferensikan MonoGame/GPU, logika menu bisa di-unit-test cepat tanpa jendela atau GraphicsDevice.
/// <c>sealed</c> = tidak bisa diwarisi; menyatakan niat desain dan sedikit membantu optimasi JIT.
/// </remarks>
public sealed class MainMenuState
{
    /// <summary>
    /// Teks setiap pilihan, urutannya harus cocok dengan <see cref="MainMenuOption"/>.
    /// </summary>
    /// <remarks>
    /// <c>static readonly</c>: array dibuat sekali saat kelas pertama dipakai, lalu dibagi semua instance.
    /// Draw() cukup membaca string yang sudah ada, jadi tidak ada alokasi string baru setiap frame
    /// (alokasi per frame memicu Garbage Collector dan bisa menyebabkan stutter).
    /// Sintaks <c>[ ... ]</c> adalah collection expression (C# 12).
    /// </remarks>
    public static readonly string[] Labels =
    [
        // Indeks 0 -> MainMenuOption.StartNewGame
        "START NEW GAME",
        // Indeks 1 -> MainMenuOption.Settings
        "SETTINGS",
        // Indeks 2 -> MainMenuOption.Quit
        "QUIT"
    ];

    /// <summary>
    /// Indeks pilihan yang sedang di-highlight. <c>private set</c>: hanya kelas ini yang boleh mengubahnya,
    /// sehingga nilainya selalu valid (dijaga oleh <see cref="MoveSelection"/> dan <see cref="SetSelection"/>).
    /// </summary>
    public int SelectedIndex { get; private set; }
    /// <summary>Jumlah pilihan. Expression-bodied property (<c>=&gt;</c>) dihitung ulang tiap dibaca, tanpa field tambahan.</summary>
    public int ItemCount => Labels.Length;

    /// <summary>Pilihan aktif sebagai enum; cast aman karena indeks enum = indeks <see cref="Labels"/>.</summary>
    public MainMenuOption CurrentOption => (MainMenuOption)SelectedIndex;

    /// <summary>
    /// Menggeser pilihan naik/turun dengan wrap-around (dari item terakhir kembali ke item pertama dan sebaliknya).
    /// </summary>
    /// <param name="delta">+1 untuk turun, -1 untuk naik (nilai lain juga didukung).</param>
    public void MoveSelection(int delta)
    {
        // Guard: hindari pembagian dengan nol pada operator % jika menu kosong.
        if (ItemCount <= 0)
        {
            return;
        }

        // Wrap-around: jika lewat bawah kembali ke atas, jika lewat atas ke bawah.
        // Contoh dengan 3 item: (2 + 1) % 3 = 0, jadi dari "QUIT" turun ke "START NEW GAME".
        SelectedIndex = (SelectedIndex + delta) % ItemCount;
        // Di C#, % pada angka negatif hasilnya negatif: (0 - 1) % 3 = -1, bukan 2.
        // Maka tambahkan ItemCount agar -1 menjadi 2 (item terakhir).
        if (SelectedIndex < 0)
        {
            SelectedIndex += ItemCount;
        }
    }

    /// <summary>
    /// Memilih item secara langsung (mis. saat mouse hover). Indeks di luar rentang diabaikan.
    /// </summary>
    /// <param name="itemIndex">Indeks item yang ingin dipilih.</param>
    public void SetSelection(int itemIndex)
    {
        // Trik cast (uint): angka negatif seperti -1 menjadi sangat besar (4294967295),
        // sehingga satu perbandingan sekaligus mengecek "itemIndex >= 0 && itemIndex < ItemCount".
        // Ini pola yang juga dipakai .NET runtime untuk bounds check yang efisien.
        if ((uint)itemIndex < (uint)ItemCount)
        {
            SelectedIndex = itemIndex;
        }
    }

    /// <summary>Mengembalikan highlight ke pilihan pertama, mis. saat kembali ke Main Menu.</summary>
    public void Reset() => SelectedIndex = 0;
}
