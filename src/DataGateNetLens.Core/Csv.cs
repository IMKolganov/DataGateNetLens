using System.Text;

namespace DataGateNetLens.Core;

public static class Csv
{
    public static string Build(IEnumerable<IReadOnlyList<string>> rows, char separator)
    {
        var text = new StringBuilder();
        foreach (var row in rows)
            text.AppendJoin(separator, row.Select(cell => Escape(cell, separator))).Append("\r\n");
        return text.ToString();
    }

    private static string Escape(string cell, char separator)
    {
        // A spreadsheet runs a cell that starts like a formula, and host names come from the network.
        if (cell.Length > 0 && cell[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            cell = "'" + cell;

        return cell.AsSpan().IndexOfAny(['"', '\r', '\n']) >= 0 || cell.Contains(separator)
            ? $"\"{cell.Replace("\"", "\"\"")}\""
            : cell;
    }
}
