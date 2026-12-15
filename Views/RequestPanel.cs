using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Everywhere.Chat.Plugins;
using Everywhere.Views;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Views;

/// <summary>Use the exact host templates and commands, including all approval and review choices.</summary>
internal sealed class RequestPanel : Border, IDisposable
{
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly ScrollViewer _viewport;
    private readonly ChatPluginUserInterfaceHost _cards = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch };
    private ChatPluginUserInterfaceItem? _item;
    private bool _disposed;
    private int _generation;
    public bool IsComposing => IsVisible && _cards.GetVisualDescendants().OfType<TextBox>().Any(Kit.IsComposing);

    public RequestPanel(ChatBridge bridge, Kit kit)
    {
        _bridge = bridge;
        _kit = kit;
        Margin = new Thickness(9, 5, 9, 9);
        IsVisible = false;
        _viewport = Kit.Scroll(_cards);
        Child = _viewport;
        this.Named("Request");
    }

    public void Refresh()
    {
        if (_disposed) return;
        MaxHeight = Math.Max(144, Math.Min(418, _bridge.Settings.BubbleHeight - 115));
        var next = _bridge.InlineRequest;
        if (_item == next) return;
        _item = next;
        var revision = ++_generation;
        _cards.ItemsSource = next is null ? null : new ChatPluginUserInterfaceItem[] { next };
        IsVisible = next is not null;
        if (!IsVisible) return;
        _viewport.Offset = default;
        _kit.Motion.Enter(this, 7, scale: .987, duration: 160);
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || _generation != revision || _item != _bridge.InlineRequest) return;
            if (_item is ChatPluginUserInterfaceAskQuestionItem question && Card(_cards, question) is { } card)
                _bridge.Questions.Restore(question, card, Card(_bridge.Host, question));
        }, DispatcherPriority.Loaded);
    }

    private static AskQuestionCard? Card(Visual parent, ChatPluginUserInterfaceAskQuestionItem item) =>
        parent.GetVisualDescendants().OfType<AskQuestionCard>().FirstOrDefault(c => ReferenceEquals(c.Command, item.Command));

    public void Save()
    {
        if (_item is ChatPluginUserInterfaceAskQuestionItem question && _item == _bridge.InlineRequest && Card(_cards, question) is { } card)
            _bridge.Questions.Save(question, card, Card(_bridge.Host, question));
    }

    public void Dispose()
    {
        if (_disposed) return;
        Save();
        _disposed = true;
        _item = null;
        _cards.ItemsSource = null;
        _viewport.Content = null;
        _viewport.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Child = null;
    }
}

/// <summary>Unsubmitted form state follows the same live request only. This never executes a command.</summary>
internal sealed class QuestionBookmarks
{
    private sealed record Page(string? Text, bool[] Selected);
    private readonly ConditionalWeakTable<ChatPluginUserInterfaceAskQuestionItem, Page[]> _answers = new();

    public void Restore(ChatPluginUserInterfaceAskQuestionItem item, AskQuestionCard target, AskQuestionCard? native)
    {
        if (native is { WrappedQuestions: not null }) Apply(target, Read(native));
        else if (_answers.TryGetValue(item, out var saved)) Apply(target, saved);
    }

    public void Save(ChatPluginUserInterfaceAskQuestionItem item, AskQuestionCard source, AskQuestionCard? native)
    {
        if (source.WrappedQuestions is null) return;
        var pages = Read(source);
        _answers.AddOrUpdate(item, pages);
        if (native is not null) Apply(native, pages);
    }

    private static Page[] Read(AskQuestionCard card) => [.. card.WrappedQuestions!.Select(q =>
        new Page(q.FreeformText, [.. q.OptionWrappers.Select(o => o.IsSelected)]))];

    private static void Apply(AskQuestionCard card, Page[] pages)
    {
        if (card.WrappedQuestions is not { } questions || questions.Count != pages.Length) return;
        for (var i = 0; i < pages.Length; i++)
        {
            var target = questions[i];
            var page = pages[i];
            if (target.OptionWrappers.Count != page.Selected.Length) continue;
            target.FreeformText = page.Text;
            for (var n = 0; n < page.Selected.Length; n++) target.OptionWrappers[n].IsSelected = page.Selected[n];
        }
    }
}
