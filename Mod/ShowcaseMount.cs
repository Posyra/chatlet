// Adapted for Chatlet from Posyra/framelet and Posyra/context-insight under Apache-2.0.
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Everywhere.Modding.Abstractions;
using Everywhere.ViewModels;
using Everywhere.Views;
using Everywhere.Views.Modding;
using Everywhere.Views.Pages;
using Posyra.Chatlet.Views;
using Posyra.Chatlet.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Posyra.Chatlet;

/// <summary>Contributes a local gallery to our own overview without changing the host's Markdown policy.</summary>
internal sealed class ShowcaseMount : IAsyncDisposable
{
    private readonly IModContext _context;
    private readonly ILogger _logger;
    private readonly ChatletSettings _settings;
    private readonly IDisposable _loaded;
    private readonly List<Task> _decoders = [];
    private Panel? _detail;
    private ShowcaseView? _view;

    public ShowcaseMount(IModContext context, ILogger logger, ChatletSettings settings)
    {
        _context = context;
        _logger = logger;
        _settings = settings;
        _loaded = Control.LoadedEvent.AddClassHandler<Panel>((pane, _) =>
        {
            if (pane.Name == "OverviewReadmePane") Attach(pane);
        }, RoutingStrategies.Direct, true);
        // The user may have enabled this mod from an already open details page.
        if (context.Services.GetService<MainViewModel>()?.Items.Select(i => i.Route).OfType<ModPage>()
                .FirstOrDefault()?.ActiveDetailView is ModDetailPage { IsLoaded: true } current &&
            current.GetVisualDescendants().OfType<Panel>().FirstOrDefault(p => p.Name == "OverviewReadmePane") is { } pane)
            Attach(pane);
    }

    // A single detail shell can switch between remote/loading/error and installed
    // templates. Follow its live overview pane, not the shell's original name scope.
    private void Attach(Panel pane)
    {
        if (_context.Stopping.IsCancellationRequested || ReferenceEquals(_detail, pane) ||
            pane.FindAncestorOfType<ModDetailPage>() is not { } page || !OwnsOverview(page, pane.DataContext) ||
            pane.Children is not [ConditionalContentControl readme] ||
            pane.FindAncestorOfType<TabControl>() is not { } tabs || tabs.Parent is not Grid body) return;
        Release();
        _view = new ShowcaseView(pane, readme, body, tabs, Path.Combine(_context.InstallationDirectory, "docs", "images"), _logger, _settings.Motion);
        _detail = pane;
        pane.Unloaded += Unloaded;
        pane.DataContextChanged += ContextChanged;
    }

    // Only enrich the active detail belonging to this mod. Other templates retain their README.
    private bool OwnsOverview(ModDetailPage page, object? state) => state is ModDetailState detail &&
        ReferenceEquals(detail, page.ViewModel.ActiveDetail) && detail.TargetModId == _context.ModId;

    public void Relocalize()
    {
        if (_detail is not { } current) return;
        Release();
        Attach(current);
    }

    private void ContextChanged(object? sender, EventArgs args)
    {
        if (sender is not Panel pane) return;
        Release();
        if (pane.IsLoaded) Attach(pane);
    }

    private void Unloaded(object? sender, RoutedEventArgs args) => Release();

    private void Release()
    {
        if (_detail is not null)
        {
            _detail.Unloaded -= Unloaded;
            _detail.DataContextChanged -= ContextChanged;
        }
        _detail = null;
        if (_view is null) return;
        _decoders.RemoveAll(t => t.IsCompletedSuccessfully);
        _decoders.Add(_view.Detach());
        _view = null;
    }

    public ValueTask DisposeAsync()
    {
        Dispatcher.UIThread.VerifyAccess();
        _loaded.Dispose();
        Release();
        return new(Task.WhenAll(_decoders));
    }
}
