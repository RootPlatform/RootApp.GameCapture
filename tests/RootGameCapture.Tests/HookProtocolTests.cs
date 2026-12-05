using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RootGameCapture.Tests;

public class HookProtocolTests
{
    [Fact]
    public void HookInfoMatchesTheHooksLayout()
    {
        Assert.Equal(648, Unsafe.SizeOf<HookInfo>());
        Assert.Equal(76, Unsafe.SizeOf<GraphicsOffsets>());
        Assert.Equal(HookInfo.FrameIntervalOffset, (int)Marshal.OffsetOf<HookInfo>(nameof(HookInfo.FrameInterval)));
        Assert.Equal(HookInfo.OffsetsOffset, (int)Marshal.OffsetOf<HookInfo>(nameof(HookInfo.Offsets)));
        Assert.Equal(72, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.D3d9Present)) + HookInfo.OffsetsOffset);
        Assert.Equal(92, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.DxgiPresent)) + HookInfo.OffsetsOffset);
        Assert.Equal(100, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.DxgiPresent1)) + HookInfo.OffsetsOffset);
        Assert.Equal(104, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.DdrawSurfaceCreate)) + HookInfo.OffsetsOffset);
        Assert.Equal(136, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.Dxgi2Release)) + HookInfo.OffsetsOffset);
        Assert.Equal(140, (int)Marshal.OffsetOf<GraphicsOffsets>(nameof(GraphicsOffsets.D3d12ExecuteCommandLists)) + HookInfo.OffsetsOffset);
    }

    [Fact]
    public void ParsesTheOffsetsToolOutput()
    {
        const string output =
            "[d3d8]\npresent=0x0\n[d3d9]\npresent=0x5e9f0\npresent_ex=0x5ea10\npresent_swap=0x2c1e0\nd3d9_clsoff=0x1e8\nis_d3d9ex_clsoff=0x1ec\n[dxgi]\npresent=0x1a40\npresent1=0x37c30\nresize=0x2a2e0\nrelease=0x5a20\n";

        var offsets = GraphicsOffsets.Parse(output);

        Assert.Equal(0x5e9f0u, offsets.D3d9Present);
        Assert.Equal(0x5ea10u, offsets.D3d9PresentEx);
        Assert.Equal(0x2c1e0u, offsets.D3d9PresentSwap);
        Assert.Equal(0x1e8u, offsets.D3d9ClassOffset);
        Assert.Equal(0x1ecu, offsets.D3d9IsExClassOffset);
        Assert.Equal(0x1a40u, offsets.DxgiPresent);
        Assert.Equal(0x37c30u, offsets.DxgiPresent1);
        Assert.Equal(0x2a2e0u, offsets.DxgiResize);
        Assert.Equal(0x5a20u, offsets.Dxgi2Release);
        Assert.True(offsets.HasAny);
    }

    [Fact]
    public void OffsetsToolFailureHasNoOffsets()
    {
        Assert.False(GraphicsOffsets.Parse("failed to register 'd3d_dummy_window'\r\n").HasAny);
    }

    [Fact]
    public void NamesCarryTheProcessId()
    {
        Assert.Equal("CaptureHook_KeepAlive1234", HookNames.KeepAlive(1234));
        Assert.Equal("CaptureHook_HookReady1234", HookNames.Ready(1234));
        Assert.Equal("CaptureHook_Initialize1234", HookNames.Initialize(1234));
        Assert.Equal("CaptureHook_HookInfo1234", HookNames.HookInfo(1234));
        Assert.Equal("CaptureHook_TextureMutex21234", HookNames.TextureMutex2(1234));
        Assert.Equal("CaptureHook_Pipe1234", HookNames.Pipe(1234));
        Assert.Equal("CaptureHook_Texture_330428_7", HookNames.Texture(330428, 7));
    }

    [Fact]
    public void WindowKeysCoverSignExtendedHandles()
    {
        Assert.Equal([0x50A3CUL], HookNames.WindowKeys(0x50A3C));
        Assert.Equal([0xFFFFFFFF80001234UL, 0x80001234UL], HookNames.WindowKeys(unchecked((nint)(int)0x80001234)));
        Assert.Empty(HookNames.WindowKeys(0));
    }

    [Fact]
    public void FrameIntervalIsHalfTheFramePeriod()
    {
        Assert.Equal(8_333_333UL, HookInfo.FrameIntervalFor(60));
        Assert.Equal(16_666_666UL, HookInfo.FrameIntervalFor(30));
        Assert.Equal(0UL, HookInfo.FrameIntervalFor(0));
    }

    [Fact]
    public void ProtocolLinesAreSingleLines()
    {
        Assert.Equal(
            "ready texture=0x40002C2 width=2560 height=1440 format=28 flip=0 map=3 window=0x50A3C",
            Protocol.Ready(new ReadyFrame(0x40002C2, 2560, 1440, 28, false, 3, 0x50A3C))
        );
        Assert.Equal("hook d3d11 capture: shared texture", Protocol.Hook("d3d11 capture: shared texture\0"));
        Assert.Equal("failed no-frames the game never drew", Protocol.Failed("no frames", "the game never\ndrew"));
        Assert.Equal("ended window-closed", Protocol.Ended("window-closed"));
    }

    [Fact]
    public void ParsesOptions()
    {
        Assert.True(
            CaptureOptions.TryParse(["--window", "0x50A3C", "--pid", "4242", "--fps", "30", "--no-anticheat-compat"], out var options, out _)
        );
        Assert.Equal((nint)0x50A3C, options.Window);
        Assert.Equal(4242u, options.ProcessId);
        Assert.Equal(30, options.Fps);
        Assert.False(options.AntiCheatCompatible);
        Assert.False(CaptureOptions.TryParse(["--pid", "4242"], out _, out var error));
        Assert.Contains("--window", error);
        Assert.False(CaptureOptions.TryParse(["--window", "12", "--fps", "0"], out _, out _));
    }

    [Fact]
    public void PinsEveryExecutedHookFile()
    {
        foreach (var arch in new[] { "64", "32" })
        {
            Assert.Contains($"graphics-hook{arch}.dll", HookFiles.Pinned.Keys);
            Assert.Contains($"inject-helper{arch}.exe", HookFiles.Pinned.Keys);
            Assert.Contains($"get-graphics-offsets{arch}.exe", HookFiles.Pinned.Keys);
        }
        Assert.All(HookFiles.Pinned.Values, hash => Assert.Matches("^[0-9a-f]{64}$", hash));
    }
}
