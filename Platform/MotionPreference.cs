using System.Runtime.InteropServices;
using Posyra.Chatlet.Services;

namespace Posyra.Chatlet.Platform;

internal static class MotionPreference
{
    public static MotionChoice Resolve(MotionChoice value)
    {
        if (value != MotionChoice.System) return value;
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var workspace = Send(objc_getClass("NSWorkspace"), sel_registerName("sharedWorkspace"));
                if (workspace != 0 && (byte)Send(workspace, sel_registerName("accessibilityDisplayShouldReduceMotion")) != 0)
                    return MotionChoice.Reduced;
            }
            if (OperatingSystem.IsWindows() && SystemParametersInfoW(0x1042, 0, out var animate, 0) && animate == 0)
                return MotionChoice.Reduced;
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException) { }
        return MotionChoice.Full;
    }

    private const string ObjC = "/usr/lib/libobjc.A.dylib";
    [DllImport(ObjC)] private static extern nint objc_getClass(string name);
    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Send(nint target, nint selector);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SystemParametersInfoW(uint action, uint param, out int value, uint flags);
}
