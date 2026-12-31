using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TinyNote;

sealed class StickerViewModel(Sticker note) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    void Notify([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));

    public string Title => note.Name + " · TinyNote";
    public bool Editing { get; private set; }
    public void SetEditing(bool value)
    {
        Editing = value;
        Notify(nameof(Editing));
    }
    public bool Pinned => note.Pinned;
    public Brush Background
    {
        get
        {
            var brush = Ui.Paint(note.Color);
            brush.Opacity = note.Opacity;
            return brush;
        }
    }
    public void RefreshAppearance()
    {
        Notify(nameof(Pinned));
        Notify(nameof(Background));
    }
}
