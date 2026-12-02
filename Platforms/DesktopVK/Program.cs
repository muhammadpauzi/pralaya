using Matek.Core.UI;
using Matek.Engine;

// Splash dinonaktifkan sementara (default MainMenu); aktifkan lagi dengan: -- --screen Splash
GameScreenId startScreen = StartScreenArguments.Parse(args, GameScreenId.MainMenu);

using var game = new SurvivalGame(startScreen);
game.Run();
