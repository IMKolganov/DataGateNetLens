using DataGateNetLens.App.Localization;

namespace DataGateNetLens.App;

public static class Format
{
    public static string Bytes(long bytes) => bytes switch
    {
        >= 1L << 30 => Scaled(bytes, 30, "GigaByte"),
        >= 1L << 20 => Scaled(bytes, 20, "MegaByte"),
        >= 1L << 10 => Scaled(bytes, 10, "KiloByte"),
        _ => $"{bytes} {Strings.T("Byte")}",
    };

    public static string Rate(long bytesPerSecond) => $"{Bytes(bytesPerSecond)}/{Strings.T("Second")}";

    private static string Scaled(long bytes, int shift, string unit) =>
        string.Format(Strings.Culture, "{0:0.0} {1}", bytes / (double)(1L << shift), Strings.T(unit));
}
