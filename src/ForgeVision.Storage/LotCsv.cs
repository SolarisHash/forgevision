using System.Globalization;
using System.Text;

namespace ForgeVision.Storage;

public static class LotCsv
{
    public static async Task ExportAsync(Lot lot, string path)
    {
        if (!string.Equals(Path.GetExtension(path), ".csv", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Expected a .csv file.", nameof(path));

        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporary, Render(lot), new UTF8Encoding(true));
            File.Move(temporary, path, overwrite: true);
        }
        finally { File.Delete(temporary); }
    }

    public static string Render(Lot lot)
    {
        var csv = new StringBuilder("LotId,StartedUtc,State,Quantity,Source,PartNumber,DetectedUtc,Decision,Reason,DurationMs\r\n");
        var prefix = FormattableString.Invariant($"{lot.Id},{Utc(lot.StartedUtc)},{lot.State},{lot.Quantity},{Quote(lot.Source)},");
        if (lot.Readings.Count == 0)
            csv.Append(prefix).Append(",,,,\r\n");
        foreach (var row in lot.Readings.OrderBy(r => r.Number))
        {
            csv.Append(prefix).Append(row.Number.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(Utc(row.DetectedUtc)).Append(',').Append(row.Decision).Append(',')
                .Append(Quote(row.Reason)).Append(',').Append(row.DurationMs.ToString("0.####", CultureInfo.InvariantCulture))
                .Append("\r\n");
        }
        return csv.ToString();
    }

    private static string Utc(DateTime time) =>
        DateTime.SpecifyKind(time, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    private static string Quote(string text) => "\"" + text.Replace("\"", "\"\"") + "\"";
}
