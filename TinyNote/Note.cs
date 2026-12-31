using System.Windows.Documents;
using System.Windows.Media.Imaging;
using static TinyNote.Ui;

namespace TinyNote;

sealed partial class StickerWindow
{
    RichTextBox editor = null!;
    void InitNote()
    {
        editor = new RichTextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            FontSize = 17,
            IsReadOnly = true,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        surface.Children.Add(editor);
        var doc = new FlowDocument { PagePadding = new Thickness(10), FontSize = 17, FontFamily = FontFamily };
        foreach (var paragraph in note.Paragraphs)
        {
            var p = new Paragraph { Margin = new Thickness(0) };
            foreach (var part in paragraph)
                if (part.Image is Guid id) p.Inlines.Add(new InlineUIContainer(NoteImage(id)));
                else p.Inlines.Add(new Run(part.Text));
            doc.Blocks.Add(p);
        }
        if (doc.Blocks.Count == 0) doc.Blocks.Add(new Paragraph { Margin = new Thickness(0) });
        editor.Document = doc;
        editor.TextChanged += (_, _) => Changed();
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
        tools.Children.Add(Button("图片", () => PickImage(InsertImage)));
        Button width = new(), height = new();
        void Format()
        {
            doc.PageWidth = note.ColumnWidth ?? double.NaN;
            doc.LineHeight = note.LineHeight ?? double.NaN;
            width.Content = note.ColumnWidth == null ? "锁定列宽" : "自动换行";
            height.Content = note.LineHeight == null ? "锁定行高" : "自动行高";
        }
        width = Button("", () => { note.ColumnWidth = note.ColumnWidth == null ? Math.Max(120, editor.ViewportWidth) : null; Format(); Changed(); });
        height = Button("", () => { note.LineHeight = note.LineHeight == null ? 30 : null; Format(); Changed(); });
        tools.Children.Add(width); tools.Children.Add(height); Format();
    }
    void PickImage(Action<Guid> insert)
    {
        dialog = true;
        try
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
            if (picker.ShowDialog(this) != true) return;
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(picker.FileName);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            insert(Store.Import(image));
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or FileFormatException)
        { MessageBox.Show(this, "无法读取图片。" + e.Message); }
        finally { dialog = false; }
    }
    Image NoteImage(Guid id)
    {
        var image = Store.Image(id);
        image.MaxWidth = 220; image.MaxHeight = 180;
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
                case InlineUIContainer { Child: Image { Tag: Guid id } }: yield return new("", id); break;
                case Span span:
                    foreach (var part in ReadParts(span.Inlines)) yield return part;
                    break;
            }
    }
    void CaptureNote() => note.Paragraphs = editor.Document.Blocks.OfType<Paragraph>()
        .Select(p => ReadParts(p.Inlines).ToList()).ToList();
}
