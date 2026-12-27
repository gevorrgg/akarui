namespace Akarui.Shared.Protocol;

/// <summary>The ID is opaque. In particular a one-character word is not its namesake character.</summary>
public sealed record MarkState(string Id, bool Difficult, bool Saved);

/// <summary>A dictionary lookup may have no unique target, especially in a reading pack.</summary>
public sealed record MarkLookup(MarkState? Mark);

/// <summary>Only returned after checking a question about several different targets.</summary>
public sealed record MarkedTarget(string Text, MarkState Mark);

public sealed record CollectionEntry(string Text, string Reading, string Meaning, MarkState Mark, string MissText);

/// <summary>The engine chooses the practice route for this exact collection, not just its visible page.</summary>
public sealed record CardCollection(
    IReadOnlyList<CollectionEntry> Entries, int Total, string EmptyText, string? QuickId = null);
