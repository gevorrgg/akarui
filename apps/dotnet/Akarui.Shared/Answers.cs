using System.Text.Json;

namespace Akarui.Shared;

/// <summary>
/// The answers the engine expects, one per kind of question, so that interfaces do not have to know
/// the JSON. See AnswerByKind in engine/questions/types.ts.
/// </summary>
public static class Answers
{
    /// <summary>The value of the chosen option, or null when the time ran out.</summary>
    public static object? Choice(string? value) => value;

    public static object Selection(IEnumerable<string> values) => values.ToArray();

    public static object Typing(string text) => text;

    /// <summary>The drawing exactly as the engine's drawing judge returned it.</summary>
    public static object Drawing(JsonElement judgedDrawing) => judgedDrawing;

    /// <summary>One judged drawing for each kanji of the word, in order.</summary>
    /// <param name="hasSeenReading">Whether the learner asked for the reading, which counts for less.</param>
    public static object WordDrawing(IEnumerable<JsonElement> judgedDrawings, bool hasSeenReading) => new { drawings = judgedDrawings.ToArray(), hasSeenReading };

    /// <summary>The stroke the learner tapped as the one that is out of order.</summary>
    public static object StrokeOrder(int strokeIndex) => strokeIndex;

    /// <summary>Keep the first incorrect right-hand label for each left tile, even after a later correction.</summary>
    public static object Pairing(IEnumerable<string> mistakenPairIds, IReadOnlyDictionary<string, string>? mistakenAnswers = null) =>
        new { mistakenIds = mistakenPairIds.ToArray(), mistakenAnswers = mistakenAnswers is { Count: > 0 } ? mistakenAnswers : null };

    public static object Tiles(IEnumerable<string> tilesInOrder) => tilesInOrder.ToArray();

    /// <summary>For each row of the card: did the learner remember it?</summary>
    public static object CardRecall(IReadOnlyDictionary<string, bool> rememberedRows) => rememberedRows;

    /// <summary>The row the learner thinks is wrong, or "none".</summary>
    public static object Proofreading(string rowOrNone) => rowOrNone;

    /// <summary>For each goal symbol, the symbol the learner picked in the passage.</summary>
    public static object Passage(IReadOnlyDictionary<string, string> pickedSymbols) => pickedSymbols;

    public static object WordSprint(IEnumerable<string> foundWords) => foundWords.ToArray();
}
