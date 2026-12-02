namespace Matek.Core.Entities;

/// <summary>
/// Kustomisasi tampilan gaya "Racing Game Livery": tekstur livery 256x256 atau 512x512 ditukar
/// di atas 2 base mesh (Male/Female), lalu prop .glb kaku "dibaut" ke socket tulang
/// (Head, Chest, Socket_Hand_L/R).
/// </summary>
/// <remarks>
/// Kenapa livery + bolt-on? Daripada membuat mesh baru untuk tiap pakaian, cukup ganti tekstur
/// (murah) dan tempel benda kaku dengan perkalian matriks ke transform tulang. Satu set animasi
/// tetap berlaku untuk semua variasi.
/// <para>
/// Ini <c>struct</c> (value type): disalin utuh saat di-assign, tidak dialokasikan terpisah di heap.
/// Isinya hanya ID string (kunci aset), bukan tekstur/mesh asli, sehingga Matek.Core tetap
/// bebas dependensi MonoGame; renderer di Matek.Engine yang menerjemahkan ID ke aset GPU.
/// </para>
/// </remarks>
public struct CharacterAppearance
{
    // Base mesh yang dipakai; juga menentukan skala tinggi kerangka.
    public BaseBodyType BodyType;
    // ID tekstur livery (seragam/luka/darah) yang dibungkus ke base mesh.
    public string LiveryTextureId;
    // ID prop yang menempel ke tulang. Tipe "string?" (nullable reference type) berarti
    // boleh null = slot kosong, dan compiler akan memperingatkan bila kita lupa cek null.
    // Prop di tulang Head (topi/helm).
    public string? HeadAttachmentId;
    // Prop di tulang Chest (tas/rompi).
    public string? ChestAttachmentId;
    // Prop di Socket_Hand_R (senjata tangan kanan).
    public string? RightHandAttachmentId;
    // Prop di Socket_Hand_L (tangan kiri).
    public string? LeftHandAttachmentId;

    /// <summary>
    /// Preset tampilan penyintas (pemain) bawaan.
    /// </summary>
    /// <param name="bodyType">Tipe tubuh; default Male (optional parameter).</param>
    /// <returns>Appearance lengkap dengan beanie, ransel, dan linggis.</returns>
    /// <remarks>
    /// Memakai expression-bodied member (<c>=&gt;</c>) dan target-typed <c>new()</c> dengan
    /// object initializer: tipe <c>CharacterAppearance</c> disimpulkan dari tipe return.
    /// </remarks>
    public static CharacterAppearance DefaultSurvivor(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        // Operator ternary memilih livery sesuai jenis kelamin base mesh.
        LiveryTextureId = bodyType == BaseBodyType.Male ? "livery_survivor_male_01" : "livery_survivor_female_01",
        HeadAttachmentId = "gear_beanie",
        ChestAttachmentId = "gear_backpack",
        RightHandAttachmentId = "weapon_crowbar",
        // Ditulis eksplisit null agar jelas tangan kiri memang kosong.
        LeftHandAttachmentId = null
    };

    /// <summary>
    /// Preset tampilan zombie: hanya livery berdarah, tanpa prop.
    /// </summary>
    /// <param name="bodyType">Tipe tubuh; default Male.</param>
    /// <returns>Appearance zombie; semua slot attachment bernilai default (null).</returns>
    public static CharacterAppearance DefaultZombie(BaseBodyType bodyType = BaseBodyType.Male) => new()
    {
        BodyType = bodyType,
        // Field yang tidak di-set di initializer otomatis bernilai default (null untuk string).
        LiveryTextureId = "livery_zombie_bloodied_01"
    };
}
