namespace Akarui.Shared.Reading;

/// <summary>Which furigana the reader shows: all, only over kanji the learner has not made strong, or none.</summary>
public enum FuriganaMode
{
    All,
    NewKanji,
    None,
}

public static class FuriganaModes
{
    public static string Raw(this FuriganaMode mode) => mode switch
    {
        FuriganaMode.All => "all",
        FuriganaMode.None => "none",
        _ => "newKanji",
    };

    public static string Label(this FuriganaMode mode) => mode switch
    {
        FuriganaMode.All => "All",
        FuriganaMode.None => "None",
        _ => "New Kanji",
    };

    public static FuriganaMode FromRaw(string? raw) => raw switch
    {
        "all" => FuriganaMode.All,
        "none" => FuriganaMode.None,
        _ => FuriganaMode.NewKanji,
    };

    /// <summary>The readings of a piece this mode shows.</summary>
    public static IReadOnlyList<Ruby> Shown(this FuriganaMode mode, ReadingPiece piece, ReaderProfile profile) => mode switch
    {
        FuriganaMode.None => [],
        FuriganaMode.All => piece.Ruby,
        _ => piece.Ruby.Where(ruby =>
        {
            var end = Math.Min(piece.Text.Length, ruby.Offset + ruby.Length);

            return ruby.Offset < end && ReaderProfile.KanjiIn(piece.Text[ruby.Offset..end]).Any(symbol => !profile.IsStrong(symbol));
        }).ToList(),
    };
}
