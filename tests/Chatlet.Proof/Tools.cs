using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Everywhere.Modding.Testing;

namespace Posyra.Chatlet.Proof;

internal static class Tools
{
    // The headless backend has no desktop compositor. Keep supplying real render ticks
    // while an asynchronous disable closes an active window, just as during interaction.
    public static async Task<T> WithRendering<T>(Task<T> operation)
    {
        while (!operation.IsCompleted)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.WhenAny(operation, Task.Delay(16));
        }
        return await operation;
    }

    public static async Task Wait(IModTestContext host, Func<bool> ready, string what, int timeout = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (!ready() && clock.ElapsedMilliseconds < timeout) await Pump(host, 1);
        if (!ready()) throw new TimeoutException(what);
    }

    public static async Task Pump(IModTestContext host, int count = 4)
    {
        for (var i = 0; i < count; i++)
        {
            await host.DrainUIAsync();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            await Task.Delay(14);
        }
    }

    public static T? Find<T>(Visual root, string id) where T : Control => root.GetVisualDescendants().OfType<T>()
        .FirstOrDefault(control => AutomationProperties.GetAutomationId(control) == "Chatlet." + id);

    public static void Save(Control control, string output, string name, double scale = 1)
    {
        using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(control.Bounds.Size, scale), new Vector(96 * scale, 96 * scale));
        bitmap.Render(control);
        bitmap.Save(Path.Combine(output, name + ".png"), PngBitmapEncoderOptions.Default);
    }
}
