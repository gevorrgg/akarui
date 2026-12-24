namespace Akarui.Shared.Protocol;

/// <summary>The names of a card's rows as the learner reads them, from the engine's row ids.</summary>
public static class CardRowNames
{
    /// <summary>
    /// The row's name: "Meaning", "On’yomi" or "Kun’yomi"; another id is shown as it is.
    /// </summary>
    /// <param name="row">The engine's id of the row: "meaning", "on" or "kun".</param>
    public static string Of(string row)
    {
        return row switch
        {
            "meaning" => "Meaning",
            "on" => "On’yomi",
            "kun" => "Kun’yomi",
            _ => row,
        };
    }
}
