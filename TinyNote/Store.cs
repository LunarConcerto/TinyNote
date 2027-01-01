using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Windows.Media.Imaging;

namespace TinyNote;

sealed class Store : IDisposable
{
    readonly SqliteConnection db;
    readonly string assets;
    public Store(string root)
    {
        assets = Directory.CreateDirectory(Path.Combine(root, "Assets")).FullName;
        db = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(root, "notes.db"), Pooling = false }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS notes(id TEXT PRIMARY KEY, data TEXT NOT NULL, revision INTEGER);
            CREATE TABLE IF NOT EXISTS initialized(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS layouts(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS sticker_groups(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS hotkeys(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS appearance_defaults(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS sticker_fonts(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS language(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS settings(id TEXT PRIMARY KEY, data TEXT NOT NULL);
            """;
        cmd.ExecuteNonQuery();
    }
    public IEnumerable<T> Load<T>(string table)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = $"SELECT data FROM {table}";
        using var rows = cmd.ExecuteReader();
        while (rows.Read()) yield return JsonSerializer.Deserialize<T>(rows.GetString(0))!;
    }
    public Layout? Position(Guid id)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT data FROM layouts WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return cmd.ExecuteScalar() is string data ? JsonSerializer.Deserialize<Layout>(data) : null;
    }
    public void Save(Sticker s) => Write("notes", s.Id, s);
    public void Purge(Sticker note)
    {
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "DELETE FROM layouts WHERE id=$id; DELETE FROM notes WHERE id=$id";
        cmd.Parameters.AddWithValue("$id", note.Id.ToString());
        cmd.ExecuteNonQuery();
        transaction.Commit();

        var unused = note.Images().Concat(note.ClearedImages).ToHashSet();
        if (unused.Count == 0) return;
        foreach (var other in Load<Sticker>("notes"))
        {
            unused.ExceptWith(other.Images());
            unused.ExceptWith(other.ClearedImages);
        }
        foreach (var id in unused)
        {
            try { File.Delete(Path.Combine(assets, id + ".png")); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { System.Diagnostics.Trace.WriteLine(ex); }
        }
    }
    public void SaveGroupMove(GroupState groups, Sticker note)
    {
        using var transaction = db.BeginTransaction();
        Write("sticker_groups", Guid.Empty, groups, transaction);
        Write("notes", note.Id, note, transaction);
        transaction.Commit();
    }
    public void Write(string table, Guid id, object value, SqliteTransaction? transaction = null)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = table == "notes"
            ? "INSERT INTO notes VALUES($id,$data,1) ON CONFLICT(id) DO UPDATE SET data=$data, revision=revision+1"
            : $"INSERT OR REPLACE INTO {table} VALUES($id,$data)";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(value));
        cmd.ExecuteNonQuery();
    }
    public Guid Import(BitmapSource source)
    {
        var id = Guid.NewGuid();
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var file = File.Create(Path.Combine(assets, id + ".png"));
        encoder.Save(file);
        return id;
    }
    public Image Image(Guid id)
    {
        var image = new Image { Tag = id, Stretch = Stretch.Uniform };
        var file = Path.Combine(assets, id + ".png");
        if (File.Exists(file))
        {
            using var input = File.OpenRead(file);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = input;
            bitmap.EndInit();
            bitmap.Freeze();
            image.Source = bitmap;
        }
        return image;
    }
    public void Dispose() => db.Dispose();
}
