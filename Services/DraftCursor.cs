using Avalonia.Controls;
using Avalonia.VisualTree;
using AvaloniaEdit;
using Everywhere.Chat;
using Everywhere.Views;

namespace Posyra.Chatlet.Services;

/// <summary>One-shot editor handoff. A bookmark owns no control, conversation or text.</summary>
internal sealed class DraftCursor
{
    private sealed record Mark(WeakReference<ChatInputDraft> Draft, WeakReference<string> Text, int Start, int Length, int Caret);
    private Mark? _mark;

    public void Save(ChatInputDraft draft, ChatTextEditor? owner)
    {
        _mark = null;
        if (owner is null || owner.IsComposing || draft.Text is not { Length: > 0 } text || text != owner.Text ||
            Editor(owner) is not { Document: not null } input || input.Document.TextLength != text.Length) return;
        _mark = new Mark(new(draft), new(text), input.SelectionStart, input.SelectionLength, input.CaretOffset);
    }

    public void Restore(ChatInputDraft draft, ChatTextEditor? owner)
    {
        var mark = _mark;
        _mark = null;
        if (mark is null || owner is null || owner.IsComposing || !mark.Draft.TryGetTarget(out var saved) || saved != draft ||
            !mark.Text.TryGetTarget(out var text) || draft.Text != text || owner.Text != text ||
            Editor(owner) is not { Document: not null } input || input.Document.TextLength != text.Length ||
            mark.Start < 0 || mark.Length < 0 || mark.Start+mark.Length > text.Length || mark.Caret < 0 || mark.Caret > text.Length) return;
        input.Select(mark.Start,mark.Length);
        input.CaretOffset = mark.Caret;
        input.TextArea.Caret.BringCaretToView();
    }

    public void Clear() => _mark = null;

    private static TextEditor? Editor(Control owner) => owner.GetVisualDescendants().OfType<TextEditor>().FirstOrDefault();
}
