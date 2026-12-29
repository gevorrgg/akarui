using System.Text;
using System.Text.Json.Nodes;

namespace Akarui.Shared;

/// <summary>The learner's identity, distinct from training profiles. Only identity commands need image bytes.</summary>
public sealed record LearnerIdentity(string Name, string AvatarId, string? Illustration, string? Photo)
{
    public string? Picture => Photo ?? Illustration;
}

/// <summary>One session-local snapshot for the sidebar and Profile. Refresh after replacing the learner,
/// not when a chart changes. Late receipts never undo a more recent edit or sync.</summary>
public sealed class LearnerIdentityStore(EngineConnection engine)
{
    private int revision;
    public LearnerIdentity Current { get; private set; } = null!;
    public event Action<LearnerIdentity>? Changed;

    public Task ReloadAsync() => ApplyAsync("identity.get");

    public Task SaveAsync(ProfileDraft draft)
    {
        var changes = draft.Changes();
        return changes.Count == 0 ? Task.CompletedTask : ApplyAsync("identity.save", changes);
    }

    private async Task ApplyAsync(string command, JsonObject? arguments = null)
    {
        var requested = ++revision;
        var identity = await engine.SendAsync<LearnerIdentity>(command, arguments);
        if (revision != requested || identity == Current) return;

        Current = identity;
        Changed?.Invoke(identity);
    }

    public async Task SuggestAsync(ProfileDraft draft)
    {
        var proposal = await engine.SendAsync<LearnerIdentity>("identity.suggest", new { previousName = draft.Name });
        draft.UseSuggestion(proposal);
    }
}

/// <summary>Edits stay in the dialog until Save. A name suggestion never replaces a custom photo.</summary>
public sealed class ProfileDraft(LearnerIdentity original)
{
    public string Name { get; set; } = original.Name;
    public string? Photo { get; set; } = original.Photo;
    public string AvatarId { get; private set; } = original.AvatarId;
    public string? Illustration { get; private set; } = original.Illustration;
    public bool CanSave => !string.IsNullOrWhiteSpace(Name) && Name.Trim().EnumerateRunes().Count() <= 80;

    public void UseSuggestion(LearnerIdentity proposal)
    {
        Name = proposal.Name;
        AvatarId = proposal.AvatarId;
        Illustration = proposal.Illustration;
    }

    /// <summary>The distinction between missing and null matters: a removed photograph must sync,
    /// whereas renaming should not overwrite a photograph edited on a different device.</summary>
    public JsonObject Changes()
    {
        var changes = new JsonObject();
        var trimmed = Name.Trim();
        if (trimmed != original.Name) changes["name"] = trimmed;
        if (AvatarId != original.AvatarId) changes["avatarId"] = AvatarId;
        if (Photo != original.Photo) changes["photo"] = Photo;
        return changes;
    }
}
