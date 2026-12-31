using System.Runtime.Loader;
using Avalonia.Controls;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.Views;
using Posyra.Chatlet.Core;

namespace Posyra.Chatlet.Services;

/// <summary>All inter-mod messages are synchronous UI requests. Only platform and host types cross load contexts.</summary>
internal static class Companions
{
    public const string Insights = "posyra.context-insight/surface/v1";
    public const string Framelet = "posyra.framelet/actions/v1";
    public const string OpenSubagent = "posyra.chatlet/open-subagent/v1";
    public const string Present = "posyra.chatlet/present/v1";
    public const string Conceal = "posyra.chatlet/conceal/v1";

    public static bool FrameAction(this ChatBridge bridge, string action)
    {
        if (!bridge.HasFramelet || !bridge.Settings.HasFrameletTools) return false;
        var accepted = false;
        try { WeakReferenceMessenger.Default.Send(Tuple.Create(action, new Action(() => accepted = true)), Framelet); }
        catch (Exception error) when (error is not OutOfMemoryException) { /* A peer may be deactivating. */ }
        return accepted;
    }

    public static (Control Visual, IDisposable Lease)? Insight(this ChatBridge bridge, string target)
    {
        if (!bridge.HasInsights || !bridge.Settings.HasInlineInsights) return null;
        (Control, IDisposable)? result = null;
        try
        {
            WeakReferenceMessenger.Default.Send(Tuple.Create(bridge.Host, target, new Action<Control, IDisposable>((control, lease) =>
            {
                if (result is null && control.Parent is null) result = (control, lease);
                else lease.Dispose();
            })), Insights);
        }
        catch (Exception error) when (error is not OutOfMemoryException) { result?.Item2.Dispose(); return null; }
        return result;
    }
}

internal sealed partial class ChatSession
{
    private (Guid Chat, long Navigation, long Branch)? _insightPath;

    private void RegisterCompanions()
    {
        WeakReferenceMessenger.Default.Register<ChatSession, Tuple<ChatWindow, Guid, Guid, Action>, string>(this, Companions.OpenSubagent,
            static (session, message) => session.OpenInsightSubagent(message.Item1, message.Item2, message.Item3, message.Item4));
        WeakReferenceMessenger.Default.Register<ChatSession, Tuple<Guid, string, Action>, string>(this, Companions.Present,
            static (session, message) => session.FrameletReady(message.Item1, message.Item2, message.Item3));
        WeakReferenceMessenger.Default.Register<ChatSession, Tuple<string, Action<IDisposable>>, string>(this, Companions.Conceal,
            static (session, message) => session.PrepareForFramelet(message.Item1, message.Item2));
    }

    // An inline inspector can outlive a branch change. A feature query captures the path
    // on which it offered the link, without retaining another mod's view or callbacks.
    private void OpenInsightSubagent(ChatWindow host, Guid chatId, Guid agentId, Action accepted)
    {
        if (!Dispatcher.UIThread.CheckAccess() || _disposed || host != _host || !Bridge.HasInsights || !_s.HasInlineInsights ||
            _shell is not { IsOpen: true, Mode: ViewChoice.Bubble, IsComposing: false } || Bridge.HasRequest || Bridge.IsPicking ||
            Bridge.SwitchingSession || _tracker.Capture != CaptureKind.None) return;
        var navigation = Bridge.Manager.CaptureNavigationSnapshot();
        var root = navigation.Context;
        if (navigation.WasSwitching || !root.HasSubagents || root.Data.IsDisposed || root.Data.Metadata.Id != chatId) return;
        var path = (chatId, navigation.Version, root.Data.BranchRevision);
        if (agentId == Guid.Empty)
        {
            _insightPath = path;
            accepted();
            return;
        }
        if (_insightPath != path) return;
        _insightPath = null;
        using var framework = AssemblyLoadContext.EnterContextualReflection(null);
        if (Bridge.OpenSubagent(agentId)) accepted();
    }

    private void FrameletReady(Guid chat, string intent, Action accepted)
    {
        if (!Dispatcher.UIThread.CheckAccess() || _disposed || !Bridge.HasFramelet || _shell?.IsComposing == true ||
            Bridge.Current.Data.Metadata.Id != chat || _tracker.Capture != CaptureKind.None || Bridge.IsPicking) return;
        var scene = intent switch
        {
            "framelet.ask" or "framelet.ask.bubble" or "framelet.ask.capsule" or "framelet.ask.full" => Scene.FrameletSend,
            "framelet.draft" or "framelet.draft.bubble" or "framelet.draft.capsule" or "framelet.draft.full" => Scene.FrameletDraft,
            _ => (Scene?)null
        };
        if (scene is null) return;
        using var framework = AssemblyLoadContext.EnterContextualReflection(null);
        var choice = Bridge.NeedsFull ? ViewChoice.Full : intent.Split('.')[^1] switch
        {
            "bubble" => ViewChoice.Bubble, "full" => ViewChoice.Full, "capsule" => ViewChoice.Capsule,
            _ => _s.Resolve(scene.Value, false)
        };
        // Consume the earlier draft/turn notifications. Showing the native chat first would flash it
        // and could apply the host's external activation policy a second time.
        CancelPending();
        _tracker.Consume();
        try
        {
            if (choice == ViewChoice.Full) Native(false);
            else Compact(choice, false, _shell?.IsOpen == true ? null : _s.Anchor, choice == ViewChoice.Bubble);
            accepted();
        }
        catch (Exception error) when (error is not OutOfMemoryException) { Fallback(error); accepted(); }
    }

    private void PrepareForFramelet(string intent, Action<IDisposable> accepted)
    {
        if (intent is not ("framelet.capture" or "framelet.capture.visible" or "framelet.history") || !Dispatcher.UIThread.CheckAccess() ||
            _disposed || !Bridge.HasFramelet || _shell is not { IsOpen: true } visible || Bridge.IsPicking) return;
        // An unrelated desktop history request must never freeze a background bubble.
        if (intent == "framelet.history" && (visible.Mode != ViewChoice.Bubble || !visible.IsActive)) return;
        _transition.FinishExit();
        if (intent is "framelet.capture.visible" or "framelet.history")
        {
            // A screenshot or history picker must not count as a click outside the floating view.
            // A visible capture never closes/recreates a control or interrupts composition.
            Action finish;
            if (intent == "framelet.history") finish = visible.BeginHistory();
            else { visible.BeginCapture(); finish = visible.EndCapture; }
            var lease = new ResumeLease(() => OnUi(finish));
            try { accepted(lease); }
            catch { lease.Dispose(); throw; }
            return;
        }
        if (visible.IsComposing) return;
        CancelPending();
        var revision = _revision;
        var mode = visible.Mode;
        var chat = Bridge.Current;
        visible.Dismiss(false);
        accepted(new ResumeLease(() => OnUi(() =>
        {
            if (_revision != revision || _host.IsVisible || visible.IsOpen || chat != Bridge.Current) return;
            try { Compact(mode, false, null, activate: false, resume: true); }
            catch (Exception error) when (error is not OutOfMemoryException) { Fallback(error); }
        })));
    }

    private sealed class ResumeLease(Action action) : IDisposable
    {
        private Action? _action = action;
        public void Dispose() => Interlocked.Exchange(ref _action, null)?.Invoke();
    }
}
