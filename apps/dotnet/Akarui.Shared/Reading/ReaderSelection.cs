namespace Akarui.Shared.Reading;

/// <summary>
/// Secondary click starts a sentence. In explicit selection mode, the first word starts the
/// sentence and subsequent clicks adjust the other endpoint without taking over scrolling.
/// </summary>
public sealed class ReaderSelection
{
    private ReadingRange? anchor;
    public ReadingRange? Range { get; private set; }
    public bool IsActive { get; private set; }

    public string Hint => anchor is null
        ? "Choose a word to select its sentence."
        : "Choose the other end of the passage, or right-click to start again.";

    public void Begin()
    {
        IsActive = true;
        anchor = null;
        Range = null;
    }

    public bool Select(ReadingPassages passages, ReadingPiece word, bool startSentence)
    {
        if (startSentence)
        {
            Begin();
        }

        if (!IsActive) return false;
        if (anchor is { } first)
        {
            Range = first.Through(word.Range);
        }
        else
        {
            anchor = word.Range;
            Range = passages.SentenceAt(word);
        }

        return true;
    }

    public void Close()
    {
        IsActive = false;
        anchor = null;
        Range = null;
    }
}
