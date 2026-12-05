using System.Diagnostics;

namespace RootGameCapture;

internal static class GraphicsOffsetsTool
{
    public static GraphicsOffsets Run(string tool)
    {
        var start = new ProcessStartInfo(tool)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Path.GetDirectoryName(tool)!,
        };
        using var process = Process.Start(start) ?? throw new CaptureFailure("offsets", $"could not start {Path.GetFileName(tool)}");
        var output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromSeconds(15)))
        {
            try
            {
                process.Kill();
            }
            catch (InvalidOperationException) { }
            throw new CaptureFailure("offsets", $"{Path.GetFileName(tool)} did not finish");
        }
        var offsets = GraphicsOffsets.Parse(output.GetAwaiter().GetResult());
        if (!offsets.HasAny)
        {
            throw new CaptureFailure("offsets", $"{Path.GetFileName(tool)} found no graphics offsets (exit code {process.ExitCode})");
        }
        return offsets;
    }
}
