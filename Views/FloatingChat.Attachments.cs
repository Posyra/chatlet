using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Everywhere.Utilities;
using Posyra.Chatlet.Services;
using static Posyra.Chatlet.Core.Tr;

namespace Posyra.Chatlet.Views;

internal sealed partial class FloatingChat
{
    private readonly CancellationTokenSource _imports = new();
    private bool AcceptInput => !_disposed && IsOpen && Mode == ViewChoice.Bubble && !IsComposing &&
        !_bridge.HasRequest && !_bridge.IsPicking && !_bridge.NeedsFull && _bubble?.CanAcceptInput == true &&
        !_bridge.Manager.CaptureNavigationSnapshot().WasSwitching;

    private void InstallDropTarget()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, Dragging, RoutingStrategies.Tunnel, true);
        AddHandler(DragDrop.DragLeaveEvent, DragLeft, RoutingStrategies.Tunnel, true);
        AddHandler(DragDrop.DropEvent, Dropped, RoutingStrategies.Tunnel, true);
    }

    private void Dragging(object? sender, DragEventArgs e)
    {
        if (!_s.AllowDrop || !AcceptInput) return;
        var files = e.DataTransfer.Contains(DataFormat.File);
        var allowed = files ? HasSpace : e.DataTransfer.Contains(DataFormat.Text);
        e.DragEffects = allowed ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        _bubble?.DropHint(allowed ? files ? Of("松开以添加图片和文件", "Drop images and files") : Of("松开以插入文字", "Drop to insert text") : null);
    }

    private void DragLeft(object? sender, DragEventArgs e) => _bubble?.DropHint(null);

    private void Dropped(object? sender, DragEventArgs e)
    {
        _bubble?.DropHint(null);
        if (!_s.AllowDrop || !AcceptInput) return;
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.Handled = true;
            var paths = (e.DataTransfer.TryGetFiles() ?? []).Where(item => item.Path.IsFile)
                .Select(item => item.TryGetLocalPath()).OfType<string>().ToArray();
            if (paths.Length > 0) Track(ImportAsync(() => Task.FromResult(paths)));
            else _bubble?.Message(Of("请拖入本地文件", "Drop local files here"));
        }
        else if (e.DataTransfer.TryGetText() is { Length: > 0 } text)
        {
            e.Handled = true;
            _bubble?.Insert(text);
        }
    }

    private bool HasSpace => _bridge.Model.ChatAttachments.Count < _bridge.Model.PersistentState.MaxChatAttachmentCount;

    internal void Message(string text) => _bubble?.Message(text);

    public void PickFiles(bool images)
    {
        if (!AcceptInput) return;
        Track(ImportAsync(async () =>
        {
            var pictures = new FilePickerFileType(Of("图片", "Images"))
                { Patterns = FileUtilities.GetFileExtensionsByCategory(FileTypeCategory.Image).Select(x => "*" + x).ToArray() };
            var documents = new FilePickerFileType(Of("文档和代码", "Documents and code"))
                { Patterns = FileUtilities.GetFileExtensionsByCategory(FileTypeCategory.Document)
                    .Concat(FileUtilities.GetFileExtensionsByCategory(FileTypeCategory.Script)).Select(x => "*" + x).ToArray() };
            var all = new FilePickerFileType(Of("所有文件", "All files")) { Patterns = ["*"] };
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = images ? Of("添加图片", "Attach images") : Of("添加文件", "Attach files"),
                AllowMultiple = true, FileTypeFilter = images ? [pictures, all] : [all, pictures, documents]
            });
            try { return files.Select(file => file.TryGetLocalPath()).OfType<string>().ToArray(); }
            finally { foreach (var file in files) file.Dispose(); }
        }));
    }

    private void Track(Task work)
    {
        _pending.RemoveAll(item => item.IsCompleted);
        if (!work.IsCompletedSuccessfully) _pending.Add(work);
    }

    internal async Task ImportAsync(Func<Task<string[]>> choose)
    {
        if (!AcceptInput) return;
        if (!HasSpace) { _bubble?.Message(Of("附件已达上限", "Attachment limit reached")); return; }
        var origin = _bridge.Manager.CaptureNavigationSnapshot();
        var draft = _bridge.Current.Input.ActiveDraft;
        var token = _imports.Token;
        _bridge.IsPicking = true;
        _blur?.Dispose(); _blur = null;
        try
        {
            var paths = await choose();
            if (paths.Length == 0 || token.IsCancellationRequested || !IsOpen || Mode != ViewChoice.Bubble) return;
            if (origin != _bridge.Manager.CaptureNavigationSnapshot() || draft != _bridge.Current.Input.ActiveDraft)
            {
                _bubble?.Message(Of("会话已切换，没有添加文件", "Chat changed. No files attached."));
                return;
            }
            var before = draft.AttachmentsSource.Count;
            // Let the host handle storage, deduplication, attachment limits and ownership.
            await _bridge.Model.AddFilesFromDragDropAsync(paths, token);
            if (token.IsCancellationRequested || draft != _bridge.Current.Input.ActiveDraft) return;
            var count = Math.Max(0, draft.AttachmentsSource.Count - before);
            if (count < paths.Length) _bubble?.Message(Of($"已添加 {count} / {paths.Length} 个附件", $"Attached {count} of {paths.Length}"));
        }
        catch (OperationCanceledException) { }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            if (!_disposed) _bubble?.Message(Of("无法添加附件，请检查文件权限", "Couldn’t attach. Check file permissions."));
        }
        finally
        {
            _bridge.IsPicking = false;
            if (!_disposed && IsOpen && Mode == ViewChoice.Bubble && _bridge.Current.Input.ActiveDraft == draft)
            {
                Refresh();
                if (IsActive) FocusComposer();
            }
        }
    }
}
