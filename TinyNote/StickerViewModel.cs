using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TinyNote;

sealed class StickerViewModel(Sticker note, Action changed) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Notify([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    public string Title => note.Name + " · TinyNote";
    public bool Editing { get; private set; }
    public Visibility Toolbar => Editing ? Visibility.Visible : Visibility.Collapsed;
    public void SetEditing(bool value)
    {
        Editing = value;
        Notify(nameof(Editing));
        Notify(nameof(Toolbar));
    }
    public bool Pinned
    {
        get => note.Pinned;
        set { note.Pinned = value; Notify(); changed(); }
    }
    public Brush Background
    {
        get
        {
            var brush = Ui.Paint(note.Color);
            brush.Opacity = note.Opacity;
            return brush;
        }
    }
    public void SetTint(string color, double opacity)
    {
        note.Color = color;
        note.Opacity = opacity;
        Notify(nameof(Background));
        changed();
    }
}
