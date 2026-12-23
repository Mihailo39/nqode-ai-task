namespace App.Llm;

public static class JsonText
{
    // Models sometimes wrap JSON in ```json fences or add text around it.
    public static string Extract(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : text;
    }
}
