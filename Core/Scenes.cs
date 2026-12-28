using Everywhere.Chat;
using Everywhere.I18N;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Core;

internal enum Scene { Selection, Screenshot, FrameletSend, FrameletDraft, Element, Image, File, Activation, Temporary, Resume, Fresh }
internal enum CaptureKind { None, Screenshot, Element }

/// <summary>Use the triggering attachment, never a conversation title, model text or arbitrary file path.</summary>
internal static class Scenes
{
    public static Scene? Attachment(ChatAttachment attachment, bool submitted, CaptureKind capture = CaptureKind.None) => attachment switch
    {
        TextSelectionAttachment => Scene.Selection,
        FileAttachment { IsImage: true } when capture == CaptureKind.Screenshot => Scene.Screenshot,
        FileAttachment { IsImage: true, HeaderKey: DirectLocaleKey { Key: "Framelet" or "帧贴" } } =>
            submitted ? Scene.FrameletSend : Scene.FrameletDraft,
        FileAttachment { IsImage: true } => Scene.Image,
        FileAttachment or TextAttachment or ModAttachment => Scene.File,
        VisualElementAttachment when capture == CaptureKind.Element => Scene.Element,
        _ => null
    };

    public static Scene Fallback(bool hasActivation, bool isTemporary, bool hasHistory) =>
        hasActivation ? Scene.Activation : isTemporary ? Scene.Temporary : hasHistory ? Scene.Resume : Scene.Fresh;

    public static string Label(Scene scene) => scene switch
    {
        Scene.Selection => Of("划词提问", "Selected text"), Scene.Screenshot => Of("截图", "Screenshot"),
        Scene.FrameletSend => Of("帧贴提问", "Framelet question"), Scene.FrameletDraft => Of("帧贴草稿", "Framelet draft"),
        Scene.Element => Of("拾取控件", "Element picker"), Scene.Image => Of("图片附件", "Other images"),
        Scene.File => Of("文件或文本", "Files or text"), Scene.Activation => Of("快捷键、托盘与主页", "Shortcut, tray and Home"),
        Scene.Temporary => Of("其他临时对话", "Other temporary chats"), Scene.Resume => Of("已有对话", "Existing chat"),
        _ => Of("新对话", "New chat")
    };

    public static string Label(ViewChoice choice) => choice switch
    {
        ViewChoice.Full => Of("完整聊天", "Full chat"), ViewChoice.Bubble => Of("气泡", "Bubble"),
        ViewChoice.Capsule => Of("胶囊", "Capsule"), _ => Of("上次选择", "Remember")
    };

    public static ViewChoice Choice(this ChatletSettings settings, Scene scene) => scene switch
    {
        Scene.Selection => settings.SelectionView,
        Scene.Screenshot => settings.ScreenshotView,
        Scene.FrameletSend => settings.FrameletSendView,
        Scene.FrameletDraft => settings.FrameletDraftView,
        Scene.Element => settings.ElementView,
        Scene.Image => settings.ImageView,
        Scene.File => settings.FileView,
        Scene.Activation => settings.ActivationView,
        Scene.Temporary => settings.TemporaryView,
        Scene.Resume => settings.ResumeView,
        _ => settings.FreshView
    };

    public static void Choose(this ChatletSettings settings, Scene scene, ViewChoice choice)
    {
        switch (scene)
        {
            case Scene.Selection: settings.SelectionView = choice; break;
            case Scene.Screenshot: settings.ScreenshotView = choice; break;
            case Scene.FrameletSend: settings.FrameletSendView = choice; break;
            case Scene.FrameletDraft: settings.FrameletDraftView = choice; break;
            case Scene.Element: settings.ElementView = choice; break;
            case Scene.Image: settings.ImageView = choice; break;
            case Scene.File: settings.FileView = choice; break;
            case Scene.Activation: settings.ActivationView = choice; break;
            case Scene.Temporary: settings.TemporaryView = choice; break;
            case Scene.Resume: settings.ResumeView = choice; break;
            case Scene.Fresh: settings.FreshView = choice; break;
        }
    }

    public static ViewChoice Resolve(this ChatletSettings settings, Scene scene, bool needsFull)
    {
        if (!settings.IsAutomatic || needsFull) return ViewChoice.Full;
        var choice = settings.Choice(scene);
        if (choice != ViewChoice.Remember) return choice;
        return settings.ManualView == ViewChoice.Remember ? ViewChoice.Full : settings.ManualView;
    }
}
