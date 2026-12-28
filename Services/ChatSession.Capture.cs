using Avalonia.Media.Imaging;
using DynamicData;
using Everywhere.Chat;
using Everywhere.Extensions;
using Everywhere.I18N;
using Everywhere.Interop;
using Everywhere.ProcessIsolation.Automation;
using Everywhere.Storage;
using Microsoft.Extensions.Logging;
using Posyra.Chatlet.Core;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Services;

internal sealed partial class ChatSession
{
    private readonly IScreenSelectionService _picker;
    private readonly ChatVisualService _visual;
    private readonly IBlobStorage _blobs;
    private CancellationTokenSource? _localCapture;
    private Task _captureJob = Task.CompletedTask;

    // The native window's capture commands reveal it and can create a new chat when
    // hidden. The same public picker and attachment store can serve the active draft
    // directly. External shortcuts continue through the host's own capture session.
    private void StartCapture(Intent action)
    {
        if (_tracker.Capture != CaptureKind.None || _localCapture is not null || Bridge.IsPicking || Bridge.NeedsFull ||
            _shell is not { IsOpen: true } visible || Bridge.Manager.CaptureNavigationSnapshot().WasSwitching) return;
        var command = action == Intent.Pick ? Bridge.Model.PickVisualElementCommand : Bridge.Model.TakeScreenshotCommand;
        if (!command.CanExecute(null)) return;
        if (Bridge.Current.Input.ActiveDraft.AttachmentsSource.Count >= Bridge.Model.PersistentState.MaxChatAttachmentCount)
        {
            visible.Message(Of("附件已达上限", "Attachment limit reached"));
            return;
        }
        _localCapture = new CancellationTokenSource();
        _captureJob = PickAsync(action, visible.Mode, _revision, _localCapture);
    }

    private async Task PickAsync(Intent action, ViewChoice previous, int revision, CancellationTokenSource source)
    {
        var token = source.Token;
        var origin = Bridge.Manager.CaptureNavigationSnapshot();
        var draft = Bridge.Current.Input.ActiveDraft;
        Scene? scene = null;
        string? message = null;
        bool SameDraft() => !_disposed && !token.IsCancellationRequested && revision == _revision &&
            origin == Bridge.Manager.CaptureNavigationSnapshot() && !origin.Context.Data.IsDisposed &&
            draft == Bridge.Current.Input.ActiveDraft && Bridge.Current.Input.Edit is null;
        Bridge.IsPicking = true;
        try
        {
            _shell?.Dismiss(false);
            if (action == Intent.Pick)
            {
                var anchor = await _picker.PickVisualElementAsync(_visual.AcquisitionContext, null, token);
                if (anchor is null) return;
                VisualElementAttachment? item = null;
                try
                {
                    if (!SameDraft()) return;
                    if (!Bridge.Model.CanAddVisualElement(anchor))
                    {
                        message = Of("该元素已添加或附件已满", "Element already attached or limit reached");
                        return;
                    }
                    item = VisualElementAttachment.FromRemoteAnchor(anchor);
                    anchor = null; // Ownership moves to the attachment.
                    if (Bridge.Model.Settings.ChatWindow.EnableVisualElementPickAnimation)
                        await TryPreviewAsync(item, token);
                    if (!SameDraft() || !Bridge.Model.TryAddVisualElementAttachment(item)) return;
                    item = null; // Ownership moves to the host draft.
                    scene = Scene.Element;
                }
                finally
                {
                    anchor?.Dispose();
                    item?.PreviewImage?.Dispose();
                    item?.Dispose();
                }
            }
            else
            {
                using var image = await _picker.TakeScreenshotAsync(_visual.AcquisitionContext, null, token);
                if (image is null || !SameDraft()) return;
                var file = await Task.Run(() => StoreScreenAsync(image, token), token);
                if (!SameDraft()) return;
                if (draft.AttachmentsSource.Count >= Bridge.Model.PersistentState.MaxChatAttachmentCount)
                    message = Of("附件已达上限", "Attachment limit reached");
                else if (draft.AttachmentsSource.Items.OfType<FileAttachment>().Any(f => f.Sha256 == file.Sha256))
                    message = Of("已添加相同的截图", "Screenshot already attached");
                else if (Bridge.Model.TryAddAttachment(file)) scene = Scene.Screenshot;
                else message = Of("无法添加截图，请检查当前草稿", "Couldn’t attach the screenshot. Check the current draft.");
            }
        }
        catch (OperationCanceledException) { }
        catch (OverflowException) { message = Of("截图过大，请缩小选区", "Image too large. Select a smaller area."); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            _logger.LogWarning("Could not attach a screen selection ({ErrorType}).", error.GetType().Name);
            message = Of("无法添加选区，请检查屏幕权限", "Couldn’t attach selection. Check screen access.");
        }
        finally
        {
            var resume = !_disposed && !token.IsCancellationRequested && revision == _revision;
            Bridge.IsPicking = false;
            _localCapture = null;
            source.Dispose();
            if (resume)
            {
                try
                {
                    _tracker.Consume();
                    var target = scene is { } accepted && _s.IsAutomatic ? _s.Resolve(accepted, false) : previous;
                    if (target == ViewChoice.Full) Native(false);
                    else Compact(target, false, null, resume: true);
                    if (message is not null) _shell?.Message(message);
                }
                catch (Exception error) when (error is not OutOfMemoryException) { Fallback(error); }
            }
        }
    }

    private async Task<FileAttachment> StoreScreenAsync(Bitmap bitmap, CancellationToken token)
    {
        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        if (stream.Length > BlobStorage.MaximumCopiedBlobSizeInBytes) throw new OverflowException();
        token.ThrowIfCancellationRequested();
        stream.Position = 0;
        var blob = await _blobs.StorageBlobAsync(stream, "image/png", cancellationToken: token);
        return new FileAttachment(new DynamicLocaleKey(string.Empty), blob.LocalPath, blob.Sha256, blob.MimeType);
    }

    private static async Task TryPreviewAsync(VisualElementAttachment item, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMilliseconds(450));
        try
        {
            using var capture = await item.CaptureAsync(timeout.Token);
            if (capture.Bounds.Width > 0 && capture.Bounds.Height > 0) item.PreviewImage = capture.ToAvaloniaBitmap();
        }
        catch (Exception error) when (error is not OutOfMemoryException) { /* The anchor is usable without a thumbnail. */ }
    }
}
