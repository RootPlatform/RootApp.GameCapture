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
}

internal sealed class ProcessWaitHandle : WaitHandle
{
    public ProcessWaitHandle(SafeWaitHandle process)
    {
        SafeWaitHandle = process;
    }
}
