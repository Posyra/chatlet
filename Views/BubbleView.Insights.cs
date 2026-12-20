using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

internal sealed partial class BubbleView
{
    private IDisposable? _meterLease, _pageLease;
    private Grid? _details;
    private Guid _insightChat;
    private bool _restoreEditor;

    private void BindInsights()
    {
        WeakReferenceMessenger.Default.Register<BubbleView, string, string>(this, Companions.Insights, static (view, state) =>
        {
            if (view._disposed || !Dispatcher.UIThread.CheckAccess()) return;
            view.ReleaseInsights();
            if (state == "refresh") Dispatcher.UIThread.Post(view.ConnectMeter, DispatcherPriority.Background);
        });
        ConnectMeter();
    }

    private void ConnectMeter()
    {
        if (_disposed || _meterLease is not null || !_settings.HasContextMeter || !_settings.HasInlineInsights || !_bridge.HasInsights) return;
        var target = new Panel { IsHitTestVisible = false }.Named("ProjectedMeter");
        if (_bridge.Extensions?.ProjectMeter(target) is { } projection)
        {
            _meterLease = projection;
            _composer.SetMeter(target);
        }
        else if (_bridge.Insight("meter") is { } legacy)
        {
            _meterLease = legacy.Lease;
            _composer.SetMeter(legacy.Visual);
        }
        Reflow();
    }

    private void ReleaseInsights()
    {
        CloseDetails(false);
        _composer.SetMeter(null);
        _meterLease?.Dispose();
        _meterLease = null;
    }

    public bool OpenDetails(string target = "overview")
    {
        if (_disposed || _bridge.HasRequest || IsComposing || _bridge.Insight(target) is not { } page) return false;
        CloseDetails(false);
        _restoreEditor = _composer.IsKeyboardFocusWithin;
        _composer.SaveCursor();
        _pageLease = page.Lease;
        _insightChat = _bridge.Current.Data.Metadata.Id;
        var back = _kit.Button(Glyph.ChevronLeft, Of("返回聊天", "Back to chat"), Of("返回聊天", "Back to chat"),
            () => CloseDetails(), height: 28, iconSize: 15).Named("Insights.Back");
        var full = _kit.Button(Glyph.ArrowsMaximize, null, Of("在完整聊天中打开洞察", "Open insights in full chat"),
            () => _bridge.Run(Intent.Insights), height: 28, iconSize: 16).Named("Insights.Full");
        var topic = _kit.Text(_bridge.Topic, 12, _kit.Muted);
        topic.HorizontalAlignment = HorizontalAlignment.Center;
        var toolbar = Columns("Auto,*,Auto", 6, back, topic, full); toolbar.Margin = new Thickness(8, 5, 8, 0);
        _details = Rows("Auto,*", 0, toolbar, page.Visual).Named("Insights");
        _details.Background = _kit.Paper;
        _layout.IsVisible = false;
        ResizeGrip.IsVisible = false;
        Children.Insert(1, _details);
        _kit.Motion.Enter(_details, 5, scale: .978, duration: 175);
        back.Focus();
        Reflow();
        return true;
    }

    public bool CloseDetails(bool focus = true)
    {
        if (_details is null) return false;
        Children.Remove(_details);
        _details.Children.Clear();
        _details = null;
        _pageLease?.Dispose();
        _pageLease = null;
        if (_disposed) return true;
        _layout.IsVisible = true;
        ResizeGrip.IsVisible = !_settings.IsLocked && !IsMinimal;
        if (focus)
        {
            _kit.Motion.Enter(_layout, -4, scale: .985, duration: 145);
            if (_restoreEditor) { _composer.FocusEditor(); _composer.RestoreCursor(); }
            else _composer.FocusMeter();
        }
        Reflow();
        return true;
    }
}
