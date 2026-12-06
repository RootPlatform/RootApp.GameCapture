using System.Text.RegularExpressions;

namespace RootGameCapture.Tests;

public class NoticeTests
{
    private static readonly string Root = FindRepositoryRoot();

    [Fact]
    public void NoticesAreCopiedNextToTheHelper()
    {
        foreach (var name in new[] { "LICENSE.txt", "LICENSE-GPL3.txt", "NOTICE.txt", "SOURCE.txt" })
        {
            Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, name)), $"{name} is not copied next to the helper");
        }
        Assert.Contains("Version 3, 29 June 2007", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LICENSE-GPL3.txt")));
        Assert.Contains("Version 2, June 1991", File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LICENSE.txt")));
    }

    [Fact]
    public void SourceLocationNamesThisVersionsRelease()
    {
        var version = typeof(HookFiles).Assembly.GetName().Version!;
        var tag = $"v{version.Major}.{version.Minor}.{version.Build}";
        var text = Read("SOURCE.txt");

        Assert.Contains($"RootApp.GameCapture/releases/tag/{tag}", text);
        Assert.Contains($"RootApp.GameCapture-{tag}-source.tar.gz", text);
        Assert.Contains($"OBS-Studio-{HookFiles.ObsVersion}-Sources.tar.gz", text);
        Assert.Contains($"obs-studio/tree/{HookFiles.ObsVersion}", text);
    }

    [Fact]
    public void SourceLocationListsWhatTheReleaseScriptPacks()
    {
        var script = Read("scripts", "build-source-release.ps1");
        var text = Read("SOURCE.txt");

        Assert.Contains($"$obsVersion = '{HookFiles.ObsVersion}'", script);
        Assert.Contains($"obs-deps-{Pin(script, "depsTag")}.tar.gz", text);
        Assert.Contains($"Detours-{Pin(script, "detoursCommit")}.tar.gz", text);
        Assert.Contains($"Vulkan-Headers-{Pin(script, "vulkanHeaders")}.tar.gz", text);
        Assert.Contains($"Khronos Vulkan headers {Pin(script, "vulkanHeaders")}", Read("NOTICE"));
    }

    [Fact]
    public void NoticeAndFetchScriptPinTheHelpersHookFiles()
    {
        var notice = Read("NOTICE");
        var fetch = Read("scripts", "fetch-obs-hook.ps1");

        Assert.Contains($"OBS Studio {HookFiles.ObsVersion}", notice);
        Assert.Contains($"$version = '{HookFiles.ObsVersion}'", fetch);
        foreach (var (name, hash) in HookFiles.Pinned)
        {
            Assert.Contains(name, notice);
            Assert.Matches($"'{Regex.Escape(name)}'\\s*=\\s*'{hash}'", fetch);
        }
    }

    private static string Pin(string script, string variable)
    {
        var match = Regex.Match(script, $"^\\${variable} = '([^']+)'", RegexOptions.Multiline);
        Assert.True(match.Success, $"{variable} is not pinned in build-source-release.ps1");
        return match.Groups[1].Value;
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine([Root, .. parts]));

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "RootApp.GameCapture.slnx")))
            {
                return directory.FullName;
            }
        }
        throw new InvalidOperationException("RootApp.GameCapture.slnx is not above the test's folder");
    }
}
