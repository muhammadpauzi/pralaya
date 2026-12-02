namespace Matek.Core.UI;

/// <summary>
/// Membaca argumen launcher <c>--screen &lt;Splash|MainMenu|Gameplay&gt;</c> agar developer bisa langsung
/// melompat ke layar tertentu saat testing, contoh: <c>dotnet run --project ... -- --screen Gameplay</c>.
/// </summary>
public static class StartScreenArguments
{
    public const string ScreenFlag = "--screen";

    public static GameScreenId Parse(string[] arguments, GameScreenId fallbackScreen)
    {
        int flagIndex = Array.IndexOf(arguments, ScreenFlag);
        if (flagIndex < 0 || flagIndex + 1 >= arguments.Length)
        {
            return fallbackScreen;
        }

        // IsDefined menolak string angka seperti "7" yang tetap lolos Enum.TryParse
        if (Enum.TryParse(arguments[flagIndex + 1], ignoreCase: true, out GameScreenId parsedScreen) &&
            Enum.IsDefined(parsedScreen))
        {
            return parsedScreen;
        }

        return fallbackScreen;
    }
}
