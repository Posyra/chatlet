using Everywhere.Chat;
using Everywhere.Harness;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Core;

/// <summary>Only loaded, visible messages from the selected turn path are eligible for a preview or a copy.</summary>
internal sealed record TurnContent(Guid Id, string Question, IReadOnlyList<ChatAttachment> Attachments,
    IReadOnlyList<ChatTextBuffer> Replies, IReadOnlyList<FileAttachment> Images, string? Error, bool IsCanceled,
    bool IsBusy, bool HasTools, bool HasReasoning, bool IsIncomplete)
{
    public readonly record struct Steer(UserChatMessage Message, int BeforeReply);
    public IReadOnlyList<Steer> Steers { get; init; } = [];

    public static TurnContent Read(ChatTurn turn)
    {
        var user = turn.UserNode is { IsMessageLoaded: true, Message: UserChatMessage { IsHidden: false } message } ? message : null;
        var question = user?.Content.Trim() ?? string.Empty;
        if (question.Length == 0 && user is UserStrategyChatMessage strategy)
            question = strategy.Strategy.NameKey.ToString() ?? string.Empty;
        var text = new List<ChatTextBuffer>();
        var images = new List<FileAttachment>();
        List<Steer>? steers = null;
        var hasTools = false;
        var hasReasoning = false;
        var isBusy = false;
        var isCanceled = false;
        var isIncomplete = false;
        string? error = null;
        foreach (var node in turn.SelectedNodes)
        {
            if (!node.IsMessageLoaded) { isIncomplete = true; continue; }
            if (node != turn.UserNode && node.Message is UserChatMessage { IsHidden: false, DeliveryMode: ChatInputDeliveryMode.Steer } steer)
                (steers ??= []).Add(new(steer, text.Count));
            if (node.Message is not AssistantChatMessage { IsHidden: false } assistant) continue;
            isBusy |= assistant.IsBusy;
            isCanceled = assistant.IsCanceled;
            error = assistant.ErrorMessageKey?.ToString();
            foreach (var span in assistant.Spans)
            {
                switch (span)
                {
                    case AssistantChatMessageTextSpan answer: text.Add(answer.ContentMarkdownBuilder); break;
                    case AssistantChatMessageImageSpan { ImageOutput: { IsImage: true } image }: images.Add(image); break;
                    case AssistantChatMessageFunctionCallSpan: hasTools = true; break;
                    case AssistantChatMessageReasoningSpan: hasReasoning = true; break;
                }
            }
        }
        return new(turn.Id, question, user?.Attachments ?? [], text, images, error, isCanceled,
            isBusy || turn.HasActiveBackgroundJobs, hasTools, hasReasoning, isIncomplete) { Steers = steers is null ? [] : steers };
    }

    public string Answer() => string.Join("\n\n", Replies.Select(buffer => buffer.ToString()).Where(text => !string.IsNullOrWhiteSpace(text)));

    public string? Preview(int maxLength) => Replies.LastOrDefault(b => b.Length > 0)?.GetPrefix(maxLength).ReplaceLineEndings(" ").Trim();

    public static string Usage(ContextUsageSnapshot snapshot)
    {
        if (!snapshot.HasUsageRatio) return snapshot.HasUsageWithoutContextLimit ? $"{snapshot.TotalTokenCount:N0}" : "—";
        var prefix = snapshot.Kind == ContextUsageKind.Estimated ? "≈" : "";
        return $"{prefix}{snapshot.UsagePercentage}%";
    }

    public static string Caption(ChatAttachment attachment) => attachment switch
    {
        TextSelectionAttachment selection => selection.IsTextIncomplete ? Of("部分选区", "Partial selection") : Of("选中文字", "Selection"),
        FileAttachment { IsImage: true } image when Scenes.Attachment(image, true) == Scene.FrameletSend => Of("帧贴", "Framelet"),
        FileAttachment { IsImage: true } => Of("图片", "Image"),
        FileAttachment => Of("文件", "File"),
        ModAttachment => Of("模组附件", "Mod attachment"),
        VisualElementAttachment => Of("屏幕元素", "Element"),
        _ => Of("文本", "Text")
    };
}
