using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Chat;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>A bounded projection. Each active text span keeps the same host Markdown renderer as tokens arrive.</summary>
internal sealed class Transcript : Panel, IDisposable
{
    // A ScrollViewer's extent can grow with its own viewport. Measuring the child
    // avoids a positive feedback loop between the window budget and the next layout.
    public double DocumentHeight => _stack.DesiredSize.Height;
    public event Action? ExtentChanged;
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly Action<string> _copy, _quote;
    private readonly StackPanel _stack = Col(17);
    private readonly Dictionary<ChatTurn, TurnView> _views = [];
    private readonly ScrollViewer _scroll;
    private readonly Button _latest;
    private readonly Border _empty;
    private RootChatContext? _chat;
    private ChatPresentation? _presentation;
    private readonly Dictionary<ChatMessageNode, List<ChatPresentationRow>> _projected = [];
    private readonly List<PendingSteerPresentationRow> _pending = [];
    private readonly SteerTrail _steers;
    private bool _rowsInvalid;

    private bool _follow, _scheduled, _isDisposed;
    private int _queued;

    public Transcript(ChatBridge bridge, Kit kit, Action<string> copy, Action<string> quote, Action? edit = null)
    {
        _bridge = bridge;
        _kit = kit;
        _copy = copy;
        _quote = quote;
        _steers = new SteerTrail(bridge, kit, edit ?? (() => { })) { Spacing = 10 };
        ClipToBounds = true;
        var compact = bridge.Settings.Density == DensityChoice.Compact;
        _stack.Spacing = compact ? 9 : 17;
        _stack.Margin = compact ? new Thickness(12, 4, 12, 5) : new Thickness(16, 7, 16, 10);
        _stack.VerticalAlignment = VerticalAlignment.Top;
        _stack.SizeChanged += ContentChanged;
        _scroll = Scroll(_stack).Named("Feed");
        _scroll.ScrollChanged += ScrollChanged;
        _scroll.AddHandler(PointerWheelChangedEvent, Wheel, RoutingStrategies.Tunnel, true);
        _latest = kit.Button(Glyph.ArrowDown, Of("最新", "Latest"), Of("回到最新消息", "Jump to latest"), Jump, Tone.Accent, 28, 15).Named("Latest");
        _latest.HorizontalAlignment = HorizontalAlignment.Center;
        _latest.VerticalAlignment = VerticalAlignment.Bottom;
        _latest.Margin = new Thickness(0, 0, 0, 5);
        _latest.CornerRadius = new CornerRadius(14);
        _latest.IsVisible = false;
        _empty = new Border { Margin = new Thickness(12, 2), VerticalAlignment = VerticalAlignment.Center };
        Children.AddRange([_scroll, _empty, _latest]);
    }

    public void Reconcile()
    {
        if (_isDisposed) return;
        var chat = _bridge.Current;
        var initial = _chat != chat;
        if (initial)
        {
            Clear();
            _chat = chat;
            _chat.Data.BranchChanged += Changed;
            if (!chat.Data.IsDisposed)
            {
                _presentation = chat.Presentation;
                _presentation.Rows.CollectionChanged += RowsChanged;
                _rowsInvalid = true;
            }
            _follow = true;
        }
        if (_rowsInvalid && _presentation is not null)
        {
            _rowsInvalid = false;
            _projected.Clear();
            _pending.Clear();
            foreach (var row in _presentation.Rows)
            {
                if (row is PendingSteerPresentationRow pending) { _pending.Add(pending); continue; }
                if (!_bridge.Settings.ShowActivities || row is TurnFooterPresentationRow or PendingAssistantPresentationRow ||
                    _presentation.GetUserTurnNode(row) is not { } node) continue;
                if (row is ChatMessagePresentationRow message && (!_bridge.Settings.ShowUserText || message.Node == node ||
                    message.State is not ChatUserState { IsSteered: true })) continue;
                if (!_projected.TryGetValue(node, out var group)) _projected[node] = group = [];
                group.Add(row);
            }
        }
        var turns = chat.Data.SelectedTurns;
        var count = Math.Min(turns.Count, _bridge.Settings.TurnCount);
        var shown = new ChatTurn[count];
        for (var i = 0; i < count; i++) shown[i] = turns[turns.Count - count + i];
        foreach (var old in _views.Keys.Where(t => !shown.Contains(t)).ToArray())
        {
            old.Invalidated -= Changed;
            var view = _views[old];
            _views.Remove(old);
            _stack.Children.Remove(view);
            view.Dispose();
        }
        var added = false;
        for (var index = 0; index < count; index++)
        {
            var turn = shown[index];
            if (!_views.TryGetValue(turn, out var view))
            {
                turn.Invalidated += Changed;
                view = new TurnView(_bridge, _kit, _copy, _quote);
                _views.Add(turn, view);
                _stack.Children.Insert(index, view);
                if (!initial && _bridge.Settings.HasMessageMotion) _kit.Motion.Enter(view, 5, duration: 175);
                added = true;
            }
            else if (_stack.Children[index] != view)
            {
                _stack.Children.Remove(view);
                _stack.Children.Insert(index, view);
            }
            view.Display(turn, index == count - 1 && chat.IsBusy, _projected.GetValueOrDefault(turn.UserNode));
        }
        _steers.Refresh(chat, _pending, _views.Values);
        if (_steers.Children.Count == 0) _stack.Children.Remove(_steers);
        else if (_steers.Parent is null) _stack.Children.Add(_steers);
        _empty.IsVisible = count == 0 && _steers.Children.Count == 0;
        if (_empty.IsVisible) ShowEmpty(chat);
        if (initial || added && _follow) ScheduleEnd();
    }

    private void ShowEmpty(RootChatContext chat)
    {
        var attachment = chat.Input.ActiveDraft.AttachmentsSource.Items.LastOrDefault();
        if (_empty.Child is not null && ReferenceEquals(_empty.Tag, attachment)) return;
        _empty.Tag = attachment;
        var title = attachment switch
        {
            TextSelectionAttachment => Of("想了解这段话的什么？", "What would you like to know?"),
            FileAttachment { IsImage: true } => Of("图片已就位", "Image attached"),
            not null => Of("已附加到草稿", "Attached to your draft"),
            _ => Of("有想法，随时问", "What’s on your mind?")
        };
        var help = attachment switch
        {
            TextSelectionAttachment text => text.Text,
            FileAttachment { IsImage: true } => Of("核对下方图片，写下想问的问题。", "Check the image below and add a question."),
            not null => Of("检查附件，准备好后再发送。", "Review it below before sending."),
            _ => Of("输入问题，或从附件菜单添加一张截图。", "Ask a question or add a screenshot below.")
        };
        var summary = _kit.Text(Short(help, 185), 12.5, _kit.Muted, wrap: true);
        summary.MaxLines = 2;
        summary.TextTrimming = TextTrimming.CharacterEllipsis;
        var glyph = attachment switch { FileAttachment => Glyph.Photo, ModAttachment mod => mod.Icon, null => Glyph.Sparkles, _ => Glyph.Quote };
        var crest = new Border { CornerRadius = new CornerRadius(13), Background = _kit.Tint, Width = 40, Height = 40,
            Child = _kit.Icon(glyph, 22, _kit.Accent), VerticalAlignment = VerticalAlignment.Center };
        _empty.Child = Columns("Auto,*", 12, crest, Col(3, _kit.Text(title, 15, _kit.Ink, FontWeight.SemiBold), summary));
    }

    private void RowsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args)
    {
        _rowsInvalid = true;
        Changed(sender, args);
    }

    private void Changed(object? sender, EventArgs args)
    {
        if (Interlocked.Exchange(ref _queued, 1) != 0) return;
        Dispatcher.UIThread.Post(() =>
        {
            Interlocked.Exchange(ref _queued, 0);
            if (!_isDisposed) Reconcile();
        }, DispatcherPriority.Background);
    }

    private void Wheel(object? sender, PointerWheelEventArgs args)
    {
        if (args.Delta.Y > 0 && _scroll.Offset.Y > 0) _follow = false;
    }

    private void ContentChanged(object? sender, SizeChangedEventArgs args) => ExtentChanged?.Invoke();

    private void ScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        var remaining = _scroll.Extent.Height - _scroll.Offset.Y - _scroll.Viewport.Height;
        var layout = Math.Abs(e.ExtentDelta.Y) > .01 || Math.Abs(e.ViewportDelta.Y) > .01;
        if (layout)
        {
            ExtentChanged?.Invoke();
            if (_follow && _bridge.Settings.IsFollowEnabled && remaining > 1) ScheduleEnd();
        }
        else if (e.OffsetDelta.Y < -.1 && remaining > 10) _follow = false;
        if (remaining <= 10) _follow = true;
        _latest.IsVisible = remaining > 36 && (!_follow || !_bridge.Settings.IsFollowEnabled);
    }

    private void ScheduleEnd()
    {
        if (_scheduled) return;
        _scheduled = true;
        Dispatcher.UIThread.Post(() =>
        {
            _scheduled = false;
            if (!_isDisposed && _follow) _scroll.ScrollToEnd();
        }, DispatcherPriority.Loaded);
    }

    public void Jump() { _follow = true; _scroll.ScrollToEnd(); }

    private void Clear()
    {
        if (_chat is not null) _chat.Data.BranchChanged -= Changed;
        if (_presentation is not null) _presentation.Rows.CollectionChanged -= RowsChanged;
        _presentation = null;
        _pending.Clear();
        _steers.Clear();
        _projected.Clear();
        _chat = null;
        foreach (var (turn, view) in _views)
        {
            turn.Invalidated -= Changed;
            view.Dispose();
        }
        _views.Clear();
        _stack.Children.Clear();
        _empty.Tag = null;
        _empty.Child = null;
    }

    public void Dispose()
    {
        _isDisposed = true;
        _stack.SizeChanged -= ContentChanged;
        _scroll.ScrollChanged -= ScrollChanged;
        _scroll.RemoveHandler(PointerWheelChangedEvent, Wheel);
        Clear();
        // A desktop theme may retain the last scrollbar template through shared grid
        // definitions. Sever both directions even if its framework ScrollViewer survives.
        _scroll.Content = null;
        _scroll.ClearValue(KeyboardNavigation.TabOnceActiveElementProperty);
        Children.Clear();
    }

    internal static string Short(string value, int max)
    {
        if (value.Length <= max) return value;
        return value[..(char.IsHighSurrogate(value[max - 1]) ? max - 1 : max)] + "…";
    }
}

internal sealed class TurnView : StackPanel, IDisposable
{
    private readonly ChatBridge _bridge;
    private readonly Kit _kit;
    private readonly Border _question = new();
    private readonly StackPanel _replies = Col(4);
    private readonly StackPanel _figures = Col(6);
    private readonly StackPanel _actions;
    private readonly ReplyChoices _choices;
    private readonly Button _details, _copy, _quote, _pin;
    private readonly Signal _signal;
    private readonly TextBlock _state;
    private readonly List<BufferedMarkdownRenderer> _renderers = [];
    private readonly List<Control> _plainSteers = [];
    private TurnContent? _content;
    private ActivityFeed? _activity;
    private long _version = -1;
    private bool _live;

    public TurnView(ChatBridge bridge, Kit kit, Action<string> copy, Action<string> quote)
    {
        _bridge = bridge;
        _kit = kit;
        var compact = bridge.Settings.Density == DensityChoice.Compact;
        Spacing = compact ? 5 : 9;
        _question.Named("Question");
        _copy = kit.Button(Glyph.Copy, null, Of("复制回答", "Copy reply"), () => copy(_content?.Answer() ?? ""), height: 26, iconSize: 15).Named("Copy");
        _quote = kit.Button(Glyph.Quote, null, Of("引用到草稿", "Quote in draft"), () => quote(_content?.Answer() ?? ""), height: 26, iconSize: 15).Named("Quote");
        _details = kit.Button(Glyph.ArrowUpRight, Of("查看详情", "Details"), Of("展开查看完整记录", "Show full conversation"),
            () => bridge.Run(Intent.Full), Tone.Soft, 25, 14).Named("Details");
        _state = kit.Text(null, 12, kit.Muted, wrap: true);
        _state.MaxLines = 3;
        _state.TextTrimming = TextTrimming.CharacterEllipsis;
        _signal = new Signal(kit);
        _choices = new ReplyChoices(bridge, kit);
        _pin = kit.Button(Glyph.Pin, null, Of("用帧贴固定回答正文", "Pin the answer with Framelet"), PinReply, height: 26, iconSize: 15).Named("PinReply");
        _actions = Row(3, _choices, _copy, _quote, _pin, _details);
        var status = Columns("Auto,*", 4, _signal, _state);
        Children.AddRange([_question, _replies, _figures, status, _actions]);
        _status = status;
    }

    private readonly Grid _status;

    public void Display(ChatTurn turn, bool live, List<ChatPresentationRow>? projection)
    {
        var rich = projection is not null && projection.Any(row => row is ActivityItemPresentationRow or ActivityGroupPresentationRow
            or ProcessSummaryPresentationRow or AssistantImageOutputPresentationRow or AssistantErrorPresentationRow or AssistantCanceledPresentationRow);
        if (rich)
        {
            if (_activity is null)
            {
                _activity = new ActivityFeed(_bridge);
                Children.Insert(1, _activity);
                _version = -1;
            }
            _activity.Show(projection!);
        }
        else if (_activity is not null)
        {
            Children.Remove(_activity);
            _activity.Dispose();
            _activity = null;
            _version = -1;
        }
        var revision = turn.Revision;
        if (_version == revision && _live == live && _content is not null)
        {
            UpdateActions(turn, _content);
            return;
        }
        _version = revision;
        _live = live;
        var next = TurnContent.Read(turn);
        if (_content?.Question != next.Question || !_content.Attachments.SequenceEqual(next.Attachments)) MakeQuestion(next);
        if (_content is null || !_content.Images.SequenceEqual(next.Images) || !rich && _figures.Children.Count == 0 && next.Images.Count > 0)
        {
            _figures.Children.Clear();
            if (!rich) foreach (var file in next.Images.Take(3)) _figures.Children.Add(new AttachmentImage(file, 220));
        }
        _figures.IsVisible = !rich && _figures.Children.Count > 0;
        var plainCount = rich ? 0 : next.Replies.Count;
        for (var i = 0; i < plainCount; i++)
        {
            if (_renderers.Count == i)
            {
                var renderer = new BufferedMarkdownRenderer
                {
                    FontSize = _bridge.Settings.TextSize, Foreground = _kit.Ink, AllowLocalLinks = false,
                    HorizontalAlignment = HorizontalAlignment.Stretch, ClipToBounds = true
                };
                // Reopening a folded sheet must not replay the reveal of settled text.
                var animate = live && _bridge.Settings.HasMessageMotion && _kit.Motion.Mode == MotionChoice.Full;
                renderer.StreamingRevealDuration = TimeSpan.FromMilliseconds(animate ? 128 : 0);
                renderer.StreamingRevealRiseDuration = TimeSpan.FromMilliseconds(animate ? 176 : 0);
                renderer.StreamingRevealOffset = animate ? 1.8 : 0;
                if (!animate) renderer.StreamingRevealMode = LiveMarkdown.Avalonia.MarkdownStreamingRevealMode.None;
                _renderers.Add(renderer);
                _replies.Children.Add(renderer);
            }
            if (_renderers[i].Source != next.Replies[i]) _renderers[i].Source = next.Replies[i];
        }
        while (_renderers.Count > plainCount)
        {
            var last = _renderers[^1];
            last.Source = null;
            _replies.Children.Remove(last);
            _renderers.RemoveAt(_renderers.Count - 1);
        }
        // Without the native activity timeline, place each intervention between the original
        // answer spans. It must never become part of Copy, Quote or Pin reply.
        if (!rich && _bridge.Settings.ShowUserText && next.Steers.Count > 0)
        {
            if (_plainSteers.Count == 0 || _content is null || !_content.Steers.SequenceEqual(next.Steers))
            {
                ClearSteers();
                foreach (var steer in next.Steers)
                {
                    var item = SteerTrail.Message(_bridge, _kit, steer.Message, Of("已引导", "Steered")).Named("Steer.Delivered");
                    _replies.Children.Insert(steer.BeforeReply + _plainSteers.Count, item);
                    _plainSteers.Add(item);
                }
            }
        }
        else ClearSteers();
        _replies.IsVisible = _replies.Children.Count > 0;
        var busy = live || next.IsBusy;
        var hasError = !string.IsNullOrEmpty(next.Error);
        _state.Text = hasError ? next.Error : next.IsCanceled ? Of("已停止", "Stopped") : next.IsIncomplete ? Of("完整聊天中可载入这段记录", "Open full chat to load this turn") :
            busy ? next.HasTools ? Of("正在使用工具", "Using tools") : next.HasReasoning && next.Replies.Count == 0 ? Of("正在思考", "Thinking") : Of("正在回复", "Responding") :
            next.Replies.Count == 0 && next.Images.Count == 0 ? Of("在完整聊天里查看进度", "See progress in full chat") : null;
        _state.Foreground = hasError ? _kit.Danger : _kit.Muted;
        _signal.IsVisible = busy && !rich;
        _signal.Update(busy && !rich, hasError, _bridge.Settings.HasActivityMotion);
        _status.IsVisible = !rich && !string.IsNullOrEmpty(_state.Text);
        _copy.IsVisible = _quote.IsVisible = _bridge.Settings.HasTurnActions && next.Replies.Count > 0;
        _details.IsVisible = next.IsIncomplete || !rich && (hasError || next.HasTools || next.Images.Count > 0 || next.Replies.Count == 0 && !busy);
        _content = next;
        UpdateActions(turn, next);
    }

    private void PinReply()
    {
        if (!_pin.IsEffectivelyVisible || _content is not { } content || _bridge.Current.IsBusy || !_bridge.FrameAction("can-pin-reply")) return;
        var received = false;
        try
        {
            WeakReferenceMessenger.Default.Send(Tuple.Create(_bridge.Current.Data.Metadata.Id, content.Id,
                new Action(() => received = true)), "posyra.framelet/pin-reply/v1");
        }
        catch (Exception error) when (error is not OutOfMemoryException) { /* Independent hot unload. */ }
        if (!received) _pin.IsVisible = false;
    }

    private void UpdateActions(ChatTurn turn, TurnContent next)
    {
        _choices.Update(turn, next);
        _pin.IsVisible = _copy.IsVisible && !_bridge.Current.IsBusy && !next.IsBusy && !next.IsCanceled &&
            _bridge.FrameAction("can-pin-reply") && _bridge.Current.Presentation.Rows.OfType<AssistantTextOutputPresentationRow>()
                .Any(row => row.IsFinal && _bridge.Current.Presentation.GetUserTurnNode(row) == turn.UserNode);
        _actions.IsVisible = _copy.IsVisible || _details.IsVisible || _choices.IsVisible;
    }

    public bool ShowsSteer(UserChatMessage message) => _activity is not null ? _activity.ShowsSteer(message) :
        _plainSteers.Count != 0 && _content?.Steers.Any(steer => ReferenceEquals(steer.Message, message)) == true;

    private void ClearSteers()
    {
        foreach (var item in _plainSteers) _replies.Children.Remove(item);
        _plainSteers.Clear();
    }

    private void MakeQuestion(TurnContent content) => FillQuestion(_question, _bridge.Settings, _kit, content.Question, content.Attachments);

    internal static void FillQuestion(Border question, ChatletSettings settings, Kit kit, string text, IReadOnlyList<ChatAttachment> attachments)
    {
        question.IsVisible = settings.ShowUserText && (text.Length > 0 || attachments.Count > 0);
        if (!question.IsVisible) { question.Child = null; return; }
        question.HorizontalAlignment = HorizontalAlignment.Right;
        question.Background = kit.Tint;
        question.Margin = new Thickness(24, 0, 0, 0);
        question.CornerRadius = new CornerRadius(15, 15, 6, 15);
        var compact = settings.Density == DensityChoice.Compact;
        var body = Col(compact ? 5 : 7);
        var singleImage = attachments is [FileAttachment { IsImage: true }];
        question.Padding = attachments.Count == 0 ? compact ? new Thickness(11, 6) : new Thickness(13, 8) : new Thickness(5);
        if (attachments.Count > 0)
        {
            var items = new WrapPanel { ItemSpacing = 5, LineSpacing = 5, HorizontalAlignment = HorizontalAlignment.Right };
            void AddTiles(bool all)
            {
                items.Children.Clear();
                foreach (var attachment in attachments.Take(all ? attachments.Count : 3))
                    items.Children.Add(new AttachmentTile(kit, attachment, large: singleImage));
                if (attachments.Count <= 3) return;
                var rest = all ? Of("收起", "Less") : $"+{attachments.Count - 3}";
                items.Children.Add(kit.Button(null, rest, all ? Of("收起附件", "Collapse attachments") : Of("查看全部附件", "Show all attachments"),
                    () => AddTiles(!all), Tone.Soft, 34).Named("Message.MoreAttachments"));
            }
            AddTiles(false);
            body.Children.Add(items);
        }
        if (text.Length > 0)
        {
            var size = Math.Max(13, settings.TextSize - 1);
            var prompt = kit.Text(Transcript.Short(text, 800), size, kit.Ink, wrap: true);
            prompt.LineHeight = Math.Ceiling(size * 1.42);
            if (attachments.Count != 0) prompt.Margin = new Thickness(6, 0, 6, compact ? 2 : 4);
            prompt.MaxLines = 5;
            prompt.TextTrimming = TextTrimming.CharacterEllipsis;
            body.Children.Add(prompt);
        }
        question.Child = body;
    }

    public void Dispose()
    {
        _signal.Pause();
        _choices.Clear();
        _activity?.Dispose();
        _activity = null;
        foreach (var renderer in _renderers) renderer.Source = null;
        _content = null;
    }
}

/// <summary>The host supplies and owns this bitmap. Never open arbitrary paths or dispose a shared preview.</summary>
internal sealed class AttachmentImage : Border
{
    private readonly FileAttachment _file;
    private readonly Image _image = new() { Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Right };
    public AttachmentImage(FileAttachment file, double height)
    {
        _file = file;
        MaxHeight = height;
        MaxWidth = Math.Min(360, height * 2.6);
        HorizontalAlignment = HorizontalAlignment.Right;
        ClipToBounds = true;
        CornerRadius = new CornerRadius(8);
        Child = _image;
        AttachedToVisualTree += (_, _) => { _file.PropertyChanged += Change; _image.Source = _file.Image; };
        DetachedFromVisualTree += (_, _) => { _file.PropertyChanged -= Change; _image.Source = null; };
    }

    private void Change(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(FileAttachment.Image)) return;
        Dispatcher.UIThread.Post(() => { if (this.IsAttachedToVisualTree()) _image.Source = _file.Image; });
    }
}
