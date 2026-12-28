using System.ComponentModel;
using System.Reactive.Disposables;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Everywhere.Chat;
using Everywhere.Views;
using Posyra.Chatlet.Core;
using Posyra.Chatlet.Services;
using Posyra.Chatlet.Ui;
using static Posyra.Chatlet.Core.Tr;
using static Posyra.Chatlet.Ui.Kit;
using Glyph = Tabler.Avalonia.TablerIconKind;

namespace Posyra.Chatlet.Views;

/// <summary>One host-owned attachment, shared by the editable strip and the sent question.</summary>
internal sealed class AttachmentTile : Border
{
    private readonly ChatAttachment _item;
    private readonly Image? _image;
    private readonly Button? _open;
    private readonly Border? _fullPreview;
    private readonly Control? _symbol;
    private readonly string _title;

    public static ChatAttachmentItemsControl Strip(ChatBridge bridge, Kit kit)
    {
        // Keep the real host presenter so element landing, scrolling, removal and
        // accessibility all refer to the original draft and native containers.
        var field = new ChatAttachmentItemsControl { RemoveCommand = bridge.Model.RemoveAttachmentCommand };
        field.Template = new FuncControlTemplate<ChatAttachmentItemsControl>((owner, scope) =>
        {
            var presenter = new ChatAttachmentItemsPresenter
            {
                Name = "PART_ItemsControl",
                [!ItemsControl.ItemsSourceProperty] = owner[!ChatAttachmentItemsControl.ItemsSourceProperty],
                ItemsPanel = new FuncTemplate<Panel?>(() => new WrapPanel { ItemSpacing = 6, LineSpacing = 5 }),
                ItemTemplate = new FuncDataTemplate<ChatAttachment>((item, _) => item is null ? null :
                    new AttachmentTile(kit, item, () =>
                    {
                        if (owner.IsAttachedToVisualTree() && bridge.Current.Input.ActiveDraft.Attachments.Contains(item))
                            ChatBridge.Execute(owner.RemoveCommand, item);
                    }))
            };
            scope.Register(presenter.Name, presenter);
            return presenter;
        });
        return field.Named("Attachments");
    }

    public AttachmentTile(Kit kit, ChatAttachment item, Action? remove = null, bool large = false)
    {
        _item = item;
        var editing = remove is not null;
        var picture = item is FileAttachment { IsImage: true };
        var quote = item is TextSelectionAttachment or TextAttachment;
        var category = TurnContent.Caption(item);
        var text = item switch
        {
            TextSelectionAttachment selection => selection.Text,
            TextAttachment entry => entry.Text,
            _ => item.HeaderKey.ToString() ?? string.Empty
        };
        text = Transcript.Short(text.Trim(), 180).ReplaceLineEndings(" ").Replace('\t', ' ');
        if (item is FileAttachment file)
        {
            text = Path.GetFileName(text.Replace('\\', '/'));
            if (text.StartsWith(file.Sha256, StringComparison.OrdinalIgnoreCase) && file.Sha256.Length > 0) text = string.Empty;
        }
        if (text is "Unknown" or "未知" or "VisualElementType_Unknown") text = string.Empty;
        _title = string.IsNullOrWhiteSpace(text) ? category : text;
        AutomationProperties.SetName(this, _title);
        this.Named(editing ? "DraftTile" : "MessageTile");
        ClipToBounds = true;
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Center;
        CornerRadius = new CornerRadius(large ? 11 : 10);
        Background = kit.Paper;
        BorderBrush = kit.Line;
        BorderThickness = new Thickness(picture ? 0 : 1);
        var height = large ? 114 : editing ? 44 : 50;
        var kind = quote ? Glyph.Quote : picture ? Glyph.Photo : item.Icon;
        var size = picture ? height : 30;
        _symbol = kit.Icon(kind, picture ? 19 : 16, kit.Accent);
        var surface = new Border
        {
            Width = picture ? large ? 204 : editing ? 72 : 84 : size, Height = size,
            ClipToBounds = true, Background = kit.Tint, CornerRadius = new CornerRadius(picture ? 10 : 8), Child = _symbol
        };
        if (picture && large) _fullPreview = surface;
        Control leading = surface;
        if (picture || item is VisualElementAttachment && !quote)
        {
            _image = new Image { Stretch = large ? Stretch.Uniform : Stretch.UniformToFill }.Named("Attachment.Image");
            surface.Child = null;
            surface.Child = new Grid { Children = { _symbol, _image } };
            _open = kit.Surface(surface, Of("预览图片", "Preview image"), Open).Named("Attachment.Preview");
            _open.CornerRadius = surface.CornerRadius;
            _open.HorizontalAlignment = HorizontalAlignment.Left;
            _open.Focusable = false;
            leading = _open;
            AttachedToVisualTree += (_, _) => { item.PropertyChanged += Changed; RefreshImage(); };
            DetachedFromVisualTree += (_, _) => { item.PropertyChanged -= Changed; _image.Source = null; };
        }
        Button? close = null;
        if (remove is not null)
        {
            close = kit.Button(Glyph.X, null, Of("移除附件", "Remove attachment"), remove, height: 20, iconSize: 12).Named("Attachment.Remove");
            close.CornerRadius = new CornerRadius(10);
            close.HorizontalAlignment = HorizontalAlignment.Right;
            AutomationProperties.SetName(close, Of("移除 ", "Remove ") + _title);
            AddHandler(PointerPressedEvent, (_, args) =>
            {
                if (args.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.MiddleButtonPressed) return;
                args.Handled = true;
                remove();
            }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }
        if (picture)
        {
            var panel = new Grid { Children = { leading } };
            if (close is not null)
            {
                panel.Children.Add(new Border
                {
                    Background = kit.Paper, CornerRadius = new CornerRadius(11), Child = close,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3)
                });
            }
            Child = panel;
            HintTip.Set(leading, Of("预览 · ", "Preview · ") + _title);
        }
        else
        {
            var label = kit.Text(_title, 12, kit.Ink, FontWeight.Medium);
            label.MaxWidth = editing ? 124 : 174;
            var meta = category;
            if (item is FileAttachment && Path.GetExtension(text).TrimStart('.') is { Length: > 0 and <= 8 } ext)
                meta = $"{ext.ToUpperInvariant()} · {category}";
            if (meta == _title) meta = string.Empty;
            var detail = kit.Text(meta, 10.5, kit.Muted);
            detail.IsVisible = meta.Length > 0;
            var labels = Col(1, label, detail);
            labels.VerticalAlignment = VerticalAlignment.Center;
            Padding = new Thickness(6, 4, close is null ? 10 : 5, 4);
            MinHeight = 44;
            Control contents = Columns("Auto,*", 7, leading, labels);
            if (item is ModAttachment mod)
            {
                // Let the same host as full chat own handler discovery, fallback and disposal.
                // Keep remove outside the contribution, even for unbounded custom content.
                var host = new ModAttachmentContentHost
                {
                    Attachment = mod, IsReadOnly = !editing, FallbackContent = contents,
                    MaxHeight = 58, MaxWidth = editing ? 172 : 202, ClipToBounds = true,
                    VerticalAlignment = VerticalAlignment.Center
                }.Named("Attachment.ModContent");
                ConstrainContent(host);
                contents = host;
            }
            Child = close is null ? contents : Columns("*,Auto", 6, contents, close);
            HintTip.Set(labels, _title);
        }
    }

    private static void ConstrainContent(ModAttachmentContentHost host)
    {
        // A fixed-width chip can center itself hundreds of pixels outside a compact
        // presenter. Constrain this view only and restore all bindings before disposal.
        var sizes = new CompositeDisposable();
        host.PropertyChanged += (_, change) =>
        {
            if (change.Property != ChildProperty) return;
            sizes.Clear();
            if (host.Child is not { } view || view == host.FallbackContent) return;
            if (view.MinWidth > host.MaxWidth) sizes.Add(view.SetValue(MinWidthProperty, host.MaxWidth, BindingPriority.Animation)!);
            if (view.MinHeight > host.MaxHeight) sizes.Add(view.SetValue(MinHeightProperty, host.MaxHeight, BindingPriority.Animation)!);
            if (view.MaxWidth > host.MaxWidth) sizes.Add(view.SetValue(MaxWidthProperty, host.MaxWidth, BindingPriority.Animation)!);
            if (view.MaxHeight > host.MaxHeight) sizes.Add(view.SetValue(MaxHeightProperty, host.MaxHeight, BindingPriority.Animation)!);
        };
    }

    private void Changed(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is not (nameof(FileAttachment.Image) or nameof(VisualElementAttachment.PreviewImage))) return;
        if (Dispatcher.UIThread.CheckAccess()) RefreshImage();
        else Dispatcher.UIThread.Post(RefreshImage);
    }

    private void RefreshImage()
    {
        if (!this.IsAttachedToVisualTree() || _image is null || _open is null || _symbol is null) return;
        // A lazy decode belongs to the attachment and may also be in use by the full chat.
        var bitmap = _item switch { FileAttachment f => f.Image, VisualElementAttachment v => v.PreviewImage, _ => null };
        _image.Source = bitmap;
        if (_fullPreview is not null && bitmap is { PixelSize.Height: > 0, PixelSize.Width: > 0 })
        {
            var ratio = bitmap.PixelSize.Width / (double)bitmap.PixelSize.Height;
            _fullPreview.Width = Math.Clamp(Math.Round(126 * ratio), 75, 204);
            _fullPreview.Height = Math.Clamp(Math.Round(204 / ratio), 64, 126);
        }
        _symbol.IsVisible = bitmap is null;
        _open.Focusable = _open.IsHitTestVisible = bitmap is not null;
    }

    private void Open()
    {
        if (_image?.Source is not Bitmap bitmap || TopLevel.GetTopLevel(this) is not Window { IsVisible: true } owner) return;
        // Match the client's full-resolution viewer on an explicit click. A missing
        // file or element preview can use the shared bitmap without resolving a URL.
        var source = (_item as FileAttachment)?.FilePath;
        var local = !string.IsNullOrWhiteSpace(source) && Path.IsPathFullyQualified(source) &&
            !source.StartsWith("//", StringComparison.Ordinal) && !source.StartsWith(@"\\", StringComparison.Ordinal) && File.Exists(source);
        ViewerWindow.ShowImage(owner, local ? null : bitmap, local ? source : null, _title);
    }
}
