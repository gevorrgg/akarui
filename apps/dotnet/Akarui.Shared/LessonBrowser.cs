using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// The current Lessons library stays usable until its replacement arrives. A later choice, even
/// a return to the same script, supersedes both an earlier load and any search in the old library.
/// </summary>
public sealed class LessonBrowser(Func<string, string, Task<DeckLibrary>> fetch)
{
    private CancellationTokenSource? pendingSearch;

    public LessonBrowser(EngineConnection engine)
        : this(engine.GetLessonsAsync)
    {
    }

    public string ShownScript { get; private set; } = "";
    public DeckLibrary Library { get; private set; } = new();
    public bool IsLoading { get; private set; }
    public int Revision { get; private set; }

    /// <summary>Returns true only for the answer the view should display.</summary>
    public async Task<bool> LoadAsync(string script)
    {
        var revision = ++Revision;
        pendingSearch?.Cancel();
        IsLoading = true;

        try
        {
            var next = await fetch(script, "");

            if (revision != Revision)
            {
                return false;
            }

            Library = next;
            ShownScript = script;

            return true;
        }
        catch (Exception) when (revision != Revision)
        {
            return false;
        }
        finally
        {
            if (revision == Revision)
            {
                IsLoading = false;
            }
        }
    }

    /// <summary>Clearing the field cancels both the typing delay and any answer already on its way.</summary>
    public async Task<DeckLibrary?> SearchAsync(string query, bool afterTyping)
    {
        pendingSearch?.Cancel();

        if (query.Length == 0 || IsLoading)
        {
            return null;
        }

        using var search = new CancellationTokenSource();
        pendingSearch = search;

        try
        {
            if (afterTyping)
            {
                await Task.Delay(200, search.Token);
            }

            var results = await fetch(ShownScript, query);

            return search.IsCancellationRequested ? null : results;
        }
        catch (Exception) when (search.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            if (pendingSearch == search)
            {
                pendingSearch = null;
            }
        }
    }

    public void Leave()
    {
        ++Revision;
        pendingSearch?.Cancel();
        IsLoading = false;
    }
}
