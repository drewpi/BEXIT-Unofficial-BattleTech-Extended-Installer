using System;
using Newtonsoft.Json;

namespace BextInstaller;

public static class JsonRepair
{
    private const int MaxRepairs = 20;

    /// <summary>
    /// Adds the commas that are missing between two entries, and returns how many.
    /// The game's own JSON reader does without them; Newtonsoft.Json does not.
    /// </summary>
    public static int AddMissingCommas(ref string text)
    {
        for (var addedCommas = 0; ; addedCommas++)
        {
            try
            {
                JsonFile.Parse(text);
                return addedCommas;
            }
            catch (JsonReaderException e) when (addedCommas < MaxRepairs && IsMissingComma(e))
            {
                text = AddCommaBefore(text, FindOffset(text, e.LineNumber, e.LinePosition));
            }
        }
    }

    private static bool IsMissingComma(JsonReaderException e)
    {
        return e.Message.StartsWith("After parsing a value an unexpected character was encountered");
    }

    private static int FindOffset(string text, int lineNumber, int linePosition)
    {
        var lineStart = 0;
        for (var line = 1; line < lineNumber; line++)
        {
            lineStart = text.IndexOf('\n', lineStart) + 1;
        }
        return Math.Min(lineStart + linePosition, text.Length - 1);
    }

    /// <summary>Puts a comma behind the value that comes before the entry at this offset.</summary>
    private static string AddCommaBefore(string text, int offset)
    {
        var entryStart = text.LastIndexOfAny(new[] { '"', '{', '[' }, offset);
        var endOfPreviousValue = text.Substring(0, entryStart).TrimEnd().Length;
        return text.Insert(endOfPreviousValue, ",");
    }
}
