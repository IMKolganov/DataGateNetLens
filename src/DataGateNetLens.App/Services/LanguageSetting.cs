using System.Globalization;
using DataGateNetLens.App.Localization;

namespace DataGateNetLens.App.Services;

/// <summary>
/// The user's choice, else what was chosen in the installer (a file next to the program),
/// else the language of the system.
/// </summary>
public static class LanguageSetting
{
    private const string FileName = "language.txt";

    private static string UserFile => UserData.File(FileName);

    public static string Load() =>
        Read(UserFile)
        ?? Read(Path.Combine(AppContext.BaseDirectory, FileName))
        ?? (CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == Strings.Russian ? Strings.Russian : Strings.English);

    public static void Save(string language)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(UserFile)!);
            File.WriteAllText(UserFile, language);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the choice then lasts only until the application closes
        }
    }

    private static string? Read(string path)
    {
        try
        {
            var text = File.ReadAllText(path).Trim();
            return text is Strings.English or Strings.Russian ? text : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
