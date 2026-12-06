using System.Globalization;
using System.Runtime.InteropServices;
using Vortice;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace RootTestGame;

internal sealed record GameOptions(int Width, int Height, Format Format, int ExitAfterSeconds, string Title, string? Adapter, float Level)
{
    public static GameOptions Parse(string[] args)
    {
        var options = new GameOptions(960, 540, Format.B8G8R8A8_UNorm, 0, "Root Test Game", null, 1);
        for (var i = 0; i + 1 < args.Length; i += 2)
        {
            var value = args[i + 1];
            options = args[i] switch
            {
                "--width" => options with { Width = int.Parse(value, CultureInfo.InvariantCulture) },
                "--height" => options with { Height = int.Parse(value, CultureInfo.InvariantCulture) },
                "--exit-after" => options with { ExitAfterSeconds = int.Parse(value, CultureInfo.InvariantCulture) },
                "--title" => options with { Title = value },
                "--adapter" => options with { Adapter = value },
                "--level" => options with { Level = float.Parse(value, CultureInfo.InvariantCulture) },
                "--format" => options with
                {
                    Format = value switch
                    {
                        "bgra" => Format.B8G8R8A8_UNorm,
                        "rgba" => Format.R8G8B8A8_UNorm,
                        "rgb10a2" => Format.R10G10B10A2_UNorm,
                        "fp16" => Format.R16G16B16A16_Float,
                        _ => throw new ArgumentException($"unknown format {value}"),
                    },
                },
                _ => throw new ArgumentException($"unknown argument {args[i]}"),
            };
        }
        return options;
    }
}

internal static unsafe partial class Program
{
    private const uint WmDestroy = 0x0002;
    private const uint WmSize = 0x0005;
    private const uint WmClose = 0x0010;
    private const uint WmQuit = 0x0012;
    private const uint WmResizeRequest = 0x8001;
    private const uint OverlappedWindow = 0x00CF0000;
    private const int ShowNoActivate = 4;
    private const uint NoMove = 0x0002;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const int ArrowCursor = 32512;

    private static int s_width;
    private static int s_height;
    private static bool s_resized;
    private static int s_requestedWidth;
    private static int s_requestedHeight;
    private static int s_probe;
    private static float s_level;

    private static int Main(string[] args)
    {
        var options = GameOptions.Parse(args);
        var instance = GetModuleHandleW(0);
        fixed (char* className = "RootTestGame")
        {
            var windowClass = new WindowClass
            {
                Size = (uint)sizeof(WindowClass),
                WindowProcedure = &windowProcedure,
                Instance = instance,
                Cursor = LoadCursorW(0, ArrowCursor),
                ClassName = className,
            };
            if (RegisterClassExW(in windowClass) == 0)
                return 1;
        }
        var frame = new Rect { Right = options.Width, Bottom = options.Height };
        AdjustWindowRect(ref frame, OverlappedWindow, false);
        var window = CreateWindowExW(0, "RootTestGame", options.Title, OverlappedWindow, 40, 40, frame.Right - frame.Left, frame.Bottom - frame.Top, 0, 0, instance, 0);
        if (window == 0)
            return 1;
        s_width = options.Width;
        s_height = options.Height;
        s_level = options.Level;

        using var factory = DXGI.CreateDXGIFactory2<IDXGIFactory2>(false);
        using var adapter = options.Adapter == null ? null : findAdapter(factory, options.Adapter);
        D3D11.D3D11CreateDevice(
                adapter,
                adapter == null ? DriverType.Hardware : DriverType.Unknown,
                DeviceCreationFlags.BgraSupport,
                null!,
                out ID3D11Device device,
                out ID3D11DeviceContext context
            )
            .CheckError();
        using var deviceOwner = device;
        using var contextOwner = context;
        using var context1 = context.QueryInterface<ID3D11DeviceContext1>();
        string adapterName = adapterOf(device);

        ShowWindow(window, ShowNoActivate);
        Console.Out.WriteLine(string.Create(CultureInfo.InvariantCulture, $"window=0x{window:X} pid={Environment.ProcessId} format={options.Format} adapter={adapterName}"));
        Console.Out.Flush();
        new Thread(() => readCommands(window)) { IsBackground = true, Name = "commands" }.Start();

        using var swapChain = factory.CreateSwapChainForHwnd(
            device,
            window,
            new SwapChainDescription1
            {
                Width = (uint)s_width,
                Height = (uint)s_height,
                Format = options.Format,
                SampleDescription = new SampleDescription(1, 0),
                BufferUsage = Usage.RenderTargetOutput,
                BufferCount = 2,
                Scaling = Scaling.Stretch,
                SwapEffect = SwapEffect.FlipDiscard,
                AlphaMode = AlphaMode.Ignore,
            },
            null,
            null
        );
        var target = createTarget(device, swapChain);
        long deadline = options.ExitAfterSeconds > 0 ? Environment.TickCount64 + options.ExitAfterSeconds * 1000L : long.MaxValue;
        long frames = 0;
        bool closing = false;
        while (true)
        {
            bool quit = false;
            while (PeekMessageW(out var message, 0, 0, 0, 1))
            {
                if (message.Message == WmQuit)
                {
                    quit = true;
                    break;
                }
                TranslateMessage(in message);
                DispatchMessageW(in message);
            }
            if (quit)
                break;
            if (!closing && Environment.TickCount64 > deadline)
            {
                closing = true;
                DestroyWindow(window);
            }
            if (closing || s_width <= 0 || s_height <= 0)
            {
                Thread.Sleep(16);
                continue;
            }
            if (s_resized)
            {
                s_resized = false;
                target.Dispose();
                swapChain.ResizeBuffers(0, (uint)s_width, (uint)s_height, Format.Unknown, SwapChainFlags.None).CheckError();
                target = createTarget(device, swapChain);
            }
            draw(context, context1, target, s_width, s_height, frames++, Volatile.Read(ref s_level));
            if (Interlocked.Exchange(ref s_probe, 0) != 0)
                probe(device, context, swapChain);
            swapChain.Present(1, PresentFlags.None);
        }
        target.Dispose();
        return 0;
    }

    //An adapter by its LUID as "HHHHHHHH:LLLLLLLL" (high part, low part, hex), for a test on a second GPU.
    private static IDXGIAdapter1 findAdapter(IDXGIFactory2 factory, string luid)
    {
        for (uint index = 0; factory.EnumAdapters1(index, out var adapter).Success; index++)
        {
            var id = adapter.Description1.Luid;
            if (string.Equals(string.Create(CultureInfo.InvariantCulture, $"{id.HighPart:X8}:{id.LowPart:X8}"), luid, StringComparison.OrdinalIgnoreCase))
                return adapter;
            adapter.Dispose();
        }
        throw new ArgumentException($"no adapter {luid}");
    }

    private static string adapterOf(ID3D11Device device)
    {
        using var dxgi = device.QueryInterface<IDXGIDevice>();
        dxgi.GetAdapter(out var adapter).CheckError();
        using (adapter)
        {
            var description = adapter.Description;
            return string.Create(CultureInfo.InvariantCulture, $"{description.Luid.HighPart:X8}:{description.Luid.LowPart:X8} {description.Description}");
        }
    }

    private static ID3D11RenderTargetView createTarget(ID3D11Device device, IDXGISwapChain1 swapChain)
    {
        using var buffer = swapChain.GetBuffer<ID3D11Texture2D>(0);
        return device.CreateRenderTargetView(buffer);
    }

    //level scales every color, for HDR tests: above 1 is brighter than SDR white in a 16-bit float game (scRGB), and
    //in a 10-bit game it sets the HDR10 code.
    private static void draw(ID3D11DeviceContext context, ID3D11DeviceContext1 context1, ID3D11RenderTargetView target, int width, int height, long frame, float level)
    {
        int halfWidth = width / 2;
        int halfHeight = height / 2;
        context.ClearRenderTargetView(target, new Color4(0.1f * level, 0.1f * level, 0.1f * level, 1f));
        fill(context1, target, new Color4(level, 0f, 0f, 1f), 0, 0, halfWidth, halfHeight);
        fill(context1, target, new Color4(0f, level, 0f, 1f), halfWidth, 0, width, halfHeight);
        fill(context1, target, new Color4(0f, 0f, level, 1f), 0, halfHeight, halfWidth, height);
        fill(context1, target, new Color4(level, level, level, 1f), halfWidth, halfHeight, width, height);
        int x = (int)(frame * 6 % Math.Max(1, width - 40));
        fill(context1, target, new Color4(level, level, 0f, 1f), x, halfHeight - 12, x + 40, halfHeight + 12);
    }

    private static void fill(ID3D11DeviceContext1 context, ID3D11RenderTargetView target, Color4 color, int left, int top, int right, int bottom)
    {
        context.ClearView(target, color, [new RawRect(left, top, right, bottom)]);
    }

    private static void probe(ID3D11Device device, ID3D11DeviceContext context, IDXGISwapChain1 swapChain)
    {
        using var buffer = swapChain.GetBuffer<ID3D11Texture2D>(0);
        var description = buffer.Description;
        description.Usage = ResourceUsage.Staging;
        description.BindFlags = BindFlags.None;
        description.CPUAccessFlags = CpuAccessFlags.Read;
        description.MiscFlags = ResourceOptionFlags.None;
        using var staging = device.CreateTexture2D(description);
        context.CopyResource(staging, buffer);
        var mapped = context.Map(staging, 0, MapMode.Read);
        try
        {
            int texel = description.Format == Format.R16G16B16A16_Float ? 8 : 4;
            int w = (int)description.Width;
            int h = (int)description.Height;
            var points = new[] { (w / 4, h / 4), (w * 3 / 4, h / 4), (w / 4, h * 3 / 4), (w * 3 / 4, h * 3 / 4) };
            var values = points.Select(point =>
            {
                var address = mapped.DataPointer + point.Item2 * (nint)mapped.RowPitch + point.Item1 * texel;
                return texel == 8 ? $"0x{Marshal.ReadInt64(address):X16}" : $"0x{Marshal.ReadInt32(address):X8}";
            });
            Console.Out.WriteLine($"probe {w}x{h} {description.Format} {string.Join(' ', values)}");
            Console.Out.Flush();
        }
        finally
        {
            context.Unmap(staging, 0);
        }
    }

    private static void readCommands(nint window)
    {
        try
        {
            string? line;
            while ((line = Console.In.ReadLine()) != null)
            {
                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts is ["resize", var width, var height])
                {
                    s_requestedWidth = int.Parse(width, CultureInfo.InvariantCulture);
                    s_requestedHeight = int.Parse(height, CultureInfo.InvariantCulture);
                    PostMessageW(window, WmResizeRequest, 0, 0);
                }
                else if (parts is ["quit"])
                {
                    PostMessageW(window, WmClose, 0, 0);
                }
                else if (parts is ["probe"])
                {
                    Interlocked.Exchange(ref s_probe, 1);
                }
                else if (parts is ["level", var level])
                {
                    Volatile.Write(ref s_level, float.Parse(level, CultureInfo.InvariantCulture));
                }
            }
        }
        catch (Exception ex) when (ex is IOException or FormatException) { }
    }

    [UnmanagedCallersOnly]
    private static nint windowProcedure(nint window, uint message, nint wParam, nint lParam)
    {
        switch (message)
        {
            case WmSize:
                s_width = (int)(lParam & 0xFFFF);
                s_height = (int)((lParam >> 16) & 0xFFFF);
                s_resized = true;
                return 0;
            case WmResizeRequest:
                var frame = new Rect { Right = s_requestedWidth, Bottom = s_requestedHeight };
                AdjustWindowRect(ref frame, OverlappedWindow, false);
                SetWindowPos(window, 0, 0, 0, frame.Right - frame.Left, frame.Bottom - frame.Top, NoMove | NoZOrder | NoActivate);
                return 0;
            case WmDestroy:
                PostQuitMessage(0);
                return 0;
        }
        return DefWindowProcW(window, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Size;
        public uint Style;
        public delegate* unmanaged<nint, uint, nint, nint, nint> WindowProcedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Instance;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public char* MenuName;
        public char* ClassName;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowMessage
    {
        public nint Window;
        public uint Message;
        public nint WParam;
        public nint LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetModuleHandleW(nint name);

    [LibraryImport("user32.dll")]
    private static partial ushort RegisterClassExW(in WindowClass windowClass);

    [LibraryImport("user32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(
        uint extendedStyle,
        string className,
        string title,
        uint style,
        int x,
        int y,
        int width,
        int height,
        nint parent,
        nint menu,
        nint instance,
        nint parameter
    );

    [LibraryImport("user32.dll")]
    private static partial nint DefWindowProcW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PeekMessageW(out WindowMessage message, nint window, uint first, uint last, uint remove);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TranslateMessage(in WindowMessage message);

    [LibraryImport("user32.dll")]
    private static partial nint DispatchMessageW(in WindowMessage message);

    [LibraryImport("user32.dll")]
    private static partial void PostQuitMessage(int exitCode);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyWindow(nint window);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustWindowRect(ref Rect rect, uint style, [MarshalAs(UnmanagedType.Bool)] bool menu);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint LoadCursorW(nint instance, nint name);
}
