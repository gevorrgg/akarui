using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Linux.Views;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux;

/// <summary>Moving between pages, starting a study session, and opening a character.</summary>
public sealed partial class MainWindow
{
    private void OnPageChosen(string chosenPage)
    {
        if (split.GetCollapsed())
        {
            split.SetShowSidebar(false);
        }

        var isAlreadyShown = chosenPage == currentPage && currentView is not null && currentView is not SessionView;

        if (!isAlreadyShown)
        {
            ShowPage(chosenPage);
        }
    }

    private int viewRequestNumber;

    /// <summary>
    /// Shows a page once it has what it needs; the stack slides to it from the side it lies on
    /// in the switcher. A page the learner has already moved past is dropped.
    /// </summary>
    private void ShowPage(string page)
    {
        if (app is null)
        {
            return;
        }

        currentPage = page;
        var view = CreateView(page);
        currentView?.Leave();
        currentView = view;

        sidebar.MarkPageAsShown(DesktopPages.SidebarSelection(page));

        _ = LoadAndShowAsync(view, () =>
        {
            var host = pageHosts[page];
            if (host.GetFirstChild() != view.Widget)
            {
                Ui.RemoveAllChildren(host);
                host.Append(view.Widget);
            }
            pageSlides.SetVisibleChildName(page);
            modeStack.SetVisibleChildName("pages");
        });
    }

    private async Task LoadAndShowAsync(AppView view, Action show)
    {
        var requestNumber = ++viewRequestNumber;

        try
        {
            await view.LoadAsync();
        }
        catch (Exception error)
        {
            // A superseded page must not present a dialog over the new destination.
            if (requestNumber != viewRequestNumber) return;
            await ShowErrorAsync("Something went wrong", error);

            return;
        }

        var isStillWanted = requestNumber == viewRequestNumber;

        if (isStillWanted)
        {
            show();
        }
    }

    private ProfileView? profileView;

    private AppView CreateView(string page)
    {
        return page switch
        {
            "cards" => new CardsView(app!, this),
            "decks" => new DecksView(app!, this),
            "reading" => new ReadingView(app!, this),
            "exercises" => new ExercisesView(app!, this),
            "profile" => profileView ??= new ProfileView(app!, this),
            "settings" => new SettingsView(app!, this),
            _ => new LearnView(app!, this),
        };
    }

    public void ShowLearn()
    {
        ShowPage("learn");
    }

    public void ShowPageNamed(string page)
    {
        ShowPage(page);
    }

    public void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null)
    {
        var session = new SessionView(app!, this, onlySymbols, focus, currentPage);
        currentView?.Leave();
        currentView = session;

        _ = LoadAndShowAsync(session, () =>
        {
            Ui.RemoveAllChildren(sessionHost);
            sessionHost.Append(session.Widget);
            modeStack.SetVisibleChildName("session");
        });
    }

    public async Task OpenCharacterAsync(string symbol)
    {
        try
        {
            var viewBefore = currentView;
            var dialog = new CharacterDialog(app!, this, symbol);
            await dialog.ShowAsync();

            // Its progress may have changed; unless the dialog started a session, show it again.
            var isStillOnSamePage = currentView == viewBefore;
            var isOnBrowsingPage = currentView is CardsView or LearnView or ProfileView;

            if (isStillOnSamePage && currentView is CardsView cards)
            {
                await cards.RefreshAsync();
            }
            else if (isStillOnSamePage && isOnBrowsingPage)
            {
                ShowPage(currentPage);
            }
        }
        catch (Exception error)
        {
            await ShowErrorAsync("This card could not be opened", error);
        }
    }
}
