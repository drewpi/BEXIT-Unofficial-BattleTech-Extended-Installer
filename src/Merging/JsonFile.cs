using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BextInstaller;

/// <summary>Reads and writes the JSON files of mods. Comments are accepted, because many mods have them.</summary>
public static class JsonFile
{
    private static readonly Encoding Utf8WithoutMark = new UTF8Encoding(false);

    public static JObject Read(string path)
    {
        try
        {
            return AsObject(path, Parse(File.ReadAllBytes(FileTools.LongPath(path))));
        }
        catch (JsonException e)
        {
            throw new InstallException($"{FileTools.WithoutLongPathPrefix(path)} is not valid JSON: {e.Message}", e);
        }
    }

    /// <summary>Like Read, for files that may lack commas.</summary>
    public static JObject ReadWithMissingCommas(string path)
    {
        var text = ReadText(path);
        JsonRepair.AddMissingCommas(ref text);
        return AsObject(path, Parse(text));
    }

    public static void Write(string path, JToken content)
    {
        WriteText(path, content.ToString(Formatting.Indented) + Environment.NewLine);
    }

    public static string ReadText(string path) => Decode(File.ReadAllBytes(FileTools.LongPath(path)));

    public static void WriteText(string path, string text) => File.WriteAllText(FileTools.LongPath(path), text, Utf8WithoutMark);

    public static JToken Parse(byte[] content) => Parse(Decode(content));

    public static JToken Parse(string text)
    {
        // Without DateParseHandling.None, texts that look like dates would be rewritten in another format.
        using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
        var content = JToken.Load(reader, new JsonLoadSettings { CommentHandling = CommentHandling.Ignore });
        while (reader.Read())
        {
            if (reader.TokenType != JsonToken.Comment)
            {
                throw new JsonReaderException("There is text after the end of the document.");
            }
        }
        return content;
    }

    private static JObject AsObject(string path, JToken content)
    {
        return content as JObject ?? throw new InstallException($"{FileTools.WithoutLongPathPrefix(path)} does not hold a JSON object.");
    }

    private static string Decode(byte[] content)
    {
        using var reader = new StreamReader(new MemoryStream(content), Utf8WithoutMark, true);
        return reader.ReadToEnd();
    }
}
