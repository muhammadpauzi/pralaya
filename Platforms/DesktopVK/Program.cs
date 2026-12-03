/**
 * File ini memakai gaya "top-level statements" (fitur C# modern), jadi kita tidak perlu
 * menulis "class Program" dan "static void Main" secara manual. Compiler akan membuatnya
 * otomatis, dan variabel "args" berisi daftar argumen yang diketik saat menjalankan program.
 *
 * Launcher ini sengaja dibuat sangat tipis dan dipisah ke proyek Platforms/DesktopVK tersendiri
 * karena semua logika game berada di Pralaya.Engine dan Pralaya.Core. Dengan pemisahan ini,
 * jika nanti ingin membuat versi platform lain (misal konsol atau DirectX), kita cukup membuat
 * Program.cs baru yang memanggil SurvivalGame yang sama tanpa menduplikasi kode game.
 */

// GameScreenId dan StartScreenArguments berasal dari Pralaya.Core (logika murni tanpa GPU).
using Pralaya.Core.UI;
// SurvivalGame adalah kelas utama game kita yang berisi loop utama MonoGame.
using Pralaya.Engine;

/**
 * Untuk sementara layar Splash dilewati dan game langsung masuk ke MainMenu.
 * Kalau ingin menyalakan layar Splash lagi, jalankan dengan argumen: -- --screen Splash.
 * Parameter kedua (GameScreenId.MainMenu) adalah nilai cadangan (fallback) agar game tetap
 * punya titik awal yang aman saat dijalankan tanpa argumen atau jika argumennya salah ketik.
 */
var startScreen = StartScreenArguments.Parse(args, GameScreenId.MainMenu);

/**
 * Kata kunci "using var" memastikan objek game dibersihkan otomatis saat program selesai,
 * sehingga kartu grafis (Vulkan) dan jendela game ditutup dengan rapi meski terjadi error.
 */
using var game = new SurvivalGame(startScreen);
/**
 * Run() menjalankan loop utama MonoGame dan menahan program di sini sampai jendela ditutup.
 * Urutannya: Initialize -> LoadContent -> (Update + Draw berulang tiap frame) -> UnloadContent.
 */
game.Run();
