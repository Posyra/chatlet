using System.ComponentModel;
using System.Runtime.Loader;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Interop;
using Everywhere.Configuration;
using Everywhere.Chat;
using Everywhere.ProcessIsolation.Automation;
using Everywhere.Storage;
using Everywhere.Messages;
using Everywhere.Modding.DevHost;
using Everywhere.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Platform;
using Posyra.Chatlet.Ui;
using Posyra.Chatlet.Views;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Services;

/// <summary>One controller per activation. Manual presentation requests always supersede deferred automatic reveals.</summary>
internal sealed partial class ChatSession : IDisposable
{
    public ChatBridge Bridge { get; }
    public Shortcuts Keys { get; }
    public Task Completion { get; private set; } = Task.CompletedTask;
    public event Action? Changed;
    private readonly ChatWindow _host;
    private readonly ChatletSettings _s;
    private readonly IWindowHelper _windows;
    private readonly ILogger _logger;
    private readonly SceneTracker _tracker;
    private ClientTheme? _clientTheme;
    private readonly HostTransition _transition;
    private readonly bool _isolated;
    private Button? _button;
    private StackPanel? _tools;
    private FloatingChat? _shell;
    private bool _disposed, _internal, _queued, _explicit, _updatePosted, _styleDirty;
    private long _activationUntil;
    private int _revision;
    private Task _retention = Task.CompletedTask;
    private ViewChoice? _suspended;
    private ChatTextEditor? _nativeEditor;
    private bool _captureSuppressed, _returning;

    public ChatSession(IServiceProvider services, ChatletSettings settings, Func<string, bool> available, ILogger logger)
    {
        _host = services.GetRequiredService<ChatWindow>();
        _s = settings;
        _logger = logger;
        _windows = services.GetRequiredService<IWindowHelper>();
        _picker = services.GetRequiredService<IScreenSelectionService>();
        _visual = services.GetRequiredService<ChatVisualService>();
        _blobs = services.GetRequiredService<IBlobStorage>();
        _isolated = services.GetService<ModDevHostRuntimeOptions>() is { IsDevHost: true } or { IsHeadless: true } ||
            Application.Current?.ApplicationLifetime is not Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime;
        _transition = new HostTransition(_host);
        Bridge = new ChatBridge(_host, settings, available, Run)
        {
            InputWatcher = _isolated ? null : services.GetService<IOverlayInputWatcher>(),
            PointerPressed = _isolated ? static () => null : PointerLocation.IsPressed
        };
        _tracker = new SceneTracker(Bridge);
        _tracker.Changed += ChatChanged;
        _tracker.Added += Added;
        _tracker.CaptureStarted += CaptureStarted;
        _tracker.CaptureEnded += CaptureEnded;
        Keys = new Shortcuts(services, settings, Global);
        Keys.Changed += Notify;
    }

    public void Start()
    {
        RegisterCompanions();
        _host.Opened += Opened;
        _host.Loaded += Loaded;
        _host.PropertyChanged += Visibility;
        _host.AddHandler(InputElement.KeyDownEvent, HostKeyDown, RoutingStrategies.Tunnel);
        _s.PropertyChanged += SettingsChanged;
        _clientTheme = new ClientTheme();
        WeakReferenceMessenger.Default.Register<ChatSession, CloakChatWindowMessage>(this,
            static (session, e) => session.OnUi(() => session.Cloaked(e.IsCloaked)));
        WeakReferenceMessenger.Default.Register<ChatSession, ActivateChatSessionMessage>(this,
            static (session, _) => session.OnUi(session.Activation));
        WeakReferenceMessenger.Default.Register<ChatSession, ApplicationMessage>(this, static (session, message) =>
        {
            if (message is ShowWindowMessage { Name: ShowWindowMessage.ChatWindow }) session.OnUi(session.TrayReveal);
        });
        Mount();
    }

    private void OnUi(Action action)
    {
        if (_disposed) return;
        if (Dispatcher.UIThread.CheckAccess()) action();
        else Dispatcher.UIThread.Post(() => { if (!_disposed) action(); });
    }

    private void Opened(object? sender, EventArgs args) => Mount();
    private void Loaded(object? sender, RoutedEventArgs args) => Mount();
    private void Notify() => Changed?.Invoke();
    private void ButtonPressed(object? sender, RoutedEventArgs args) => Run(Intent.Expand);

    private void Mount()
    {
        if (_disposed) return;
        ObserveEditor(Bridge.FullEditor);
        var tools = _host.FindControl<ToggleButton>("HistoryButton")?.Parent?.Parent as StackPanel;
        if (_button is not null && _tools == tools && _s.HasTitleButton && _button.Parent == tools) return;
        Unmount();
        if (!_s.HasTitleButton || tools is null) return;
        var button = new Button { Name = "ChatletOpen", Padding = default, Content = new Tabler.Avalonia.TablerIcon { Kind = Tabler.Avalonia.TablerIconKind.ArrowsMinimize, Size = 16 },
            FlowDirection = Avalonia.Media.FlowDirection.LeftToRight, Focusable = false, Width = 28, Height = 28 };
        button.Classes.Add("TitleBar");
        AutomationProperties.SetName(button, Of("切换至浮语气泡", "Switch to Chatlet"));
        WindowDecorationProperties.SetElementRole(button, WindowDecorationsElementRole.User);
        HintTip.Set(button, Of("切换至气泡", "Switch to bubble") + (Shortcuts.Parse(_s.ToggleKey) is { } key ? $"  {key}" : ""));
        button.Click += ButtonPressed;
        _tools = tools;
        _button = button;
        // Keep the reciprocal zoom actions adjacent to the pin on both surfaces.
        var pin = tools.Children.OfType<ToggleButton>().LastOrDefault();
        tools.Children.Insert(pin is null ? 0 : tools.Children.IndexOf(pin) + 1, button);
    }

    private void ObserveEditor(ChatTextEditor? editor)
    {
        if (editor == _nativeEditor) return;
        _nativeEditor?.RemoveHandler(TextBox.TextChangedEvent, MirrorChanged);
        _nativeEditor = editor;
        editor?.AddHandler(TextBox.TextChangedEvent, MirrorChanged, RoutingStrategies.Bubble);
    }

    // The editor has already published Text to the shared draft. Only the secondary
    // pin-on-input notification would reveal the hidden host, even on a capsule.
    private void MirrorChanged(object? sender, TextChangedEventArgs e)
    {
        if (!_disposed && !_host.IsVisible && e.Source == _nativeEditor && _host.IsWindowPinned == false &&
            (_shell?.IsOpen == true || _localCapture is not null || _suspended.HasValue) &&
            Bridge.Model.Settings.ChatWindow.WindowPinMode is ChatWindowPinMode.PinOnInput or ChatWindowPinMode.TopmostOnInput)
            e.Handled = true;
    }

    private void Unmount()
    {
        if (_button is null) return;
        _button.Click -= ButtonPressed;
        HintTip.Release(_button);
        _tools?.Children.Remove(_button);
        _button.Content = null;
        _button = null;
        _tools = null;
    }

    private void HostKeyDown(object? sender, KeyEventArgs args)
    {
        if (_disposed || args.Handled || !_host.IsVisible || _host.FindControl<ChatInputArea>("ChatInputArea")?.GetVisualDescendants()
            .OfType<ChatTextEditor>().Any(text => text.IsComposing) == true) return;
        if (Shortcuts.Match(args, _s.ToggleKey)) Run(Intent.Expand);
        else if (Shortcuts.Match(args, _s.FoldKey)) Run(Intent.Fold);
        else return;
        args.Handled = true;
    }

    private void Global()
    {
        if (_disposed || _shell?.IsComposing == true) return;
        Run(_shell is { IsOpen: true, Mode: ViewChoice.Bubble, IsActive: true } ? Intent.Fold : Intent.Expand);
    }

    private void SettingsChanged(object? sender, PropertyChangedEventArgs args)
    {
        var name = args.PropertyName;
        if (name is nameof(_s.SavedPosition) or nameof(_s.ManualView)) return;
        OnUi(() =>
        {
            if (name == nameof(_s.UseInlineRequests)) ChatChanged();
            if (name == nameof(_s.ShouldRememberPosition) && !_s.ShouldRememberPosition) _s.SavedPosition = string.Empty;
            if (name is nameof(_s.ToggleKey) or nameof(_s.FoldKey) or nameof(_s.GlobalKey)) Keys.Schedule();
            if (name is nameof(_s.HasTitleButton) or nameof(_s.ToggleKey)) { Unmount(); Mount(); }
            if (name is nameof(_s.Theme) or nameof(_s.Motion) or nameof(_s.Palette) or nameof(_s.TextSize) or nameof(_s.Density) or
                nameof(_s.HasMessageMotion) or nameof(_s.HasAttachmentMenu) or nameof(_s.HasAssistantPicker) or nameof(_s.HasTurnActions) or
                nameof(_s.HasQuickPrompts) or nameof(_s.ShowActivities) or nameof(_s.HasContextMeter) or nameof(_s.HasInlineInsights) or nameof(_s.HasShadow) or nameof(_s.ShowUserText)) _styleDirty = true;
            QueueUpdate();
        });
    }

    private void QueueUpdate()
    {
        if (_disposed || _updatePosted) return;
        _updatePosted = true;
        Dispatcher.UIThread.Post(() =>
        {
            _updatePosted = false;
            if (_disposed) return;
            if (_styleDirty) _shell?.Rebuild();
            _styleDirty = false;
            _shell?.UpdateSettings();
            Notify();
        }, DispatcherPriority.Background);
    }

    public void Relocalize()
    {
        if (_disposed) return;
        Unmount(); Mount();
        Keys.Schedule();
        _styleDirty = true;
        QueueUpdate();
    }

    private void ChatChanged()
    {
        if (_disposed || _shell?.IsOpen != true) return;
        // Host-only states are announced in the bubble. Switching surfaces always
        // remains a deliberate action, including when an approval arrives mid-draft.
        _shell.Refresh();
    }

    private void Run(Intent action)
    {
        if (_disposed) return;
        using var framework = AssemblyLoadContext.EnterContextualReflection(null);
        if (action is Intent.File or Intent.Image)
        {
            _shell?.PickFiles(action == Intent.Image);
            return;
        }
        if (action is not (Intent.Settings or Intent.Framelet) && _shell?.IsComposing == true) return;
        try
        {
            if (_host.IsVisible && _shell is { IsOpen: false, IsVisible: true } retiring)
            {
                // A repeated request must not cancel the last rendered-frame callback.
                if (action == Intent.Full) return;
                if (action is Intent.History or Intent.Insights) { OpenDrawer(action == Intent.Insights); return; }
                if (action == Intent.Hide) HideHost();
                else if (action is not (Intent.Expand or Intent.Fold or Intent.Reset or Intent.New)) retiring.Dismiss(false);
            }
            // A second compact action can arrive before the main window finishes fading out.
            // Keep the pending hide unless the second action explicitly returns to full chat.
            if (action is not (Intent.Full or Intent.History or Intent.Insights)) _transition.FinishExit();
            CancelPending();
            _tracker.Consume();
            switch (action)
            {
                case Intent.Full: Native(true); break;
                case Intent.History:
                    Native(true);
                    OpenDrawer(false);
                    break;
                case Intent.Insights:
                    Native(true);
                    OpenDrawer(true);
                    break;
                case Intent.AutoFold: Compact(ViewChoice.Capsule, false, null, false); break;
                case Intent.Fold: Compact(ViewChoice.Capsule, true, null); break;
                case Intent.Expand: Compact(ViewChoice.Bubble, true, null); break;
                case Intent.Hide: _transition.Reset(); _shell?.Dismiss(true); break;
                case Intent.Reset:
                    _s.SavedPosition = string.Empty;
                    Compact(_shell?.Mode ?? ViewChoice.Bubble, false, AnchorChoice.Center);
                    break;
                case Intent.Settings: ChatBridge.Navigate(MainViewNavigateMessage.ToMod("posyra.chatlet")); break;
                case Intent.Framelet:
                    if (Bridge.HasFramelet) ChatBridge.Navigate(ChatBridge.FrameletId);
                    break;
                case Intent.SwitchSession:
                    if (Bridge.CanSwitchSession) _retention = SwitchSessionAsync();
                    break;
                case Intent.New:
                    if (!Bridge.Manager.CaptureNavigationSnapshot().WasSwitching)
                    {
                        Bridge.Manager.CreateChat(false);
                        Compact(ViewChoice.Bubble, true, null);
                    }
                    break;
                case Intent.Pick:
                case Intent.Screenshot:
                    StartCapture(action);
                    break;
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException) { Fallback(ex); }
    }

    private async Task SwitchSessionAsync()
    {
        var chat = Bridge.Current;
        var temporary = !chat.Data.Metadata.IsTemporary;
        Bridge.SwitchingSession = true;
        try
        {
            _shell?.Refresh();
            if (temporary && chat.Data.HasHistory)
            {
                // Retiring an existing persisted branch would hide its history. Start a
                // clean temporary conversation, retaining even the old unsent draft.
                chat = Bridge.Manager.CreateChat(true);
            }
            else
            {
                var command = Bridge.Model.SetTemporaryChatCommand;
                if (command.CanExecute(temporary)) await command.ExecuteAsync(temporary);
            }
            if (_disposed || chat != Bridge.Current) return;
            _shell?.Message(chat.Data.Metadata.IsTemporary != temporary ? Of("会话状态未变更", "Conversation unchanged") :
                temporary ? Of("已切换到临时会话", "Temporary chat") : Of("已切换到持久会话", "Chat history enabled"));
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _logger.LogWarning("Conversation mode unavailable ({ErrorType}).", error.GetType().Name);
            if (!_disposed && chat == Bridge.Current) _shell?.Message(Of("无法切换会话，请稍后重试", "Couldn’t switch. Try again later."));
        }
        finally
        {
            Bridge.SwitchingSession = false;
            if (!_disposed) _shell?.Refresh();
        }
    }

    private void OpenDrawer(bool insights)
    {
        var revision = _revision;
        Dispatcher.UIThread.Post(() =>
        {
            if (_disposed || !_host.IsVisible || revision != _revision) return;
            if (insights)
            {
                if (!Bridge.OpenInsights() && Bridge.HasInsights) ChatBridge.Navigate(MainViewNavigateMessage.ToMod(ChatBridge.InsightsId));
                return;
            }
            var history = _host.FindControl<ToggleButton>("HistoryButton");
            _host.ViewModel.PersistentState.IsChatWindowHistoryOpened = true;
            history?.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }, DispatcherPriority.Loaded);
    }

    private void Compact(ViewChoice mode, bool manual, AnchorChoice? anchor, bool activate = true, bool resume = false)
    {
        if (_windows.AnyModelDialogOpened(_host)) return;
        if (Bridge.NeedsFull && _host.IsVisible && _shell?.IsOpen != true && !resume) return;
        ObserveEditor(Bridge.FullEditor);
        var showing = _host.IsVisible;
        var reopen = _shell?.IsOpen != true;
        if (manual && showing && reopen) Bridge.Bookmark.Save(Bridge.Current.Input.ActiveDraft, Bridge.FullEditor);
        _shell ??= new FloatingChat(Bridge);
        resume |= manual && reopen && showing && anchor is null && _s.ManualAnchor == AnchorChoice.Last &&
            _s.ShouldRememberPosition && _shell.CanResume;
        var placement = anchor ?? (reopen ? _s.ManualAnchor : null);
        var pointer = !_isolated && !resume && placement is AnchorChoice.Pointer or AnchorChoice.Last ? PointerLocation.Read() : null;
        if (manual) _s.ManualView = mode;
        var motion = MotionPreference.Resolve(_s.Motion);
        var preview = manual && showing ? FullPreview.Capture(_host, motion) : null;
        if (showing && !manual) HideHost();
        try { _shell.Present(mode, placement, pointer, activate, resume: resume, source: preview); }
        catch { preview?.Dispose(); throw; }
        if (showing && manual && _host.IsVisible)
        {
            if (preview is not null) _transition.LeaveAfterPaint(_shell, HideHost);
            else _transition.Fade(false, _s.Duration, motion, HideHost);
        }
        if (activate && mode == ViewChoice.Bubble && !_shell.IsActive) _windows.BringToForeground(_shell);
        Notify();
    }

    private void Native(bool manual)
    {
        if (manual) _s.ManualView = ViewChoice.Full;
        var wasOpen = _shell?.IsOpen == true;
        _transition.Reset();
        _internal = true;
        try
        {
            if (wasOpen && !manual) _shell?.Dismiss(false);
            var motion = MotionPreference.Resolve(_s.Motion);
            if (wasOpen && manual)
            {
                _shell?.PrepareForFullChat();
                if (motion != MotionChoice.Off) _transition.Mask();
            }
            ShowHost();
            if (wasOpen && manual)
            {
                var preview = FullPreview.Plan(_host, motion);
                if (preview is not null && _shell!.ZoomToHost(preview, _transition))
                    _transition.PreparePreview(preview);
                else
                {
                    _shell?.Dismiss(true);
                    _transition.Fade(true, _s.Duration, motion);
                }
            }
            if (wasOpen) Dispatcher.UIThread.Post(() =>
            {
                if (!_disposed && _host.IsVisible && _shell?.IsOpen != true)
                    Bridge.Bookmark.Restore(Bridge.Current.Input.ActiveDraft, Bridge.FullEditor);
            }, DispatcherPriority.Loaded);
        }
        finally { _internal = false; }
        Notify();
    }

    private void ShowHost()
    {
        // Never call ActivateChatWindow here. AlwaysStartNewChat applies to an external
        // activation, not to a change of presentation of the user's existing conversation.
        // A fresh Cloak(false) request would also reset the user's in-session pin override.
        // Use the platform helper to resume the window we hid, preserving its own live state.
        if (_returning || _host.IsVisible) _windows.SetCloaked(_host, false);
        else WeakReferenceMessenger.Default.Send(new CloakChatWindowMessage(false));
        _returning = false;
        if (!_host.IsVisible) _host.Show();
        if (!_host.IsActive) _windows.BringToForeground(_host);
        _host.FindControl<ChatInputArea>("ChatInputArea")?.Focus();
    }

    private void HideHost()
    {
        _returning = true;
        using var cover = Platform.MacPresentation.Cover(_host);
        _windows.SetCloaked(_host, true);
        if (_host.IsVisible) _host.Hide();
    }

    private void Fallback(Exception error)
    {
        _logger.LogWarning("Could not open the compact chat ({ErrorType}). Returning to the host window.", error.GetType().Name);
        _transition.Reset();
        if (!_disposed) Native(false);
    }

    public void Stop(bool exiting)
    {
        if (_disposed) return;
        _disposed = true;
        CancelPending();
        WeakReferenceMessenger.Default.UnregisterAll(this);
        _clientTheme?.Dispose();
        _host.Opened -= Opened;
        _host.Loaded -= Loaded;
        _host.PropertyChanged -= Visibility;
        _host.RemoveHandler(InputElement.KeyDownEvent, HostKeyDown);
        _s.PropertyChanged -= SettingsChanged;
        Keys.Changed -= Notify;
        Keys.Dispose();
        _tracker.Dispose();
        ObserveEditor(null);
        _transition.Dispose();
        Unmount();
        var restore = (_shell?.IsOpen == true || _localCapture is not null) && !exiting;
        _shell?.Dispose();
        Completion = Task.WhenAll(_retention, _captureJob, _shell?.Completion ?? Task.CompletedTask);
        _shell = null;
        if (restore) ShowHost();
    }

    public void Dispose() => Stop(false);
}
