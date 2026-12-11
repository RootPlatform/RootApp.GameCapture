using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RootGameCapture;

internal static partial class Native
{
    public const uint Synchronize = 0x00100000;
    public const uint ProcessQueryLimitedInformation = 0x1000;
    public const uint GetAncestorRoot = 2;

    [LibraryImport("user32.dll", SetLastError = true)]
    public static partial uint GetWindowThreadProcessId(nint window, out uint processId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWindow(nint window);

    [LibraryImport("user32.dll")]
    public static partial nint GetAncestor(nint window, uint flags);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    public static partial SafeWaitHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool IsWow64Process(SafeWaitHandle process, [MarshalAs(UnmanagedType.Bool)] out bool wow64);

    [LibraryImport("ntdll.dll")]
    private static partial int NtQueryObject(SafeWaitHandle handle, int informationClass, out ObjectBasicInformation information, int length, out int returnLength);

    public static uint? HandleCount(SafeWaitHandle handle) =>
        NtQueryObject(handle, 0, out var information, Marshal.SizeOf<ObjectBasicInformation>(), out _) == 0 ? information.HandleCount : null;
}

[StructLayout(LayoutKind.Sequential, Size = 56)]
internal struct ObjectBasicInformation
{
    public uint Attributes;
    public uint GrantedAccess;
    public uint HandleCount;
    public uint PointerCount;
}

internal sealed class ProcessWaitHandle : WaitHandle
{
    public ProcessWaitHandle(SafeWaitHandle process)
    {
        SafeWaitHandle = process;
    }
}
