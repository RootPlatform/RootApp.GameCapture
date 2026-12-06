// Root Game Capture Helper. Copyright (C) 2026 Root Communications, Inc.
// Object names translated to C# in 2026 from OBS Studio's
// shared/obs-hook-config/graphics-hook-info.h, copyright the OBS Studio contributors.
// SPDX-License-Identifier: GPL-2.0-or-later

using System.Globalization;

namespace RootGameCapture;

internal static class HookNames
{
    public static string Restart(uint processId) => WithId("CaptureHook_Restart", processId);

    public static string Stop(uint processId) => WithId("CaptureHook_Stop", processId);

    public static string Ready(uint processId) => WithId("CaptureHook_HookReady", processId);

    public static string Exit(uint processId) => WithId("CaptureHook_Exit", processId);

    public static string Initialize(uint processId) => WithId("CaptureHook_Initialize", processId);

    public static string KeepAlive(uint processId) => WithId("CaptureHook_KeepAlive", processId);

    public static string TextureMutex1(uint processId) => WithId("CaptureHook_TextureMutex1", processId);

    public static string TextureMutex2(uint processId) => WithId("CaptureHook_TextureMutex2", processId);

    public static string HookInfo(uint processId) => WithId("CaptureHook_HookInfo", processId);

    public static string Pipe(uint processId) => WithId("CaptureHook_Pipe", processId);

    public static string Texture(ulong window, uint mapId) =>
        string.Create(CultureInfo.InvariantCulture, $"CaptureHook_Texture_{window}_{mapId}");

    public static IEnumerable<ulong> WindowKeys(nint window)
    {
        if (window == 0)
        {
            yield break;
        }
        var full = (ulong)(long)window;
        yield return full;
        var low = (ulong)(uint)window;
        if (low != full)
        {
            yield return low;
        }
    }

    private static string WithId(string name, uint processId) => string.Create(CultureInfo.InvariantCulture, $"{name}{processId}");
}
