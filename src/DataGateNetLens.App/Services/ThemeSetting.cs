using Avalonia;
using Avalonia.Styling;

namespace DataGateNetLens.App.Services;

/// <summary>Chosen theme, kept per user. 0 follows the system, 1 is light, 2 is dark.</summary>
public static class ThemeSetting
{
    private static string FilePath => UserData.File("theme.txt");

    public static void Apply(int index)
    {
        if (Application.Current is { } app)
            app.RequestedThemeVariant = index switch { 1 => ThemeVariant.Light, 2 => ThemeVariant.Dark, _ => ThemeVariant.Default };
    }

    public static int Load()
    {
        try
        {
            return int.TryParse(File.ReadAllText(FilePath), out var index) && index is >= 0 and <= 2 ? index : 0;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public static void Save(int index)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, index.ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the choice then lasts only until the application closes
        }
    }
}
