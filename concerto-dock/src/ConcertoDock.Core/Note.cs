using System.Text.Json.Serialization;

namespace ConcertoDock.Core;

/// <summary>Catatan di widget desktop. Baris pertamanya menjadi judul.</summary>
public sealed record Note(string Title = "", string Text = "")
{
    public const int TitleLimit = 120, TextLimit = 10_000;

    [JsonIgnore] public bool IsEmpty => string.IsNullOrWhiteSpace(Title) && string.IsNullOrWhiteSpace(Text);

    /// <summary>Judul dan isinya, untuk disalin ke aplikasi lain.</summary>
    [JsonIgnore] public string Whole => (Title.Trim(), Text.Trim()) switch
    {
        (var title, "") => title,
        ("", var text) => text,
        var (title, text) => $"{title}\r\n{text}",
    };

    /// <summary>Memisahkan baris pertama dari sisanya. Baris kosong di depannya dibuang.</summary>
    public static (string First, string Others) Split(string text)
    {
        text = text.TrimStart('\r', '\n');
        int end = text.AsSpan().IndexOfAny('\r', '\n');
        if (end < 0) return (text, "");
        int next = text[end] == '\r' && end + 1 < text.Length && text[end + 1] == '\n' ? end + 2 : end + 1;
        return (text[..end], text[next..]);
    }

    /// <summary>Membetulkan isi dari file pengaturan.</summary>
    public static Note Clean(Note? note) => new(Cut(note?.Title, TitleLimit), Cut(note?.Text, TextLimit));

    /// <summary>Memotong tulisan tanpa membelah emoji.</summary>
    public static string Cut(string? text, int limit)
    {
        if (text is null || limit <= 0) return "";
        if (text.Length <= limit) return text;
        return text[..(char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit)];
    }
}
