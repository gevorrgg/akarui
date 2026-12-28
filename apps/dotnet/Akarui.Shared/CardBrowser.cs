using Akarui.Shared.Protocol;

namespace Akarui.Shared;

/// <summary>
/// A change invalidates the old exam immediately, including while typing. Search spans all
/// scripts and levels, unlike exams: only the engine can say if a search has eligible cards.
/// </summary>
public sealed class CardBrowser(EngineConnection engine)
{
    public const int PageSize = 30;
    public int Offset { get; private set; }

    private CancellationTokenSource? pending;
    private ExamOptions? searchOptions;

    public int Revision { get; private set; }
    public bool IsLoading => pending is not null;
    public bool CanStartExam { get; private set; }

    public void Invalidate()
    {
        ++Revision;
        pending?.Cancel();
        searchOptions = null;
        CanStartExam = false;
    }

    public async Task<BrowseState?> LoadAsync(ExamCategory selection, bool afterTyping = false, int offset = 0)
    {
        Invalidate();
        using var request = new CancellationTokenSource();
        pending = request;

        try
        {
            if (afterTyping)
            {
                await Task.Delay(180, request.Token);
            }

            Task<BrowseState> LoadPageAsync(int start) => engine.GetCardsAsync(
                selection.Script, selection.Level, selection.Filter, selection.Search, selection.SavedOnly, start);

            var start = selection.Script == "words" ? Math.Max(0, offset) : 0;
            var page = await LoadPageAsync(start);
            request.Token.ThrowIfCancellationRequested();

            // A bookmark removal may have emptied the last page while its detail was open.
            if (start > 0 && start >= page.ResultCount)
            {
                start = Math.Max(0, page.ResultCount - 1) / PageSize * PageSize;
                page = await LoadPageAsync(start);
                request.Token.ThrowIfCancellationRequested();
            }

            Offset = start;
            var hasCards = page.ResultCount > 0;

            if (hasCards && !page.IsWords && page.Search.Length > 0)
            {
                var options = await engine.SendAsync<ExamOptions>("exam.options", ExamCategory.From(page));
                request.Token.ThrowIfCancellationRequested();
                searchOptions = options;
                hasCards = options.Modes.Any(mode => mode.Count > 0);
            }

            CanStartExam = hasCards;

            return page;
        }
        catch (Exception) when (request.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            if (pending == request)
            {
                pending = null;
            }
        }
    }

    public Task<ExamOptions> GetOptionsAsync(ExamCategory category) =>
        searchOptions is not null ? Task.FromResult(searchOptions) : engine.SendAsync<ExamOptions>("exam.options", category);
}
