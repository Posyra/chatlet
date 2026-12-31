using Avalonia;
using Posyra.Chatlet.Services;
using ShadUI;

namespace Posyra.Chatlet.Platform;

internal static class MotionPreference
{
    // The host already combines its explicit override and the operating system preference.
    // A second platform query would undo a user's explicit choice in Everywhere.
    public static MotionChoice Resolve(MotionChoice value) => value != MotionChoice.System ? value :
        MotionAssist.IsReducedMotion ? MotionChoice.Reduced : MotionChoice.Full;

    // Scope the choice to our own surface, including the editor and native activity templates.
    public static void Apply(StyledElement surface, MotionChoice mode) =>
        MotionAssist.SetIsReducedMotion(surface, Resolve(mode) is MotionChoice.Reduced or MotionChoice.Off);
}
