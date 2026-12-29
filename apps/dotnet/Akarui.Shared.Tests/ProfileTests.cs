using Akarui.Shared.Protocol;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Akarui.Shared.Tests;

/// <summary>Run the shared desktop profile against the packaged engine and temporary SQLite files.</summary>
public sealed class ProfileTests
{
    [Theory]
    [InlineData("exercises")]
    [InlineData("settings")]
    [InlineData("progress")]
    public void ChildrenAndLegacyLinksSelectOnlyThePinnedProfileRow(string route)
    {
        Assert.Equal("profile", DesktopPages.Ordered.Last().Name);
        Assert.Equal("reading", DesktopPages.Ordered[2].Name);
        Assert.DoesNotContain(DesktopPages.Ordered, page => page.Name == route);
        Assert.Equal("profile", DesktopPages.SidebarSelection(DesktopPages.Destination(route)));
        Assert.Equal(route == "progress" ? "profile" : route, DesktopPages.Destination(route));
    }

    [Fact]
    public void PartialEditsDoNotOverwriteFieldsSyncedWhileTheDialogWasOpen()
    {
        var original = new LearnerIdentity("Curious Neko", "neko", "cat-art", "photo");
        var draft = new ProfileDraft(original) { Name = "  Curious Neko " };
        Assert.Empty(draft.Changes());
        draft.Photo = null;
        Assert.Equal("photo", Assert.Single(draft.Changes()).Key);
        draft.Photo = original.Photo;
        draft.Name = "Other name";
        Assert.Equal("name", Assert.Single(draft.Changes()).Key);
        draft.UseSuggestion(original with { AvatarId = "sakura", Illustration = "flower" });
        Assert.Equal("avatarId", Assert.Single(draft.Changes()).Key);
    }

    [Fact]
    public void SuggestionsAndPhotoChangesStayInTheDraftUntilSave()
    {
        var original = new LearnerIdentity("Curious Neko", "neko", "cat-art", "photo");
        var draft = new ProfileDraft(original);
        draft.UseSuggestion(new LearnerIdentity("Happy Wasabi", "wasabi", "wasabi-art", null));
        Assert.Equal(original.Photo, draft.Photo);
        draft.Name = "   ";
        Assert.False(draft.CanSave);
        draft.Name = new string('a', 81);
        Assert.False(draft.CanSave);
        draft.Name = "  My Name  ";
        Assert.True(draft.CanSave);
        Assert.Equal("My Name", draft.Changes()["name"]?.GetValue<string>());
        Assert.Equal("wasabi", draft.Changes()["avatarId"]?.GetValue<string>());
        Assert.False(draft.Changes().ContainsKey("photo"));
        draft.Photo = "new";
        Assert.Equal("new", draft.Changes()["photo"]?.GetValue<string>());
        draft.Photo = null;
        Assert.True(draft.Changes().ContainsKey("photo"));
        Assert.Null(draft.Changes()["photo"]);
        Assert.Equal("wasabi-art", draft.Illustration);
        Assert.Equal("photo", original.Picture);
        Assert.Equal("Curious Neko", original.Name);
    }

    [Fact]
    public async Task SavingANamePreservesTheLessonPracticePinsAndOriginalStudyDataAcrossDevices()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("first.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        LearnerIdentity saved;
        using (engine)
        {
            await engine.SendAsync("character.mark-known", new { symbol = "水" });
            var home = await engine.GetHomeAsync();
            var revision = engine.ProgressRevision;
            var identity = new LearnerIdentityStore(engine);
            await identity.ReloadAsync();
            var original = identity.Current;
            Assert.NotEmpty(original.Name);
            Assert.NotEmpty(Convert.FromBase64String(Assert.IsType<string>(original.Illustration)));
            var draft = new ProfileDraft(original);
            await identity.SuggestAsync(draft);
            Assert.NotEqual(original.Name, draft.Name);
            await identity.ReloadAsync();
            Assert.Equal(original, identity.Current);
            draft.Name = "My desktop name";
            await identity.SaveAsync(draft);
            saved = identity.Current;
            await identity.SaveAsync(new ProfileDraft(original));
            Assert.Equal(saved, identity.Current);
            Assert.Equal(draft.Name, saved.Name);
            Assert.Equal(draft.Illustration, saved.Illustration);
            Assert.Equal(revision, engine.ProgressRevision);
            Assert.Same(home, await engine.GetHomeAsync());
            var library = Assert.IsType<PracticeLibrary>(home.QuickPracticeLibrary);
            Assert.DoesNotContain(library.Choices, choice => ExerciseSymbols.For(choice.Id) == ExerciseSymbol.Library);
            await FolderSync.SyncAsync(engine, scratch.Path, "desktop", identity.ReloadAsync);
        }

        var (restarted, start) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = restarted;
        Assert.Equal(saved, await restarted.SendAsync<LearnerIdentity>("identity.get"));
        Assert.Equal(4, start.QuickPractice!.Count);
        Assert.Single(database.LoadProgress().Characters);
        Assert.Equal(0, database.CountReviews());

        using var otherDatabase = ProgressDatabase.Open(scratch.PathOf("second.sqlite"));
        var (other, _) = await EngineTestSetup.StartAsync(otherDatabase, () => EngineTestSetup.ScenarioStart);
        using var secondConnection = other;
        var second = new LearnerIdentityStore(other);
        await second.ReloadAsync();
        var merged = await FolderSync.SyncAsync(other, scratch.Path, "second", second.ReloadAsync);
        Assert.Equal(saved, second.Current);
        Assert.DoesNotContain(saved.Name, merged.StatusText);
        Assert.Single(otherDatabase.LoadProgress().Characters);
        Assert.Equal(0, otherDatabase.CountReviews());
    }

    [Fact]
    public async Task FailedProfileWriteKeepsTheCurrentQuestionAndRestoresThePreviousIdentity()
    {
        using var scratch = new ScratchDirectory();
        using var database = ProgressDatabase.Open(scratch.PathOf("progress.sqlite"));
        var (engine, _) = await EngineTestSetup.StartAsync(database, () => EngineTestSetup.ScenarioStart);
        using var connection = engine;
        var identity = new LearnerIdentityStore(engine);
        await identity.ReloadAsync();
        var original = identity.Current;
        var session = new StudySession(engine);
        await session.StartAsync();
        using var other = new SqliteConnection($"Data Source={database.FilePath};Pooling=False");
        other.Open();
        using var command = other.CreateCommand();
        command.CommandText = """
            CREATE TRIGGER prevent_save BEFORE INSERT ON general
            BEGIN SELECT RAISE(ABORT, 'temporary write failure'); END;
            """;
        command.ExecuteNonQuery();

        var draft = new ProfileDraft(original) { Name = "Not saved" };
        await Assert.ThrowsAsync<SqliteException>(() => identity.SaveAsync(draft));
        Assert.Equal(original, identity.Current);
        Assert.Equal(original, await engine.SendAsync<LearnerIdentity>("identity.get"));
        command.CommandText = "DROP TRIGGER prevent_save";
        command.ExecuteNonQuery();
        Assert.True((await session.ContinueAsync()).IsQuestion);
    }
}
