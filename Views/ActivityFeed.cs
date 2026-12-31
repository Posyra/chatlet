using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Everywhere.Chat;
using Everywhere.Views;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet.Views;

/// <summary>
/// Retain the host's ordering, expansion state, tool display blocks and cancellation semantics.
/// The selected turn set and outer scroll position belong to the bubble, not to this inner view.
/// </summary>
internal sealed class ActivityFeed : Border, IDisposable
{
    private readonly ChatMessageItemsControl _items;
    private readonly ObservableCollection<ChatPresentationRow> _rows = [];

    internal ActivityFeed(ChatBridge bridge)
    {
        // Native user-message templates resolve local focus targets through their parent scope.
        // The bubble is constructed in C# and has no AXAML root to supply one.
        NameScope.SetNameScope(this, new NameScope());
        _items = new ChatMessageItemsControl
        {
            ChatContextManager = bridge.Manager,
            ContinueMessageNodeCommand = bridge.Model.ContinueMessageNodeCommand,
            CopyMessageNodeCommand = bridge.Model.CopyMessageNodeCommand,
            IsStreamingScrollAnimationEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            // Nested virtual viewports should not load another section of the shared document.
            Template = new FuncControlTemplate<ChatMessageItemsControl>((_, names) => new ItemsPresenter
            {
                Name = "PART_ItemsPresenter", ItemsPanel = new FuncTemplate<Panel?>(() => new StackPanel { Spacing = 6 })
            }.RegisterInNameScope(names))
        };
        _items.SetViewportActive(false);
        _items.ChatContext = bridge.Current;
        _items.ItemsSource = _rows;
        Child = _items;
        Margin = new Thickness(0, 1, 0, 1);
        this.Named("Activity");
    }

    internal void Show(IReadOnlyList<ChatPresentationRow> rows)
    {
        // Preserve the common prefix and tail. Expanding a process in the middle should not
        // rebuild Markdown, re-open a tool, or restart the animation of the final response.
        var first = 0;
        while (first < _rows.Count && first < rows.Count && _rows[first] == rows[first]) first++;
        var tail = 0;
        while (tail < _rows.Count - first && tail < rows.Count - first && _rows[^(tail + 1)] == rows[^(tail + 1)]) tail++;
        while (_rows.Count > first + tail) _rows.RemoveAt(first);
        for (var i = first; i < rows.Count - tail; i++) _rows.Insert(i, rows[i]);
    }

    public bool ShowsSteer(UserChatMessage message) => _rows.Any(row => row is ChatMessagePresentationRow { Node.IsMessageLoaded: true } chat &&
        ReferenceEquals(chat.Node.Message, message));

    public void Dispose()
    {
        _items.ChatContext = null;
        _items.ItemsSource = null;
        _items.ChatContextManager = null;
        _items.ContinueMessageNodeCommand = null;
        _items.CopyMessageNodeCommand = null;
        _rows.Clear();
        Child = null;
    }
}
