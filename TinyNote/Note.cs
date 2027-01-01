using System.Windows.Documents;
using System.Windows.Media.Imaging;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow
{
    RichTextBox editor = null!;
    NoteRules rules = null!;
    void InitNote()
    {
        editor = new RichTextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = 17,
            IsReadOnly = true,
            Focusable = false,
            Cursor = Cursors.Arrow,
            ForceCursor = true,
            ContextMenu = ContextMenu,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        rules = new NoteRules(editor);
        surface.Children.Add(rules);
        surface.Children.Add(editor);
        var doc = new FlowDocument { PagePadding = new Thickness(10), FontSize = 17, FontFamily = FontFamily };
        foreach (var paragraph in note.Paragraphs)
        {
            var p = new Paragraph { Margin = new Thickness(0) };
            foreach (var part in paragraph)
                if (part.Image is Guid id) p.Inlines.Add(new InlineUIContainer(NoteImage(id, part.Width, part.Height)));
                else p.Inlines.Add(new Run(part.Text));
            doc.Blocks.Add(p);
        }
        if (doc.Blocks.Count == 0) doc.Blocks.Add(new Paragraph { Margin = new Thickness(0) });
        editor.Document = doc;
        editor.TextChanged += (_, _) => Changed();
        editor.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((_, e) =>
        {
            if (e.VerticalChange != 0) rules.InvalidateVisual();
        }));
        DataObject.AddPastingHandler(editor, (_, e) =>
        {
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } image)
            {
                e.CancelCommand();
                InsertImage(Store.Import(image));
            }
            else if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText;
            else e.CancelCommand();
        });
        editor.AllowDrop = false;
        FormatNote();
    }

    void ToggleWidth()
    {
        note.ColumnWidth = note.ColumnWidth == null ? Math.Max(120, editor.ViewportWidth) : null;
        FormatNote();
        Changed();
    }
    void ToggleHeight()
    {
        note.LineHeight = note.LineHeight == null ? 30 : null;
        FormatNote();
        Changed();
    }
    void FormatNote()
    {
        editor.Document.PageWidth = note.ColumnWidth ?? double.NaN;
        editor.Document.LineHeight = note.LineHeight ?? 28;
        rules.InvalidateVisual();
    }

    void PickImage(Action<Guid> insert)
    {
        dialog = true;
        try
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = Tr("board.image") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
            if (picker.ShowDialog(this) != true) return;
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(picker.FileName);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            insert(Store.Import(image));
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
        { MessageBox.Show(this, Tr("image.error") + e.Message); }
        finally { dialog = false; }
    }
    Image NoteImage(Guid id, double? width = null, double? height = null)
    {
        var image = Store.Image(id);
        if (width > 0 && height > 0)
        {
            image.Width = width.Value;
            image.Height = height.Value;
        }
        else FitImage(image, 220, 180);
        image.Stretch = Stretch.Fill;
        return image;
    }
    void InsertImage(Guid id)
    {
        var container = new InlineUIContainer(NoteImage(id), editor.CaretPosition);
        editor.CaretPosition = container.ElementEnd;
        editor.Focus();
        Changed();
    }
    bool HasText() => editor.Document.Blocks.OfType<Paragraph>().Any(p =>
        p.Inlines.Count > 1 || p.Inlines.FirstInline is InlineUIContainer ||
        new TextRange(p.ContentStart, p.ContentEnd).Text.Length > 0);
    static IEnumerable<InlinePart> ReadParts(InlineCollection inlines)
    {
        foreach (var inline in inlines)
            switch (inline)
            {
                case Run run: yield return new(run.Text); break;
                case LineBreak: yield return new("\n"); break;
                case InlineUIContainer { Child: Image { Tag: Guid id } image }:
                    yield return new("", id, image.Width, image.Height);
                    break;
                case Span span:
                    foreach (var part in ReadParts(span.Inlines)) yield return part;
                    break;
            }
    }
    void CaptureNote() => note.Paragraphs = editor.Document.Blocks.OfType<Paragraph>()
        .Select(p => ReadParts(p.Inlines).ToList()).ToList();
}
