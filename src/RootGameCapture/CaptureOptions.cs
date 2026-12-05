using System.Globalization;

namespace RootGameCapture;

internal sealed record CaptureOptions
{
    public nint Window { get; init; }
    public uint? ProcessId { get; init; }
    public int Fps { get; init; } = 60;
    public string HookDirectory { get; init; } = Path.Combine(AppContext.BaseDirectory, "hook");
    public bool AntiCheatCompatible { get; init; } = true;
    public bool CaptureOverlays { get; init; }
    public TimeSpan ReadyTimeout { get; init; } = TimeSpan.FromSeconds(15);

    public const string Usage =
        "usage: RootGameCapture --window <hwnd> [--pid <pid>] [--fps <n>] [--hook-dir <path>] [--no-anticheat-compat] [--capture-overlays] [--ready-timeout <seconds>]";

    public static bool TryParse(IReadOnlyList<string> args, out CaptureOptions options, out string error)
    {
        options = new CaptureOptions();
        error = "";
        for (var i = 0; i < args.Count; i++)
        {
            var name = args[i];
            switch (name)
            {
                case "--no-anticheat-compat":
                    options = options with { AntiCheatCompatible = false };
                    continue;
                case "--capture-overlays":
                    options = options with { CaptureOverlays = true };
                    continue;
            }
            if (i + 1 >= args.Count)
            {
                error = $"{name} needs a value; {Usage}";
                return false;
            }
            var value = args[++i];
            switch (name)
            {
                case "--window" when TryParseNumber(value, out var window) && window != 0:
                    options = options with { Window = (nint)(long)window };
                    break;
                case "--pid" when TryParseNumber(value, out var pid) && pid is > 0 and <= uint.MaxValue:
                    options = options with { ProcessId = (uint)pid };
                    break;
                case "--fps" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var fps) && fps is > 0 and <= 1000:
                    options = options with { Fps = fps };
                    break;
                case "--hook-dir" when value.Length > 0:
                    options = options with { HookDirectory = value };
                    break;
                case "--ready-timeout"
                    when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) && seconds is > 0 and <= 600:
                    options = options with { ReadyTimeout = TimeSpan.FromSeconds(seconds) };
                    break;
                default:
                    error = $"bad argument {name} {value}; {Usage}";
                    return false;
            }
        }
        if (options.Window == 0)
        {
            error = $"--window is required; {Usage}";
            return false;
        }
        return true;
    }

    private static bool TryParseNumber(string text, out ulong value)
    {
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return ulong.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }
        return ulong.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
