using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.Loader;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Everywhere.Chat;
using Everywhere.ViewModels;
using Posyra.Chatlet.Core;

namespace Posyra.Chatlet.Services;

/// <summary>Observes accepted input only. It neither subscribes to the single-owner selection watcher nor initiates captures.</summary>
internal sealed class SceneTracker : IDisposable
{
    public event Action? Changed;
    public event Action<Scene>? Added;
    public event Action<CaptureKind>? CaptureStarted;
    public event Action<Scene?>? CaptureEnded;
    public CaptureKind Capture { get; private set; }
    private readonly ChatBridge _bridge;
    private readonly HashSet<ChatAttachment> _known = new(ReferenceEqualityComparer.Instance);
    private RootChatContext _chat;
    private ChatInputDraft _draft;
    private Guid? _seen;
    private ChatAttachment? _incoming;
    private Scene? _candidate;
    private long _addedAt;
    private int _queued;
    private bool _disposed;

    public SceneTracker(ChatBridge bridge)
    {
        _bridge = bridge;
        _chat = bridge.Current;
        _draft = _chat.Input.ActiveDraft;
        if (bridge.Manager is INotifyPropertyChanged manager) manager.PropertyChanged += Navigated;
        bridge.Model.PropertyChanged += ModelChanged;
        bridge.Model.TakeScreenshotCommand.PropertyChanged += Capturing;
        bridge.Model.PickVisualElementCommand.PropertyChanged += Capturing;
        Subscribe();
    }

    private void Subscribe()
    {
        _seen = _chat.Data.SelectedTurns.LastOrDefault()?.Id;
        _draft = _chat.Input.ActiveDraft;
        _known.UnionWith(_draft.AttachmentsSource.Items);
        _chat.Input.Changed += DraftChanged;
        _chat.Data.BranchChanged += ChangedOffThread;
        _chat.Data.Metadata.PropertyChanged += MetadataChanged;
        _chat.ContextUsage.PropertyChanged += OnState;
        _chat.PendingInputs.WaitingItems.CollectionChanged += CollectionChanged;
        _chat.PendingInputs.QueuedItems.CollectionChanged += CollectionChanged;
        _chat.PendingInputs.DrainStateChanged += Queue;
        _chat.UserInterfaceBroker.TodoItems.CollectionChanged += CollectionChanged;
        _chat.UserInterfaceBroker.ChatPluginUserInterfaceItems.CollectionChanged += CollectionChanged;
        _chat.PropertyChanged += ChatChanged;
    }

    private void Unsubscribe()
    {
        _chat.Input.Changed -= DraftChanged;
        _chat.Data.BranchChanged -= ChangedOffThread;
        _chat.Data.Metadata.PropertyChanged -= MetadataChanged;
        _chat.ContextUsage.PropertyChanged -= OnState;
        _chat.PendingInputs.WaitingItems.CollectionChanged -= CollectionChanged;
        _chat.PendingInputs.QueuedItems.CollectionChanged -= CollectionChanged;
        _chat.PendingInputs.DrainStateChanged -= Queue;
        _chat.UserInterfaceBroker.TodoItems.CollectionChanged -= CollectionChanged;
        _chat.UserInterfaceBroker.ChatPluginUserInterfaceItems.CollectionChanged -= CollectionChanged;
        _chat.PropertyChanged -= ChatChanged;
        _known.Clear();
        Forget();
    }

    private void Navigated(object? sender, PropertyChangedEventArgs e)
    {
        if (_disposed || e.PropertyName != nameof(IChatContextManager.Current)) return;
        if (_chat == _bridge.Current) return;
        Unsubscribe();
        _chat = _bridge.Current;
        Subscribe();
        // Drop stale text and previews synchronously. A queued visual refresh can safely follow.
        Changed?.Invoke();
        Queue();
    }

    private void DraftChanged(object? sender, EventArgs args)
    {
        if (_disposed || sender != _chat.Input) return;
        if (_draft != _chat.Input.ActiveDraft)
        {
            _draft = _chat.Input.ActiveDraft;
            Forget();
            _known.Clear();
            _known.UnionWith(_draft.AttachmentsSource.Items);
        }
        else
        {
            var items = _draft.AttachmentsSource.Items;
            if (_incoming is not null && !items.Contains(_incoming)) Forget();
            if (_known.Count > 0) _known.RemoveWhere(item => !items.Contains(item));
            foreach (var attachment in items)
            {
                if (!_known.Add(attachment) || _chat.Input.Edit is not null) continue;
                var captured = Capture != CaptureKind.None ? Capture : CommandCapture();
                if (Scenes.Attachment(attachment, false, captured) is not { } scene) continue;
                _addedAt = Environment.TickCount64;
                _candidate = scene;
                _incoming = attachment;
                Added?.Invoke(scene);
            }
        }
        Queue();
    }

    public Scene Peek(bool activation, bool explicitReveal)
    {
        var candidate = _chat.Data.SelectedTurns.LastOrDefault()?.UserNode;
        if (explicitReveal && !activation && candidate is { IsMessageLoaded: true, Message: UserChatMessage user } &&
            candidate.Id != _seen && DateTimeOffset.UtcNow - candidate.CreatedAt is { TotalSeconds: >= -1 and < 30 })
        {
            // Toolbar and Framelet handoffs both publish Cloak(false) *after* admission.
            // A message body from a previous open or a history reload is not a new handoff.
            foreach (var attachment in user.Attachments)
                if (Scenes.Attachment(attachment, true) is { } scene && scene is Scene.Selection or Scene.FrameletSend) return scene;
        }
        if (Environment.TickCount64 - _addedAt < 15000 && _candidate is { } draft && _incoming is not null &&
            _draft.AttachmentsSource.Items.Contains(_incoming) && (!activation || draft == Scene.Selection || draft == Scene.Element))
            return draft;
        return Scenes.Fallback(activation, _chat.Data.Metadata.IsTemporary, _chat.Data.HasHistory);
    }

    public void Consume()
    {
        _seen = _chat.Data.SelectedTurns.LastOrDefault()?.Id;
        Forget();
    }

    private void Forget() { _candidate = null; _incoming = null; _addedAt = 0; }

    private CaptureKind CommandCapture() => _bridge.Model.TakeScreenshotCommand.IsRunning ? CaptureKind.Screenshot :
        _bridge.Model.PickVisualElementCommand.IsRunning ? CaptureKind.Element : CaptureKind.None;

    private void Capturing(object? sender, PropertyChangedEventArgs args)
    {
        if (_disposed || args.PropertyName != nameof(IAsyncRelayCommand.IsRunning)) return;
        var kind = CommandCapture();
        if (kind == Capture) return;
        if (kind != CaptureKind.None)
        {
            if (Capture != CaptureKind.None) return;
            Capture = kind;
            Forget();
            CaptureStarted?.Invoke(kind);
            return;
        }
        var previous = Capture;
        Capture = CaptureKind.None;
        var scene = previous == CaptureKind.Screenshot ? Scene.Screenshot : Scene.Element;
        var accepted = _candidate == scene && _incoming is not null && _draft.AttachmentsSource.Items.Contains(_incoming);
        CaptureEnded?.Invoke(accepted ? scene : null);
        if (accepted) Consume();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ChatWindowViewModel.CanSendDraft) or nameof(ChatWindowViewModel.ChatInputAreaText) or
            nameof(ChatWindowViewModel.PrimaryComposerMode) or nameof(ChatWindowViewModel.IsBusy) or nameof(ChatWindowViewModel.SelectedStrategy) or
            nameof(ChatWindowViewModel.StrategiesSnapshot) or nameof(ChatWindowViewModel.EditingMessageNode) or nameof(ChatWindowViewModel.CurrentTitleKey)) Queue();
    }

    private void ChatChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ChatContext.IsBusy) or nameof(ChatContext.GenerationContext)) Queue();
    }

    private void MetadataChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(ChatMetadata.Topic) or nameof(ChatMetadata.IsTemporary) or nameof(ChatMetadata.IsArchived)) Queue();
    }

    private void ChangedOffThread(object? sender, EventArgs args) => Queue();
    private void OnState(object? sender, PropertyChangedEventArgs args) => Queue();
    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs args) => Queue();

    private void Queue()
    {
        if (Interlocked.Exchange(ref _queued, 1) != 0) return;
        Dispatcher.UIThread.Post(() =>
        {
            Interlocked.Exchange(ref _queued, 0);
            if (_disposed) return;
            using var framework = AssemblyLoadContext.EnterContextualReflection(null);
            Changed?.Invoke();
        }, DispatcherPriority.Background);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_bridge.Manager is INotifyPropertyChanged manager) manager.PropertyChanged -= Navigated;
        _bridge.Model.PropertyChanged -= ModelChanged;
        _bridge.Model.TakeScreenshotCommand.PropertyChanged -= Capturing;
        _bridge.Model.PickVisualElementCommand.PropertyChanged -= Capturing;
        Unsubscribe();
    }
}
