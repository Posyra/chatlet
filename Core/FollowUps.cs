using Everywhere.ViewModels;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Core;

internal readonly record struct FollowUp(string Label, string Text)
{
    public static FollowUp[] From(ChatletSettings s) =>
    [
        Create(s.Prompt1Name, s.Prompt1Text, Of("更简短", "Shorten"), Of("请用一句话概括。", "Summarize that in one sentence.")),
        Create(s.Prompt2Name, s.Prompt2Text, Of("举个例子", "Example"), Of("能举一个具体的例子吗？", "Can you give me a concrete example?")),
        Create(s.Prompt3Name, s.Prompt3Text, Of("下一步", "Next step"), Of("接下来我可以怎么做？", "What can I do next?"))
    ];

    private static FollowUp Create(string name, string text, string defaultName, string defaultText) => new(
        string.IsNullOrWhiteSpace(name) ? defaultName : name.Trim(), string.IsNullOrWhiteSpace(text) ? defaultText : text.Trim());

    public static string? Append(string? existing, string text, bool quote = false)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > ChatWindowViewModel.ChatInputAreaTextMaxLength) return null;
        var addition = quote ? "> " + text.Trim().ReplaceLineEndings("\n> ") + "\n\n" : text;
        var line = string.IsNullOrEmpty(existing) || existing.EndsWith('\n') ? string.Empty : "\n";
        if ((existing?.Length ?? 0) + line.Length + addition.Length > ChatWindowViewModel.ChatInputAreaTextMaxLength) return null;
        return existing + line + addition;
    }
}
