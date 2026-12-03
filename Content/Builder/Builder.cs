/**
 * Titik masuk (entry point) untuk project Content Builder.
 * Proyek ini sengaja dipisah dari proyek game utama agar proses pengolahan aset yang berat
 * dilakukan sekali saat waktu kompilasi (build time), bukan saat game dibuka oleh pemain.
 * Saat dijalankan, program ini memproses semua aset mentah (.spritefont, .fx, .jpg, dll.)
 * lalu mengubahnya menjadi file biner .xnb yang siap dipakai kartu grafis:
 * - Font diubah menjadi gambar kumpulan huruf.
 * - Shader HLSL dikompilasi oleh DXC menjadi format SPIR-V untuk Vulkan.
 *
 * Dengan cara ini, saat game berjalan kita cukup memanggil Content.Load<T>("Nama") tanpa
 * perlu proses pembacaan file yang berat. Info lengkap ada di dokumentasi MonoGame:
 * https://docs.monogame.net/articles/getting_started/content_pipeline/content_builder_project.html
 */

// TextureImporter (membaca .jpg/.png) dan TextureProcessor (mipmap, format) untuk aturan tekstur tanah.
using Microsoft.Xna.Framework.Content.Pipeline;
using Microsoft.Xna.Framework.Content.Pipeline.Processors;
// Namespace ini berisi ContentBuilder, ContentCollection, WildcardRule, dan ContentBuilderParams.
using MonoGame.Framework.Content.Pipeline.Builder;


/**
 * Jika perlu mencari bug pada proses build aset, hapus tanda komentar di baris bawah ini,
 * lalu jalankan build agar debugger bisa menempel ke proses ini.
 */
//System.Diagnostics.Debugger.Launch();


/**
 * Memakai gaya top-level statements: kode di bawah ini otomatis menjadi isi Main().
 * Di sini kita membuat objek Builder yang aturannya didefinisikan di bagian bawah file.
 */
var builder = new Builder();

/**
 * Program ini biasanya dipanggil otomatis saat kita mem-build game (lihat Content/BuildContent.targets)
 * dengan membawa argumen dari baris perintah.
 */
if ( args.Length > 0 )
{
    // Argumen berisi mode build, folder asal, folder hasil, target platform, dan lainnya.
    builder.Run(args);
}
else
{
    /**
     * Jika dijalankan tanpa argumen, kita bisa mengatur ContentBuilderParams secara manual,
     * atau memakai Mode.None seperti di bawah ini untuk sekadar menampilkan pesan bantuan.
     */
    builder.Run(new ContentBuilderParams { Mode = ContentBuilderMode.None });
}

/**
 * Kode keluar program: -1 jika ada aset yang gagal diproses, 0 jika semua berhasil.
 * Sistem build (dotnet build) membaca angka ini agar build game ikut berhenti jika aset bermasalah.
 */
return builder.FailedToBuild > 0 ? -1 : 0;


/**
 * Pengaturan build aset game. Kelas ini mewarisi ContentBuilder milik MonoGame,
 * dan tugas kita cukup menentukan aset mana saja yang perlu diproses.
 */
public class Builder : ContentBuilder
{
    /**
     * Mendaftarkan aturan aset yang akan diproses (lokasi file dihitung relatif dari folder Content/Assets).
     * Mengembalikan daftar aturan agar ContentBuilder tahu cara memproses tiap jenis file.
     */
    public override IContentCollection GetContentCollection()
    {
        var content = new ContentCollection();

        /**
         * Secara bawaan tidak ada aset yang otomatis diimpor; kita harus mendaftarkannya di sini.
         * Panduan lengkap: https://docs.monogame.net/articles/getting_started/content_pipeline/content_builder_project.html?#creating-your-contentcollection
         *
         * Contoh aturan yang bisa dipakai:
         * - Impor semua file di Assets memakai pengaturan bawaan: content.Include<WildcardRule>("*");
         * - Salin file apa adanya tanpa diproses: content.IncludeCopy<WildcardRule>("*.json");
         * - Kecualikan file tertentu: content.Exclude<WildcardRule>("Font/*.txt");
         * - Proses satu file khusus dengan pengaturan tambahan (misalnya skala model).
         */

        /**
         * Memproses file .spritefont memakai FreeType (berjalan di Linux, Windows, dan macOS).
         * File .spritefont berisi daftar huruf dan ukurannya, lalu diubah menjadi gambar kumpulan huruf
         * di dalam file .xnb. Huruf yang tidak didaftarkan di dalamnya tidak akan bisa digambar.
         */
        content.Include<WildcardRule>("Fonts/*.spritefont");

        /**
         * Mengubah file gambar (.jpg dan .png) menjadi .xnb agar saat game berjalan
         * gambar bisa langsung dikirim ke memori kartu grafis tanpa perlu diuraikan lagi.
         */
        content.Include<WildcardRule>("Textures/**/*.jpg");
        content.Include<WildcardRule>("Textures/**/*.png");

        /**
         * Tekstur tanah butuh mipmap (versi kecil bertingkat dari gambar): tanah dilihat miring dan jauh dari kamera
         * isometrik dan diulang tiap beberapa meter, jadi tanpa mipmap teksturnya berkilau/berbintik saat kamera bergerak.
         * Aturan ini ditulis setelah aturan umum di atas karena ContentCollection memakai aturan TERAKHIR yang cocok.
         */
        var terrainTextureProcessor = new TextureProcessor
        {
            GenerateMipmaps = true,
        };
        content.Include<WildcardRule>("Textures/Terrain/*.jpg", new TextureImporter(), terrainTextureProcessor);

        /**
         * Mengompilasi shader HLSL memakai DXC (Shader Model 6.0) untuk Vulkan dan DirectX.
         * Untuk Vulkan, DXC mengubah kode HLSL menjadi SPIR-V yang nanti dimuat sebagai Effect.
         */
        content.Include<WildcardRule>("Shaders/*.fx");

        /**
         * Menyalin file model 3D (.glb) apa adanya tanpa diubah karena game membacanya sendiri.
         * Tanda "**" artinya mencari di semua subfolder di dalam Models.
         */
        content.IncludeCopy<WildcardRule>("Models/**/*.glb");

        /**
         * Menyalin file peta (.json) apa adanya; game membacanya sendiri lewat MapDefinition.Parse di Pralaya.Core.
         * Pola dua bintang di WildcardRule butuh minimal satu subfolder, jadi "Maps/*.json" ditulis terpisah untuk Maps/test_map.json.
         */
        content.IncludeCopy<WildcardRule>("Maps/*.json");
        content.IncludeCopy<WildcardRule>("Maps/**/*.json");

        return content;
    }
}
