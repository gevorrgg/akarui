namespace Akarui.Shared;

/// <summary>
/// Tracks the two columns separately: an exam locks the pair as chosen, even when its IDs differ.
/// In study, a mistake is recorded but the learner can keep trying both tiles.
/// </summary>
public sealed class PairingSelections(bool isExam)
{
    private readonly HashSet<string> usedLeft = [];
    private readonly HashSet<string> usedRight = [];
    private readonly Dictionary<string, string> mistakes = [];

    public int Count => usedLeft.Count;

    public bool IsUsed(string side, string id) => (side == "left" ? usedLeft : usedRight).Contains(id);

    public bool TryPair(string leftId, string rightId, string rightLabel)
    {
        if (usedLeft.Contains(leftId) || usedRight.Contains(rightId))
        {
            return false;
        }

        if (leftId != rightId)
        {
            mistakes.TryAdd(leftId, rightLabel);

            if (!isExam)
            {
                return false;
            }
        }

        usedLeft.Add(leftId);
        usedRight.Add(rightId);

        return true;
    }

    public object Answer() => Answers.Pairing(mistakes.Keys, mistakes);
}
