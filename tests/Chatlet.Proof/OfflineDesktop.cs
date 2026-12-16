// Adapted from Posyra/framelet under Apache-2.0.
using System.IO.Pipelines;
using System.Reflection;
using Avalonia;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;
using Everywhere.Automation;
using Everywhere.Interop;
using Everywhere.Modding.Testing;
using Microsoft.Extensions.DependencyInjection;
using Everywhere.ProcessIsolation.Automation;
using Everywhere.ProcessIsolation.Rpc;

namespace Posyra.Chatlet.Proof;

/// <summary>
/// The Mod SDK runs without a desktop automation process. Use the real AutomationHostSession
/// over two memory-only pipes to exercise the real anchor and conversation protocol.
/// This fixture never connects to another process and never requests a user's desktop.
/// </summary>
internal sealed class OfflineDesktop : IAsyncDisposable, IVisualElementBackend
{
    private readonly AutomationHostSession _automation;
    private readonly RpcConnection _client, _server;

    public OfflineDesktop()
    {
        var inbound = new Pipe();
        var outbound = new Pipe();
        var fixture = new RpcConnectionOptions { RequireHandshake = false };
        _server = new RpcConnection(new Duplex(inbound.Reader.AsStream(), outbound.Writer.AsStream()), true, fixture);
        _client = new RpcConnection(new Duplex(outbound.Reader.AsStream(), inbound.Writer.AsStream()), false, fixture);
        _automation = new AutomationHostSession(this);
        _automation.Bind(_server);
        _server.Start();
        _client.Start();
    }

    public ChatVisualService CreateVisualService()
    {
        // This single constructor is internal in the pinned SDK. Keep the adapter in tests.
        var constructor = typeof(ChatVisualService).GetConstructors(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(c => c.GetParameters() is [{ ParameterType.Name: "IHostConnectionSource" }]);
        var source = DispatchProxy.Create(constructor.GetParameters()[0].ParameterType, typeof(ConnectionSource));
        ((ConnectionSource)source).Client = _client;
        return (ChatVisualService)constructor.Invoke([source]);
    }

    public Func<PixelRect, SKBitmap>? ComposeScreen { get; set; }
    private readonly PixelRect _screen = new(0, 0, 1920, 1080);
    private readonly PixelRect _window = new(50, 45, 580, 350);
    public VisualElementQueryResult? Query(VisualElementRetention retention, VisualElementLocator locator,
        VisualElementResolution resolution = VisualElementResolution.Direct, VisualElementQueryRequest? request = null)
    {
        var element = retention.Context.GetIdentityMap<string>(StringComparer.Ordinal).GetOrAdd(retention,
            resolution.ToString(), (Backend: this, Screen: resolution == VisualElementResolution.Screen),
            static (id, state) => new Surface(id, state.Backend, state.Screen));
        return element.Query(request ?? VisualElementQueryRequest.Default);
    }

    private sealed class Surface(VisualElementIdentity id, OfflineDesktop backend, bool screen) : VisualElement(id, screen ? "display" : "window")
    {
        protected override VisualElementQueryResult QueryCore(VisualElementQueryRequest query)
        {
            var area = screen ? backend._screen : backend._window;
            return new(this, new VisualElementSnapshot(null, null, null, null, null, false, area, null, null),
                VisualElementFields.Bounds, VisualElementFields.None, null);
        }
        protected override IVisualElementCursor CreateEnumeratorCore(VisualElementRelation relation, VisualElementQueryRequest request,
            int offset, CancellationToken token) => EmptyVisualElementEnumerator.Shared;
        protected override async Task<IVisualElementCapture> CaptureCoreAsync(CancellationToken cancellationToken)
        {
            if (!screen) throw new InvalidOperationException("Only the fixture display is available.");
            return await Dispatcher.UIThread.InvokeAsync(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var compose = backend.ComposeScreen ?? throw new InvalidOperationException("No synthetic frame supplied.");
                return new Frame(backend._screen, compose(backend._screen));
            });
        }
        protected override void ReleaseCore() { }
    }

    private sealed class Frame(PixelRect bounds, SKBitmap pixels) : IVisualElementCapture
    {
        public PixelRect Bounds => bounds;
        public PixelFormat Format => PixelFormat.Bgra8888;
        public AlphaFormat AlphaFormat => AlphaFormat.Premul;
        public nint Data => pixels.GetPixels();
        public PixelSize Size => new(pixels.Width, pixels.Height);
        public int Stride => pixels.RowBytes;
        public void Dispose() => pixels.Dispose();
    }

    void IDisposable.Dispose() { }
    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync();
        await _server.DisposeAsync();
        await _automation.DisposeAsync();
    }

    public class ConnectionSource : DispatchProxy
    {
        public RpcConnection Client { get; set; } = null!;
        protected override object? Invoke(MethodInfo? method, object?[]? args) => method?.Name switch
        {
            "GetConnectionAsync" => ValueTask.FromResult(Client),
            _ => throw new NotSupportedException(method?.Name)
        };
    }

    private sealed class Duplex(Stream reader, Stream writer) : Stream
    {
        public override bool CanRead => true;
        public override bool CanWrite => true;
        public override bool CanSeek => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => writer.Flush();
        public override Task FlushAsync(CancellationToken token) => writer.FlushAsync(token);
        public override int Read(byte[] buffer, int offset, int count) => reader.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default) => reader.ReadAsync(buffer, token);
        public override void Write(byte[] buffer, int offset, int count) => writer.Write(buffer, offset, count);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken token = default) => writer.WriteAsync(buffer, token);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing) { reader.Dispose(); writer.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
