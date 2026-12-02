// Program.cs memakai top-level statements (C# 9+): tidak perlu menulis class Program dan static void Main.
// Compiler membuatkan Main secara otomatis, dan variabel "args" berisi argumen command line.
// Launcher sengaja tipis: semua logika game ada di Matek.Engine/Matek.Core, jadi platform lain
// (mis. konsol atau mobile) cukup membuat Program.cs sendiri yang memanggil SurvivalGame yang sama.
// GameScreenId dan StartScreenArguments (logika murni, tanpa GPU).
using Matek.Core.UI;
// SurvivalGame: turunan Microsoft.Xna.Framework.Game yang berisi game loop bersama.
using Matek.Engine;

// Splash dinonaktifkan sementara (default MainMenu); aktifkan lagi dengan: -- --screen Splash
// Parse membaca "--screen <Nama>" dari args; jika tidak ada atau tidak valid, pakai MainMenu.
GameScreenId startScreen = StartScreenArguments.Parse(args, GameScreenId.MainMenu);

// "using var": game di-Dispose otomatis saat program selesai, sehingga GraphicsDevice,
// jendela, dan resource Vulkan dilepas dengan bersih walau terjadi exception.
using var game = new SurvivalGame(startScreen);
// Run() memblokir di sini dan menjalankan game loop MonoGame:
// Initialize -> LoadContent -> (Update + Draw berulang tiap frame) -> UnloadContent saat jendela ditutup.
game.Run();
