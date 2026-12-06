// Root Game Capture Helper. Copyright (C) 2026 Root Communications, Inc.
// Structure layout translated to C# in 2026 from OBS Studio's
// shared/obs-hook-config/graphics-hook-info.h, copyright the OBS Studio contributors.
// SPDX-License-Identifier: GPL-2.0-or-later

using System.Runtime.InteropServices;

namespace RootGameCapture;

[StructLayout(LayoutKind.Explicit, Size = Size)]
internal struct HookInfo
{
    public const int Size = 648;
    public const uint SupportedMajorVersion = 1;
    public const uint MemoryCapture = 0;
    public const uint TextureCapture = 1;

    public const int FrameIntervalOffset = 56;
    public const int UseScaleOffset = 64;
    public const int ForceSharedMemoryOffset = 65;
    public const int CaptureOverlayOffset = 66;
    public const int AllowSrgbAliasOffset = 67;
    public const int OffsetsOffset = 68;

    [FieldOffset(0)]
    public uint VersionMajor;

    [FieldOffset(4)]
    public uint VersionMinor;

    [FieldOffset(8)]
    public uint Type;

    [FieldOffset(12)]
    public uint Window;

    [FieldOffset(16)]
    public uint Format;

    [FieldOffset(20)]
    public uint Width;

    [FieldOffset(24)]
    public uint Height;

    [FieldOffset(28)]
    public uint BaseWidth;

    [FieldOffset(32)]
    public uint BaseHeight;

    [FieldOffset(36)]
    public uint Pitch;

    [FieldOffset(40)]
    public uint MapId;

    [FieldOffset(44)]
    public uint MapSize;

    [FieldOffset(48)]
    public byte Flip;

    [FieldOffset(FrameIntervalOffset)]
    public ulong FrameInterval;

    [FieldOffset(UseScaleOffset)]
    public byte UseScale;

    [FieldOffset(ForceSharedMemoryOffset)]
    public byte ForceSharedMemory;

    [FieldOffset(CaptureOverlayOffset)]
    public byte CaptureOverlay;

    [FieldOffset(AllowSrgbAliasOffset)]
    public byte AllowSrgbAlias;

    [FieldOffset(OffsetsOffset)]
    public GraphicsOffsets Offsets;

    public static ulong FrameIntervalFor(int fps) => fps <= 0 ? 0 : 1_000_000_000UL / (ulong)fps / 2;
}
