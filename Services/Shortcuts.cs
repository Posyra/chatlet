// Gesture parsing adapted from Posyra/framelet under Apache-2.0.
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Threading;
using Everywhere.Configuration;
using Everywhere.Interop;
using Everywhere.Modding.DevHost;
using Microsoft.Extensions.DependencyInjection;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Services;

internal sealed class Shortcuts : IDisposable
{
    public event Action? Changed;
    public string Status { get; private set; } = string.Empty;
    private readonly IServiceProvider _services;
    private readonly ChatletSettings _settings;
    private readonly Action _invoke;
    private readonly CompositeKeyboardShortcut[] _reserved;
    private readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(420) };
    private IDisposable? _binding;
    private int _revision;
    private long _last;
    private bool _disposed;

    public Shortcuts(IServiceProvider services, ChatletSettings settings, Action invoke)
    {
        _services = services;
        _settings = settings;
        _invoke = invoke;
        _reserved = services.GetService<Settings>()?.Shortcut is { } s ? [s.ChatWindow, s.PickVisualElement, s.TakeScreenshot] : [];
        foreach (var key in _reserved) key.PropertyChanged += HostChanged;
        _debounce.Tick += Bind;
        Bind(null, EventArgs.Empty);
    }

    public static KeyboardShortcut? Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 64 || text.Any(char.IsControl)) return null;
        var parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length is < 2 or > 5 || !Enum.TryParse<Key>(parts[^1], true, out var key) || !Enum.IsDefined(key) ||
            key is Key.None or Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin ||
            !parts[^1].All(char.IsAsciiLetterOrDigit) || !char.IsLetter(parts[^1][0])) return null;
        var mods = KeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            var flag = part.ToLowerInvariant() switch
            {
                "command" or "cmd" or "meta" or "win" or "super" => KeyModifiers.Meta,
                "ctrl" or "control" => KeyModifiers.Control,
                "shift" => KeyModifiers.Shift,
                "alt" or "option" or "opt" => KeyModifiers.Alt,
                _ => KeyModifiers.None
            };
            if (flag == KeyModifiers.None || (mods & flag) != 0) return null;
            mods |= flag;
        }
        if ((mods & ~KeyModifiers.Shift) == 0) return null;
        return new(key, mods);
    }

    public static bool Match(KeyEventArgs e, string text) => Parse(text) is { } shortcut && e.Key == shortcut.Key && e.KeyModifiers == shortcut.Modifiers;
    private void HostChanged(object? sender, PropertyChangedEventArgs args) => Dispatcher.UIThread.Post(Schedule);

    public void Schedule()
    {
        if (_disposed) return;
        Release();
        _debounce.Stop();
        _debounce.Start();
    }

    private void Bind(object? sender, EventArgs args)
    {
        _debounce.Stop();
        if (_disposed) return;
        Release();
        var text = _settings.GlobalKey;
        if (string.IsNullOrWhiteSpace(text)) Status = Of("未设置", "Not assigned");
        else if (Parse(text) is not { } key) Status = Of("无效的组合键", "Invalid shortcut");
        else if (_reserved.Any(binding => binding.IsEnabled && (binding.Main == key || binding.Alternative == key)) ||
                 key == Parse(_settings.ToggleKey) || key == Parse(_settings.FoldKey))
            Status = Of("与已有快捷键冲突", "Shortcut conflict");
        else if (_services.GetService<ModDevHostRuntimeOptions>() is { IsDevHost: true } or { IsHeadless: true } ||
                 Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime)
            Status = Of("隔离测试中不注册", "Skipped in test host");
        else
        {
            var revision = _revision;
            try
            {
                _binding = _services.GetRequiredService<IShortcutListener>().Register(key, () => Dispatcher.UIThread.Post(() =>
                {
                    var now = Environment.TickCount64;
                    if (_disposed || revision != _revision || now - _last < 200) return;
                    _last = now;
                    _invoke();
                }));
                Status = Of("已交给 Everywhere 注册", "Requested via Everywhere");
            }
            catch (Exception error) when (error is not OutOfMemoryException) { Status = Of("注册失败", "Couldn’t register"); }
        }
        Changed?.Invoke();
    }

    private void Release()
    {
        _revision++;
        _binding?.Dispose();
        _binding = null;
    }

    public void Dispose()
    {
        _disposed = true;
        _debounce.Stop();
        _debounce.Tick -= Bind;
        foreach (var key in _reserved) key.PropertyChanged -= HostChanged;
        Release();
    }
}
