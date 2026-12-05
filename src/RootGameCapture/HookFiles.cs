using System.Security.Cryptography;

namespace RootGameCapture;

internal sealed record HookFiles(string Directory, string Hook, string Injector, string OffsetsTool)
{
    public const string ObsVersion = "33.0.3";
    public const string HookVersion = "1.8.8";

    public static readonly IReadOnlyDictionary<string, string> Pinned = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["graphics-hook64.dll"] = "1261cf476829354a3831e97bc77b9af6a1340832e3ed4e079dc2b98b79857d2a",
        ["graphics-hook32.dll"] = "e51b81645df3b06458547d9433eaa6b679b1e8feb214ec14ecdfeb23e2a34b66",
        ["inject-helper64.exe"] = "4ecc338f9232817f19a3f0228bd3de4fb8bddabffa65a94b9227c02a1545bb0d",
        ["inject-helper32.exe"] = "2bcd432d538ef4a9999ff9be5be1cd9079dff94eb60c7e1ad0886bf6a822d122",
        ["get-graphics-offsets64.exe"] = "46aa1bd9b246d5165a27b597b791b3b6d5e8bf6a1b4008f510bc9995cccebdac",
        ["get-graphics-offsets32.exe"] = "d761a8abfc2afb8392d561766a06a7d44d072558c49996dc78952ca221b6ad13",
    };

    public static HookFiles Locate(string directory, bool target64Bit)
    {
        var suffix = target64Bit ? "64" : "32";
        var full = Path.GetFullPath(directory);
        return new HookFiles(
            full,
            Verified(full, $"graphics-hook{suffix}.dll"),
            Verified(full, $"inject-helper{suffix}.exe"),
            Verified(full, $"get-graphics-offsets{suffix}.exe")
        );
    }

    private static string Verified(string directory, string name)
    {
        var path = Path.Combine(directory, name);
        if (!File.Exists(path))
        {
            throw new CaptureFailure("hook-files-missing", $"{name} is not in {directory}; run scripts/fetch-obs-hook.ps1");
        }
        string actual;
        using (var stream = File.OpenRead(path))
        {
            actual = Convert.ToHexStringLower(SHA256.HashData(stream));
        }
        if (!string.Equals(actual, Pinned[name], StringComparison.Ordinal))
        {
            throw new CaptureFailure("hook-files-mismatch", $"{name} is not the OBS {ObsVersion} file this helper was built for (sha256 {actual})");
        }
        return path;
    }
}
