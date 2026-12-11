using System.Diagnostics;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

namespace RootGameCapture;

internal sealed class CaptureController(CaptureOptions options) : IDisposable
{
    private static readonly TimeSpan HookLoadTimeout = TimeSpan.FromSeconds(8);

    private ProcessWaitHandle? _process;
    private Process? _injector;
    private Mutex? _keepAlive;
    private HookLogPipe? _pipe;
    private Mutex? _textureMutex1;
    private Mutex? _textureMutex2;
    private MemoryMappedFile? _hookInfoMap;
    private MemoryMappedViewAccessor? _hookInfo;
    private EventWaitHandle? _restart;
    private EventWaitHandle? _stop;
    private EventWaitHandle? _initialize;
    private EventWaitHandle? _ready;
    private MemoryMappedFile? _textureMap;

    public int Run(CancellationToken stop)
    {
        try
        {
            return RunCore(stop);
        }
        catch (CaptureFailure failure)
        {
            Output.Line(Protocol.Failed(failure.Reason, failure.Message));
            return 1;
        }
        catch (Exception e)
        {
            Output.Line(Protocol.Failed("error", $"{e.GetType().Name}: {e.Message}"));
            return 1;
        }
    }

    private int RunCore(CancellationToken stop)
    {
        var window = options.Window;
        var threadId = Native.GetWindowThreadProcessId(window, out var processId);
        if (threadId == 0 || processId == 0)
        {
            throw new CaptureFailure("window-gone", "the window does not exist");
        }
        if (options.ProcessId is { } expected && expected != processId)
        {
            throw new CaptureFailure("window-moved", $"the window belongs to process {processId}, not {expected}");
        }
        if (processId == (uint)Environment.ProcessId)
        {
            throw new CaptureFailure("own-process", "the helper cannot capture itself");
        }

        var target64Bit = OpenTarget(processId);
        var files = HookFiles.Locate(options.HookDirectory, target64Bit);
        Output.Log(
            $"target pid={processId} thread={threadId} arch={(target64Bit ? "x64" : "x86")} hook-files=OBS {HookFiles.ObsVersion} (hook {HookFiles.HookVersion})"
        );

        _keepAlive = new Mutex(false, HookNames.KeepAlive(processId), out var createdKeepAlive);
        if (!createdKeepAlive)
        {
            throw new CaptureFailure("already-captured", "another capture program (such as OBS) is already capturing this process");
        }

        _pipe = new HookLogPipe(processId, Output.Hook);
        var offsets = GraphicsOffsetsTool.Run(files.OffsetsTool);
        Output.Log($"graphics offsets dxgi.present=0x{offsets.DxgiPresent:X} d3d9.present=0x{offsets.D3d9Present:X}");

        if (EventWaitHandle.TryOpenExisting(HookNames.Restart(processId), out var restart))
        {
            _restart = restart;
            Output.Log("hook already loaded in the game; restarting it");
            restart.Set();
        }
        else
        {
            Inject(files, processId, threadId);
        }

        WaitForHook(processId, stop);
        OpenHookInfo(processId, offsets);
        OpenEvents(processId);
        _initialize!.Set();
        Output.Log("hook initialized; waiting for the game's next frame");
        return Watch(window, stop);
    }

    private bool OpenTarget(uint processId)
    {
        var handle = Native.OpenProcess(Native.Synchronize | Native.ProcessQueryLimitedInformation, false, processId);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new CaptureFailure("open-process", $"could not open process {processId} (error {error})");
        }
        _process = new ProcessWaitHandle(handle);
        if (!Environment.Is64BitOperatingSystem)
        {
            return false;
        }
        return Native.IsWow64Process(handle, out var wow64) ? !wow64 : throw new CaptureFailure("open-process", "could not read the process architecture");
    }

    private void Inject(HookFiles files, uint processId, uint threadId)
    {
        var compatible = options.AntiCheatCompatible;
        var start = new ProcessStartInfo(files.Injector)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = files.Directory,
        };
        start.ArgumentList.Add(files.Hook);
        start.ArgumentList.Add(compatible ? "1" : "0");
        start.ArgumentList.Add((compatible ? threadId : processId).ToString(CultureInfo.InvariantCulture));
        Output.Log($"loading the hook with {Path.GetFileName(files.Injector)} ({(compatible ? "anti-cheat compatible" : "direct")})");
        _injector = Process.Start(start) ?? throw new CaptureFailure("inject-failed", "could not start the inject helper");
    }

    // In anti-cheat compatible mode the inject helper keeps re-posting its hook message for about 4 s before it exits,
    // though the hook loads on the first one; so the wait is for the hook's mutexes, not for the helper.
    private void WaitForHook(uint processId, CancellationToken stop)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            if (_injector is { HasExited: true } injector && injector.ExitCode != 0)
            {
                throw new CaptureFailure("inject-failed", $"the inject helper exited with {injector.ExitCode}");
            }
            if (_textureMutex1 == null && Mutex.TryOpenExisting(HookNames.TextureMutex1(processId), out var first))
            {
                _textureMutex1 = first;
            }
            if (_textureMutex2 == null && Mutex.TryOpenExisting(HookNames.TextureMutex2(processId), out var second))
            {
                _textureMutex2 = second;
            }
            if (_textureMutex1 != null && _textureMutex2 != null)
            {
                return;
            }
            if (_process!.WaitOne(0))
            {
                throw new CaptureFailure("process-exited", "the game exited while the hook was loading");
            }
            if (stop.IsCancellationRequested)
            {
                throw new CaptureFailure("stopped", "stopped while waiting for the hook");
            }
            if (waited.Elapsed > HookLoadTimeout)
            {
                throw new CaptureFailure("hook-not-loaded", "the hook did not load in the game (blocked, or the window thread is not pumping messages)");
            }
            Thread.Sleep(100);
        }
    }

    private void OpenHookInfo(uint processId, GraphicsOffsets offsets)
    {
        try
        {
            _hookInfoMap = MemoryMappedFile.OpenExisting(HookNames.HookInfo(processId), MemoryMappedFileRights.ReadWrite);
        }
        catch (FileNotFoundException)
        {
            throw new CaptureFailure("hook-info", "the hook's shared info block does not exist");
        }
        _hookInfo = _hookInfoMap.CreateViewAccessor(0, HookInfo.Size, MemoryMappedFileAccess.ReadWrite);
        _hookInfo.Write(HookInfo.OffsetsOffset, ref offsets);
        _hookInfo.Write(HookInfo.UseScaleOffset, (byte)0);
        _hookInfo.Write(HookInfo.ForceSharedMemoryOffset, (byte)0);
        _hookInfo.Write(HookInfo.CaptureOverlayOffset, (byte)(options.CaptureOverlays ? 1 : 0));
        _hookInfo.Write(HookInfo.AllowSrgbAliasOffset, (byte)1);
        _hookInfo.Write(HookInfo.FrameIntervalOffset, HookInfo.FrameIntervalFor(options.Fps));
    }

    private void OpenEvents(uint processId)
    {
        _restart ??= OpenEvent(HookNames.Restart(processId));
        _stop = OpenEvent(HookNames.Stop(processId));
        _initialize = OpenEvent(HookNames.Initialize(processId));
        _ready = OpenEvent(HookNames.Ready(processId));
    }

    private static EventWaitHandle OpenEvent(string name) =>
        EventWaitHandle.TryOpenExisting(name, out var handle) ? handle : throw new CaptureFailure("hook-events", $"{name} does not exist");

    private int Watch(nint window, CancellationToken stop)
    {
        var waited = Stopwatch.StartNew();
        var frames = 0;
        var others = new OtherCaptureWatch(() => Native.HandleCount(_keepAlive!.SafeWaitHandle));
        WaitHandle[] handles = [_ready!, _process!, stop.WaitHandle];
        while (true)
        {
            var signalled = WaitHandle.WaitAny(handles, 250);
            if (signalled == 2)
            {
                Output.Line(Protocol.Ended("stopped"));
                return 0;
            }
            if (signalled == 1)
            {
                Output.Line(Protocol.Ended("process-exited"));
                return 0;
            }
            if (!Native.IsWindow(window))
            {
                Output.Line(Protocol.Ended("window-closed"));
                return 0;
            }
            if (others.OtherCaptureJoined(waited.Elapsed))
            {
                Output.Log("another capture program opened this game's capture; stopping so the hook restarts for it");
                Output.Line(Protocol.Ended("another-capture"));
                return 0;
            }
            if (signalled == 0)
            {
                ReportFrame(window);
                frames++;
                continue;
            }
            if (frames == 0 && waited.Elapsed > options.ReadyTimeout)
            {
                throw new CaptureFailure("no-frames", "the game never drew a frame through a hooked graphics API");
            }
        }
    }

    private void ReportFrame(nint window)
    {
        _hookInfo!.Read(0, out HookInfo info);
        if (info.VersionMajor > HookInfo.SupportedMajorVersion)
        {
            throw new CaptureFailure("hook-version", $"the hook is version {info.VersionMajor}.{info.VersionMinor}; this helper speaks 1.x");
        }
        if (info.Type != HookInfo.TextureCapture)
        {
            throw new CaptureFailure("memory-capture", "the hook fell back to shared-memory capture (game on another GPU); not supported yet");
        }
        var map = OpenTextureMap(window, info);
        uint handle;
        using (var view = map.CreateViewAccessor(0, Math.Max(info.MapSize, sizeof(uint)), MemoryMappedFileAccess.Read))
        {
            handle = view.ReadUInt32(0);
        }
        _textureMap?.Dispose();
        _textureMap = map;
        Output.Line(Protocol.Ready(new ReadyFrame(handle, info.Width, info.Height, info.Format, info.Flip != 0, info.MapId, info.Window)));
    }

    private static MemoryMappedFile OpenTextureMap(nint window, HookInfo info)
    {
        var hookWindow = (nint)info.Window;
        var keys = new[] { window, Native.GetAncestor(window, Native.GetAncestorRoot), hookWindow, Native.GetAncestor(hookWindow, Native.GetAncestorRoot) }
            .SelectMany(HookNames.WindowKeys)
            .Distinct()
            .ToArray();
        var waited = Stopwatch.StartNew();
        while (true)
        {
            foreach (var key in keys)
            {
                try
                {
                    return MemoryMappedFile.OpenExisting(HookNames.Texture(key, info.MapId), MemoryMappedFileRights.Read);
                }
                catch (FileNotFoundException) { }
            }
            if (waited.Elapsed > TimeSpan.FromSeconds(1))
            {
                throw new CaptureFailure("texture-info", $"the hook's texture block {info.MapId} could not be found");
            }
            Thread.Sleep(50);
        }
    }

    public void Dispose()
    {
        try
        {
            _stop?.Set();
        }
        catch (ObjectDisposedException) { }
        _keepAlive?.Dispose();
        _pipe?.Dispose();
        _textureMap?.Dispose();
        _hookInfo?.Dispose();
        _hookInfoMap?.Dispose();
        _ready?.Dispose();
        _initialize?.Dispose();
        _stop?.Dispose();
        _restart?.Dispose();
        _textureMutex2?.Dispose();
        _textureMutex1?.Dispose();
        _process?.Dispose();
        if (_injector != null)
        {
            try
            {
                if (!_injector.HasExited)
                {
                    _injector.Kill();
                }
            }
            catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
            _injector.Dispose();
        }
    }
}
