// Root Game Capture Helper. Copyright (C) 2026 Root Communications, Inc.
// Structure layout translated to C# in 2026 from OBS Studio's
// shared/obs-hook-config/graphics-hook-info.h, and the key names of its get-graphics-offsets
// output, copyright the OBS Studio contributors.
// SPDX-License-Identifier: GPL-2.0-or-later

using System.Globalization;
using System.Runtime.InteropServices;

namespace RootGameCapture;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct GraphicsOffsets
{
    public const int Size = 76;

    public uint D3d8Present;

    public uint D3d9Present;
    public uint D3d9PresentEx;
    public uint D3d9PresentSwap;
    public uint D3d9ClassOffset;
    public uint D3d9IsExClassOffset;

    public uint DxgiPresent;
    public uint DxgiResize;
    public uint DxgiPresent1;

    public uint DdrawSurfaceCreate;
    public uint DdrawSurfaceRestore;
    public uint DdrawSurfaceRelease;
    public uint DdrawSurfaceUnlock;
    public uint DdrawSurfaceBlt;
    public uint DdrawSurfaceFlip;
    public uint DdrawSurfaceSetPalette;
    public uint DdrawPaletteSetEntries;

    public uint Dxgi2Release;

    public uint D3d12ExecuteCommandLists;

    public readonly bool HasDxgi => DxgiPresent != 0;

    public readonly bool HasAny => D3d8Present != 0 || D3d9Present != 0 || DxgiPresent != 0;

    public static GraphicsOffsets Parse(string text)
    {
        var offsets = new GraphicsOffsets();
        var section = "";
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line[1..^1].Trim().ToLowerInvariant();
                continue;
            }
            var equals = line.IndexOf('=');
            if (equals <= 0 || !TryParseValue(line[(equals + 1)..].Trim(), out var value))
            {
                continue;
            }
            switch (section, line[..equals].Trim().ToLowerInvariant())
            {
                case ("d3d8", "present"):
                    offsets.D3d8Present = value;
                    break;
                case ("d3d9", "present"):
                    offsets.D3d9Present = value;
                    break;
                case ("d3d9", "present_ex"):
                    offsets.D3d9PresentEx = value;
                    break;
                case ("d3d9", "present_swap"):
                    offsets.D3d9PresentSwap = value;
                    break;
                case ("d3d9", "d3d9_clsoff"):
                    offsets.D3d9ClassOffset = value;
                    break;
                case ("d3d9", "is_d3d9ex_clsoff"):
                    offsets.D3d9IsExClassOffset = value;
                    break;
                case ("dxgi", "present"):
                    offsets.DxgiPresent = value;
                    break;
                case ("dxgi", "present1"):
                    offsets.DxgiPresent1 = value;
                    break;
                case ("dxgi", "resize"):
                    offsets.DxgiResize = value;
                    break;
                case ("dxgi", "release"):
                    offsets.Dxgi2Release = value;
                    break;
            }
        }
        return offsets;
    }

    private static bool TryParseValue(string text, out uint value)
    {
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            return uint.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }
        return uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }
}
