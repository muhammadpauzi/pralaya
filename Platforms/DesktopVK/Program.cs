/**
 * File ini memakai gaya "top-level statements" (fitur C# modern), jadi kita tidak perlu
 * menulis "class Program" dan "static void Main" secara manual. Compiler akan membuatnya
 * otomatis, dan variabel "args" berisi daftar argumen yang diketik saat menjalankan program.
 *
 * Launcher ini sengaja dibuat sangat tipis karena semua logika game ada di Matek.Engine
 * dan Matek.Core. Jadi kalau nanti ingin membuat versi platform lain, cukup buat
 * Program.cs baru yang memanggil SurvivalGame yang sama.
 */

// GameScreenId dan StartScreenArguments berasal dari Matek.Core (logika murni tanpa GPU).
using Matek.Core.UI;
// SurvivalGame adalah kelas utama game kita yang berisi loop utama MonoGame.
using Matek.Engine;

/**
 * Untuk sementara layar Splash dilewati dan game langsung masuk ke MainMenu.
 * Kalau ingin menyalakan layar Splash lagi, jalankan dengan argumen: -- --screen Splash.
 * Fungsi Parse akan membaca "--screen <Nama>" dari args, atau memakai MainMenu jika tidak ada.
 */
GameScreenId startScreen = StartScreenArguments.Parse(args, GameScreenId.MainMenu);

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
