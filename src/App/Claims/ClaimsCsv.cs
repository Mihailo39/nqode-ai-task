using System.Globalization;
using System.Text;

namespace App.Claims;

public static class ClaimsCsv
{
    public static List<Claim> Read(string path) =>
        File.ReadAllLines(path, Encoding.UTF8)
            .Skip(1) // header: id,employee,submitted_date,amount_eur,description,document
            .Where(line => !string.IsNullOrWhiteSpace(line))
            .Select(ParseLine)
            .Select(f => new Claim(
                int.Parse(f[0], CultureInfo.InvariantCulture),
                f[1],
                DateOnly.Parse(f[2], CultureInfo.InvariantCulture),
                decimal.Parse(f[3], CultureInfo.InvariantCulture),
                f[4],
                f[5]))
            .ToList();

    public static void WriteResults(string path, IEnumerable<ClaimResult> results)
    {
        var sb = new StringBuilder("id,category,amount_eur,decision,reasoning\n");
        foreach (var r in results)
            sb.Append(r.Id).Append(',')
              .Append(r.Category).Append(',')
              .Append(Math.Round(r.AmountEur, 2).ToString("0.00", CultureInfo.InvariantCulture)).Append(',')
              .Append(r.Decision).Append(',')
              .Append(Quote(r.Reasoning)).Append('\n');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    // Minimal CSV parser: commas inside "quoted fields" and "" escapes.
    private static List<string> ParseLine(string line)
    {
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (inQuotes && c == '"' && i + 1 < line.Length && line[i + 1] == '"') { current.Append('"'); i++; }
            else if (c == '"') inQuotes = !inQuotes;
            else if (c == ',' && !inQuotes) { fields.Add(current.ToString()); current.Clear(); }
            else current.Append(c);
        }
        fields.Add(current.ToString());
        return fields;
    }

    private static string Quote(string value) => $"\"{value.Replace("\"", "\"\"")}\"";
}
