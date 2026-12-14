namespace DataGateNetLens.App.Services;

/// <summary>Where everything of this user lives.</summary>
public static class UserData
{
    /// <summary>Set at start by --demo, which keeps its settings and its service apart from the real ones.</summary>
    public static bool Demo { get; set; }

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Demo ? "DataGateNetLens-demo" : "DataGateNetLens");

    public static string File(string name) => Path.Combine(Folder, name);
}
