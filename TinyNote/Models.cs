global using System;
global using System.Collections.Generic;
global using System.Linq;
global using System.IO;
global using System.Windows;
global using System.Windows.Controls;
global using System.Windows.Media;
global using System.Windows.Input;
global using System.Windows.Threading;

namespace TinyNote;

public enum Kind { Note, Todo, Board }
public sealed class TodoItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Text { get; set; } = "";
    public DateTimeOffset? Completed { get; set; }
    public DateTimeOffset? Archived { get; set; }
}

public sealed record InlinePart(string Text, Guid? Image = null, double? Width = null, double? Height = null);
public sealed record BoardObject(double X, double Y, double Width, double Height, string Text, Guid? Image, bool Sized = false);
public sealed record Layout(double X, double Y, double Width, double Height, bool Visible, double Zoom = 1);

public sealed record StickerGroup(Guid Id, string Name)
{
    public static StickerGroup Default => new(Guid.Empty, Tr("group.default"));
}

sealed record GroupState(Guid Selected, List<StickerGroup> Custom);

public class StickerAppearance
{
    public static (string Name, string Color)[] Palette =>
        [(Tr("color.yellow"), "#FFF1C7"), (Tr("color.green"), "#D9F5E6"), (Tr("color.blue"), "#E4EEFF"), (Tr("color.pink"), "#FFE4E9"), (Tr("color.white"), "#F5F6F7")];
    public string Color { get; set; } = "#FFF1C7";
    public double Opacity { get; set; } = .86;
    public bool Blur { get; set; } = true;
    public bool Pinned { get; set; } = true;
}

public sealed class Sticker : StickerAppearance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    // Stickers saved before groups existed naturally deserialize into the default group.
    public Guid GroupId { get; set; }
    public Kind Kind { get; set; }
    public string Name { get; set; } = "";
    public double? ColumnWidth { get; set; }
    public double? LineHeight { get; set; }
    public List<List<InlinePart>> Paragraphs { get; set; } = [];
    public List<TodoItem> Tasks { get; set; } = [];
    public List<BoardObject> Objects { get; set; } = [];
    public byte[] Ink { get; set; } = [];
    public DateTimeOffset? DeletedAt { get; set; }
    public bool ContentEdited { get; set; }
    public HashSet<Guid> ClearedImages { get; set; } = [];
    public IEnumerable<Guid> Images() => Paragraphs.SelectMany(p => p).Select(p => p.Image)
        .Concat(Objects.Select(o => o.Image)).OfType<Guid>();
    internal ClearedContent? UndoClear { get; set; }
}

sealed record ClearedContent(List<List<InlinePart>> Paragraphs, List<TodoItem> Tasks, List<BoardObject> Objects, byte[] Ink);

public static class ArchiveService
{
    public static void SetDone(TodoItem item, bool done, DateTimeOffset now)
    {
        item.Completed = done ? now : null;
        item.Archived = null;
    }

    public static bool Check(Sticker sticker, DateTimeOffset now, TimeSpan delay)
    {
        bool changed = false;
        foreach (var item in sticker.Tasks)
            if (item.Archived == null && item.Completed is { } time && now - time >= delay)
            {
                item.Archived = now;
                changed = true;
            }
        return changed;
    }
}
