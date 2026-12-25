namespace Akarui.Shared.Protocol;

/// <summary>How the stars of a character are read aloud and shown in a tooltip.</summary>
public static class MasteryWording
{
    public static string Stars(int starCount, int mostStars) => $"{starCount} of {mostStars} stars";
}
