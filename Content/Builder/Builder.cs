/// <summary>
/// Entry point untuk project Content Builder.
/// Saat dijalankan, program ini mem-build semua aset sesuai aturan di content collection.
/// </summary>
/// <remarks>
/// Untuk detail tentang Content Builder, lihat dokumentasi MonoGame:
///
///    https://docs.monogame.net/articles/getting_started/content_pipeline/content_builder_project.html
///
/// Konsep content pipeline MonoGame: aset mentah (.spritefont, .fx, .jpg) diproses SEBELUM game jalan
/// menjadi file biner .xnb yang siap dipakai GPU (font sudah dirasterisasi jadi tekstur, shader HLSL
/// sudah dikompilasi DXC ke SPIR-V untuk Vulkan). Saat runtime, game cukup memanggil
/// Content.Load&lt;T&gt;("Nama") tanpa parsing berat. Di MonoGame 3.8.6 builder ini berupa
/// program C# biasa (alternatif modern dari file .mgcb dan aplikasi MGCB Editor).
/// </remarks>

// Namespace berisi ContentBuilder, ContentCollection, WildcardRule, dan ContentBuilderParams.
using MonoGame.Framework.Content.Pipeline.Builder;


// Jika perlu men-debug proses build konten, aktifkan baris di bawah,
// build game-nya, lalu attach debugger saat diminta.
//System.Diagnostics.Debugger.Launch();


// Top-level statements: kode di bawah ini adalah isi Main() yang dibuat otomatis oleh compiler.
// Buat instance builder kita (kelas Builder di bawah file ini).
var builder = new Builder();

// Kita bergantung pada argumen build dari command line, yang biasanya
// dikirim oleh perintah build project game (lihat Content/BuildContent.targets).
if ( args.Length > 0 )
{
    // Argumen berisi mode build, folder sumber, folder output, platform, dll.
    builder.Run(args);
}
else
{
    // CATATAN: Anda bisa membuat ContentBuilderParams sendiri,
    // mengonfigurasinya, lalu meneruskannya ke Run jika tidak ingin
    // bergantung pada pemanggil untuk mengirim argumen yang benar.

    // Memanggil ini hanya akan menampilkan pesan bantuan (Mode None = tidak mem-build apa pun).
    builder.Run(new ContentBuilderParams { Mode = ContentBuilderMode.None });
}

// Exit code: -1 jika ada aset gagal di-build, 0 jika sukses.
// MSBuild/dotnet build membaca exit code ini sehingga build game ikut gagal bila konten gagal.
return builder.FailedToBuild > 0 ? -1 : 0;


/// <summary>
/// Konfigurasi build konten game. Mewarisi <see cref="ContentBuilder"/> dari MonoGame dan hanya
/// perlu mendefinisikan aset mana yang diproses dan bagaimana caranya.
/// </summary>
public class Builder : ContentBuilder
{
    /// <summary>
    /// Mendaftarkan aturan aset. Path relatif terhadap folder Content/Assets.
    /// </summary>
    /// <returns>Koleksi aturan yang dipakai ContentBuilder untuk memilih importer/processor per file.</returns>
    public override IContentCollection GetContentCollection()
    {
        var content = new ContentCollection();

        // Secara default tidak ada konten yang di-import.
        // Definisikan aturan content collection Anda di sini.
        //
        //   https://docs.monogame.net/articles/getting_started/content_pipeline/content_builder_project.html?#creating-your-contentcollection
        //
        // Contoh:
        //
        // Import semua konten di folder Assets memakai importer default sesuai tipe file.
        // content.Include<WildcardRule>("*");
        //
        // Hanya salin konten dari folder assets, tanpa memprosesnya lewat pipeline.
        // content.IncludeCopy<WildcardRule>("*.json");
        // 
        // Kecualikan aset yang cocok dengan pola; hanya perlu untuk menimpa perilaku import default.
        // content.Exclude<WildcardRule>("Font/*.txt");
        //
        // Sertakan satu aset tertentu dengan parameter processor.
        // content.Include("Models/character.glb", new FbxImporter(),
        //    new MeshAnimatedModelProcessor()
        //    {
        //        Scale = 100.0f
        //    }
        // );

        // Build SpriteFonts (FreeType native di Linux/Windows/macOS).
        // File .spritefont adalah XML deskripsi font (nama TTF, ukuran, CharacterRegions); pipeline
        // merasterisasi glyph-nya menjadi satu tekstur atlas di .xnb. Karakter di luar region tidak bisa digambar.
        content.Include<WildcardRule>("Fonts/*.spritefont");

        // Build tekstur gambar (.jpg / .png -> .xnb)
        // Include = proses lewat pipeline: decode gambar sekali saat build, jadi runtime langsung upload ke GPU.
        content.Include<WildcardRule>("Textures/*.jpg");
        content.Include<WildcardRule>("Textures/*.png");

        // Kompilasi shader HLSL secara native lewat DXC (DesktopVK / DirectX, Shader Model 6.0).
        // Untuk Vulkan, DXC mengubah HLSL menjadi SPIR-V; hasilnya dimuat sebagai Effect saat runtime.
        content.Include<WildcardRule>("Shaders/*.fx");

        // Salin model .glb mentah apa adanya saat ditambahkan.
        // IncludeCopy = tanpa diproses pipeline; game memuat .glb sendiri. "**" = cocok di semua subfolder.
        content.IncludeCopy<WildcardRule>("Models/**/*.glb");

        return content;
    }
}
