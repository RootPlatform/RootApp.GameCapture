using System.Globalization;
using System.Text;

namespace RootGameCapture;

internal readonly record struct ReadyFrame(uint TextureHandle, uint Width, uint Height, uint Format, bool Flip, uint MapId, uint Window);

internal static class Protocol
{
    public static string Ready(ReadyFrame frame) =>
        string.Create(
            CultureInfo.InvariantCulture,
            $"ready texture=0x{frame.TextureHandle:X} width={frame.Width} height={frame.Height} format={frame.Format} flip={(frame.Flip ? 1 : 0)} map={frame.MapId} window=0x{frame.Window:X}"
        );

    public static string Log(string text) => "log " + Clean(text);

    public static string Hook(string text) => "hook " + Clean(text);

    public static string Failed(string reason, string detail) => $"failed {Token(reason)} {Clean(detail)}".TrimEnd();

    public static string Ended(string reason) => "ended " + Token(reason);

    public static string Clean(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var c in text.TrimEnd('\0', '\r', '\n', ' '))
        {
            builder.Append(char.IsControl(c) ? ' ' : c);
        }
        return builder.ToString();
    }

    private static string Token(string text)
    {
        var cleaned = Clean(text).Replace(' ', '-');
        return cleaned.Length == 0 ? "unknown" : cleaned;
    }
}

internal static class Output
{
    private static readonly Lock Gate = new();
    private static readonly StreamWriter Writer = new(Console.OpenStandardOutput(), new UTF8Encoding(false)) { NewLine = "\n" };

    public static void Line(string line)
    {
        lock (Gate)
        {
            try
            {
                Writer.WriteLine(line);
                Writer.Flush();
            }
            catch (IOException) { }
        }
    }

    public static void Log(string text) => Line(Protocol.Log(text));

    public static void Hook(string text) => Line(Protocol.Hook(text));
}
