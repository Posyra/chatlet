using System.Runtime.Loader;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using Everywhere.I18N;
using Everywhere.Messages;
using Everywhere.Modding.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Ui;

namespace Posyra.Chatlet;

/// <summary>The activation owns all host registrations. Posted work never outlives the session.</summary>
public sealed class ChatletMod : IMod, IAsyncDisposable
{
    private IModContext? _context;
    private SettingsRegistration? _preferences;
    private ShowcaseMount? _showcase;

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
            _showcase = new ShowcaseMount(context, logger, _preferences.Settings);
            WeakReferenceMessenger.Default.Register<ChatletMod, LocaleChangedMessage>(this,
                static (mod, _) => Dispatcher.UIThread.Post(mod.Relocalize));
        });
    }

    private void Relocalize()
    {
        if (_context is not { Stopping.IsCancellationRequested: false }) return;
        _showcase?.Relocalize();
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
                    if (_showcase is not null) await _showcase.DisposeAsync();
                    _showcase = null;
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
