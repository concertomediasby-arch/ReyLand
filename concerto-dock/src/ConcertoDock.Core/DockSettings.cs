using System.Text.Json;
using System.Text.Json.Serialization;

namespace ConcertoDock.Core;

[JsonConverter(typeof(JsonStringEnumConverter<DockTheme>))]
public enum DockTheme { Terang, Gelap, Windows }

/// <summary>Kartu di baris modul, sesuai urutan tampilnya.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ModuleKind>))]
public enum ModuleKind { Jam, Musik, Baterai, Sistem, Fokus, Tugas, Salat, Cuaca, Air }

/// <summary>Seberapa besar ikon dock membesar di bawah kursor.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MagnifyLevel>))]
public enum MagnifyLevel { Mati, Kecil, Sedang, Besar }

/// <summary>Yang dilakukan dock saat areanya ditempati jendela.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<WhenCovered>))]
public enum WhenCovered { Sembunyi, Mengecil, Tetap }

public sealed record TodoItem(Guid Id, string Text, bool Done);

public sealed class DockSettings
{
    public DockTheme Theme { get; set; } = DockTheme.Terang;
    public bool ReplaceTaskbar { get; set; }
    public bool ShowNotch { get; set; } = true;
    public bool ShowModules { get; set; } = true;

    public WhenCovered WhenCovered { get; set; }

    /// <summary>Nama lama dari pilihan di atas, hanya dibaca dari pengaturan versi 0.14 ke bawah.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? ShrinkForWindows { get; set; }

    public MagnifyLevel Magnify { get; set; } = MagnifyLevel.Sedang;

    /// <summary>Notch terbuka saat disentuh kursor. Kalau mati, notch dibuka dengan klik.</summary>
    public bool NotchOnHover { get; set; } = true;

    /// <summary>Bar ikon di notch hanya muncul saat kursor diarahkan ke tempatnya.</summary>
    public bool HideNotchBar { get; set; } = true;

    /// <summary>Detik sampai halaman notch berganti sendiri selama terbuka. 0 berarti tidak berganti.</summary>
    public int PageSeconds { get; set; } = 8;

    /// <summary>Panel notch yang terbuka tampil lebih besar.</summary>
    public bool LargeNotch { get; set; }

    /// <summary>Notch yang tertutup mengecil jadi garis tipis setelah didiamkan.</summary>
    public bool RestNotch { get; set; } = true;

    /// <summary>Notifikasi Windows tampil sebentar di notch.</summary>
    public bool Notices { get; set; } = true;

    /// <summary>Hanya nama aplikasinya yang tampil, tanpa pengirim dan isi pesan.</summary>
    public bool HideNoticeText { get; set; }

    /// <summary>Notch menipis saat jendela memenuhi layar.</summary>
    public bool SlimNotch { get; set; } = true;

    /// <summary>Gambar lagu dan batang musik di notch yang tertutup.</summary>
    public bool NotchMusic { get; set; } = true;

    public FocusLengths Focus { get; set; } = new();
    public bool FocusSound { get; set; } = true;

    /// <summary>Dipakai jadwal salat dan cuaca. Null selama belum dipilih; aplikasi tidak menebak kota.</summary>
    public City? City { get; set; }

    public bool PrayerSound { get; set; } = true;

    /// <summary>Satu-satunya fitur yang memakai internet, jadi bisa dimatikan.</summary>
    public bool Weather { get; set; } = true;

    /// <summary>Riwayat clipboard. Mati sampai dinyalakan sendiri, karena yang disalin bisa bersifat pribadi.</summary>
    public bool Clipboard { get; set; }

    public bool ClipboardImages { get; set; } = true;
    public int ClipboardLimit { get; set; } = 20;

    /// <summary>Menit sebelum waktu salat. 0 berarti tanpa pengingat.</summary>
    public int PrayerReminder { get; set; }

    /// <summary>Tampilan gelap untuk jendela Pengaturan, terpisah dari tema dock.</summary>
    public bool DarkSettings { get; set; } = true;

    public List<ModuleKind> Modules { get; set; } = [ModuleKind.Jam, ModuleKind.Musik, ModuleKind.Baterai, ModuleKind.Sistem];
    public List<PinnedApp> Pins { get; set; } = [];

    public List<TodoItem> Tasks { get; set; } = [];

    public WaterPlan Water { get; set; } = new();

    /// <summary>Letak file yang dititipkan di rak pada notch, yang terbaru di depan.</summary>
    public List<string> Shelf { get; set; } = [];

    /// <summary>File keluar dari rak begitu selesai diseret ke tempat lain.</summary>
    public bool ShelfRemoveUsed { get; set; }

    /// <summary>Widget di desktop, sesuai urutan ditambahkan.</summary>
    public List<WidgetSpot> Widgets { get; set; } = [];

    /// <summary>Menyembunyikan semua widget tanpa menghapus susunannya.</summary>
    public bool ShowWidgets { get; set; } = true;

    public WidgetScale WidgetScale { get; set; } = WidgetScale.Sedang;

    /// <summary>Folder untuk widget Foto. Null selama belum dipilih; aplikasi tidak membuka folder foto sendiri.</summary>
    public string? PhotoFolder { get; set; }

    public int PhotoMinutes { get; set; } = 10;

    /// <summary>Isi widget Catatan. Tetap ada walau widgetnya dihapus dari desktop.</summary>
    public Note Note { get; set; } = new();

    /// <summary>Menambah atau menghapus widget. Kalau desktop penuh, widget tetap tercatat dan tampil begitu ada tempat.</summary>
    public void ToggleWidget(WidgetKind kind, WidgetGrid grid)
    {
        if (Widgets.RemoveAll(w => w.Kind == kind) > 0) return;
        var sizes = WidgetSpot.SizesOf(kind);
        Widgets.Add(sizes.Select(size => grid.Free(kind, size, Widgets)).FirstOrDefault(spot => spot is not null) ?? new(kind, sizes[0], 0, 0));
    }

    public void ToggleModule(ModuleKind module)
    {
        if (!Modules.Remove(module)) Modules.Add(module);
    }

    /// <summary>Kartu fitur yang sedang diatur ikut tampil saat kota pertama kali dipilih, dan tidak dipaksakan lagi setelah itu.</summary>
    public void ChooseCity(City city, ModuleKind card = ModuleKind.Salat)
    {
        if (City is null && !Modules.Contains(card)) Modules.Add(card);
        City = city;
    }

    public bool AddTask(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return false;
        Tasks.Add(new(Guid.NewGuid(), text, false));
        return true;
    }

    public void ToggleTask(Guid id)
    {
        int at = Tasks.FindIndex(t => t.Id == id);
        if (at >= 0) Tasks[at] = Tasks[at] with { Done = !Tasks[at].Done };
    }

    /// <summary>Tulisan kosong diabaikan, supaya tugas tidak hilang karena salah hapus huruf.</summary>
    public bool RenameTask(Guid id, string text)
    {
        text = text.Trim();
        int at = Tasks.FindIndex(t => t.Id == id);
        if (at < 0 || text.Length == 0 || Tasks[at].Text == text) return false;
        Tasks[at] = Tasks[at] with { Text = text };
        return true;
    }

    public void RemoveTask(Guid id) => Tasks.RemoveAll(t => t.Id == id);

    public int ClearDoneTasks() => Tasks.RemoveAll(t => t.Done);

    public bool IsPinned(string key) => Pins.Any(p => p.Key == key);

    public bool Pin(PinnedApp app)
    {
        if (IsPinned(app.Key)) return false;
        Pins.Add(app);
        return true;
    }

    public bool Unpin(string key) => Pins.RemoveAll(p => p.Key == key) > 0;

    public bool Move(string key, int step)
    {
        int from = Pins.FindIndex(p => p.Key == key), to = from + step;
        if (from < 0 || to < 0 || to >= Pins.Count) return false;
        (Pins[from], Pins[to]) = (Pins[to], Pins[from]);
        return true;
    }
}

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>Null kalau belum pernah disimpan. File rusak dipindahkan ke .rusak, tidak dihapus.</summary>
    public DockSettings? Load()
    {
        if (!File.Exists(path)) return null;
        try
        {
            var loaded = JsonSerializer.Deserialize<DockSettings>(File.ReadAllText(path), Json);
            if (loaded is not null)
            {
                loaded.Pins = (loaded.Pins ?? []).Where(p => p is { Key.Length: > 0, Target.Length: > 0 }).Select(BuiltinApps.Resolve).DistinctBy(p => p.Key).ToList();
                loaded.Tasks = (loaded.Tasks ?? []).Where(t => t is { Text.Length: > 0 }).ToList();
                loaded.Shelf = (loaded.Shelf ?? []).Where(f => !string.IsNullOrWhiteSpace(f)).Take(Shelf.Limit).ToList();
                if (loaded.ShrinkForWindows == false) loaded.WhenCovered = WhenCovered.Tetap;
                loaded.ShrinkForWindows = null;
                loaded.Focus ??= new();
                (loaded.Water ??= new()).Clean();
                if (loaded.City is { IsValid: false }) loaded.City = null;
                if (!PageTurn.Choices.Contains(loaded.PageSeconds)) loaded.PageSeconds = 8;
                loaded.PrayerReminder = Math.Clamp(loaded.PrayerReminder, 0, 60);
                if (!ClipHistory.Limits.Contains(loaded.ClipboardLimit)) loaded.ClipboardLimit = 20;
                loaded.Widgets = WidgetSpot.Clean(loaded.Widgets);
                if (string.IsNullOrWhiteSpace(loaded.PhotoFolder)) loaded.PhotoFolder = null;
                if (!Photos.Intervals.Contains(loaded.PhotoMinutes)) loaded.PhotoMinutes = 10;
                loaded.Note = Note.Clean(loaded.Note);
                loaded.Modules = (loaded.Modules ?? []).Distinct().ToList();
                return loaded;
            }
        }
        catch (JsonException) { }
        File.Move(path, path + ".rusak", overwrite: true);
        return null;
    }

    /// <summary>Ditulis ke file sementara dulu, supaya pengaturan tidak rusak kalau laptop mati di tengah jalan.</summary>
    public void Save(DockSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(settings, Json));
        File.Move(path + ".tmp", path, overwrite: true);
    }
}
