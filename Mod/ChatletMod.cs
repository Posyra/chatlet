using System.Runtime.Loader;
using Avalonia.Threading;
using Avalonia.Controls.ApplicationLifetimes;
using Posyra.Chatlet.Services;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.I18N;
using Everywhere.Messages;
using Everywhere.ViewModels;
using Posyra.Chatlet.Views;
using Everywhere.Modding.Abstractions;
using Everywhere.Mods.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet;

/// <summary>The activation owns all host registrations. Posted work never outlives the session.</summary>
public sealed class ChatletMod : IMod, IAsyncDisposable
{
    private IModContext? _context;
    private SettingsRegistration? _preferences;
    private ChatSession? _session;
    private IDisposable? _sidebarInset;
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private ShowcaseMount? _showcase;
    private Hub? _hub;
    private IAsyncDisposable? _route;

    public async ValueTask InitializeAsync(IModContext context, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _context = context;
        context.Register(LocaleManager.RegisterProvider(typeof(ChatletMod).Assembly,
            static () => new ResourceManagerLocaleResourceProvider("Posyra.Chatlet.I18N.Strings", typeof(ChatletMod).Assembly)));
        _preferences = await SettingsRegistration.OpenAsync(context, cancellationToken).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            using var framework = AssemblyLoadContext.EnterContextualReflection(null);
            cancellationToken.ThrowIfCancellationRequested();
            var logger = context.Services.GetRequiredService<ILoggerFactory>().CreateLogger(context.ModId);
            _session = new ChatSession(context.Services, _preferences.Settings, context.Mods.IsAvailable, logger,
                EverywhereApi.TryGetChat(out var chat) ? new ChatExtensions(chat) : null);
            _session.Start();
            if (chat is not null) _sidebarInset = SidebarHeaderInset.Attach(chat, ChatExtensions.SidebarId);
            _desktop = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
            if (_desktop is not null) _desktop.Exit += Exiting;
            if (context.Services.GetService<MainViewModel>() is { } main)
            {
                _hub = new Hub(context.ModId, _session, () => main.NavigateTo(MainViewNavigateMessage.ToMod(context.ModId)));
                _route = main.RegisterNavigationItem(_hub);
                _showcase = new ShowcaseMount(context, logger, _preferences.Settings);
            }
            WeakReferenceMessenger.Default.Register<ChatletMod, LocaleChangedMessage>(this,
                static (mod, _) => Dispatcher.UIThread.Post(mod.Relocalize));
        });
    }

    private void Relocalize()
    {
        if (_context is not { Stopping.IsCancellationRequested: false }) return;
        _session?.Relocalize();
        _hub?.Rebuild();
        _showcase?.Relocalize();
    }

    private void Exiting(object? sender, ControlledApplicationLifetimeExitEventArgs args)
    {
        _hub?.Dispose();
        _sidebarInset?.Dispose();
        _sidebarInset = null;
        _session?.Stop(true);
    }

    public async ValueTask DisposeAsync()
    {
        if (_context is not { } context) return;
        _context = null;
        WeakReferenceMessenger.Default.UnregisterAll(this);
        try
        {
            if (context.StopReason != ModStopReason.Exit)
                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    using var framework = AssemblyLoadContext.EnterContextualReflection(null);
                    if (_desktop is not null) _desktop.Exit -= Exiting;
                    _desktop = null;
                    _hub?.Dispose();
                    _hub = null;
                    _sidebarInset?.Dispose();
                    _sidebarInset = null;
                    _session?.Dispose();
                    if (_session is not null) await _session.Completion;
                    _session = null;
                    if (_showcase is not null) await _showcase.DisposeAsync();
                    _showcase = null;
                    if (_route is not null) await _route.DisposeAsync();
                    _route = null;
                    Brand.Release();
                });
        }
        finally
        {
            if (_preferences is not null) await _preferences.DisposeAsync().ConfigureAwait(false);
            _preferences = null;
        }
    }
}
