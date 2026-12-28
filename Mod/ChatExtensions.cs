using System.Reactive.Disposables;
using Avalonia.Automation;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.Input;
using Everywhere.I18N;
using Everywhere.Mods.Api;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Tabler.Avalonia;

namespace Posyra.Chatlet;

/// <summary>Keep the collectible API assembly at the host boundary. Editor and layout code use ordinary controls.</summary>
internal interface IChatExtensions
{
    Control? EmptyState { get; }
    IDisposable RegisterTitle(Action show, string shortcut);
    void ShowHistory();
    bool ActivateInsights();
    IDisposable ProjectComposer(Panel above, Panel leading, Panel trailing);
    IDisposable ProjectStarters(Panel target, bool allowFramelet);
    IDisposable? ProjectMeter(Panel target);
}

internal sealed class ChatExtensions(IChatApi chat) : IChatExtensions
{
    // Added in everywhere.api 1.1. The v1.0 registry returns null for this slot.
    public Control? EmptyState => chat.UI.TryGetSlotControl("builtin.empty-state");

    public IDisposable RegisterTitle(Action show, string shortcut)
    {
        var title = new DynamicLocaleKey(I18N.LocaleKey.Chatlet_OpenBubble);
        var action = new ChatActionContribution
        {
            Id = "posyra.chatlet.expand",
            TitleKey = title,
            TooltipKey = new DirectLocaleKey(Tr.Of("切换至浮语气泡", "Switch to Chatlet") + shortcut),
            IconKind = TablerIconKind.ArrowsMinimize,
            DefaultPinHint = ChatExtensionPinHint.Pinned,
            SupportedSurfaces = new HashSet<ChatSurfaceKind> { ChatSurfaceKind.PrimaryWindow, ChatSurfaceKind.OverflowMenu },
            Command = new RelayCommand(show),
            AttachInteraction = (_, control) =>
            {
                control.Name = "ChatletOpen";
                var label = control.Bind(AutomationProperties.NameProperty, title);
                return Disposable.Create(() =>
                {
                    label.Dispose();
                    // A pointer can remain over a hidden title bar for the entire lifetime of a bubble.
                    if (control is Button button) button.Command = null;
                });
            }
        };
        return chat.UI.Contribute(ChatSlotIds.TitleBarExtensions, action);
    }

    public void ShowHistory() => chat.Window.SetLeftSidebarOpened(true);
    public bool ActivateInsights() => chat.RightSidebar.ActivateTab("posyra.context-insight.tab.inspector");

    private ChatSurfaceContext Surface(string name) =>
        new("posyra.chatlet." + name, ChatSurfaceKind.Capsule, chat.Window.ActiveWindow, chat.Window.Morphology);

    public IDisposable ProjectComposer(Panel above, Panel leading, Panel trailing)
    {
        var leases = new CompositeDisposable();
        try
        {
            var surface = Surface("composer");
            leases.Add(chat.Projector.MountZone(ChatSlotIds.ComposerAbove, surface, above));
            leases.Add(chat.Projector.MountZone(ChatSlotIds.ComposerLeading, surface, leading));
            leases.Add(chat.Projector.MountZone(ChatSlotIds.ComposerTrailing, surface, trailing));
            return leases;
        }
        catch { leases.Dispose(); throw; }
    }

    public IDisposable ProjectStarters(Panel target, bool allowFramelet) =>
        chat.Projector.MountZone("empty-state.footer", Surface("starters"), target,
            new ChatSurfaceProjectionOptions(ConfigureControl: (control, contribution) =>
            {
                if (!allowFramelet && contribution.Id.StartsWith("posyra.framelet.", StringComparison.Ordinal))
                    control.IsVisible = false;
            }));

    public IDisposable? ProjectMeter(Panel target)
    {
        var lease = chat.Projector.MountZone("posyra.context-insight.meter", Surface("usage"), target,
            new ChatSurfaceProjectionOptions(MaxItems: 1));
        if (target.Children.Count > 0) return lease;
        lease.Dispose();
        return null;
    }
}
