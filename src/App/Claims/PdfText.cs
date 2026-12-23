using UglyToad.PdfPig;

namespace App.Claims;

public static class PdfText
{
    // Extracts text line by line (words grouped by their vertical position), so tables stay readable for the AI.
    public static string Read(string path)
    {
        using var pdf = PdfDocument.Open(path);
        var lines = pdf.GetPages().SelectMany(page => page.GetWords()
            .GroupBy(word => Math.Round(word.BoundingBox.Bottom))
            .OrderByDescending(line => line.Key)
            .Select(line => string.Join(" ", line.OrderBy(word => word.BoundingBox.Left).Select(word => word.Text))));
        return string.Join("\n", lines);
    }
}
