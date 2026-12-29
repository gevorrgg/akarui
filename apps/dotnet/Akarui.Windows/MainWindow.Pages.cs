using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Akarui.Windows;

/// <summary>Moving between pages, starting a study session, and opening a character.</summary>
public sealed partial class MainWindow
{
    private void OnNavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem { Tag: string page }) return;
        if (page == currentPage && currentView is not null and not SessionView) return;
        ShowPage(page);
    }

    private void ShowPage(string page)
    {
        if (app is null)
        {
            return;
        }

        currentPage = page;
        var view = CreateView(page);
        var selection = DesktopPages.SidebarSelection(page);
        profileButton.IsChecked = selection == "profile";
        if (selection == "profile") navigation.SelectedItem = null;
        var position = Array.IndexOf(PageOrder, selection) + (selection == page ? 0 : 1);
        ShowView(view, position);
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

    private int viewRequestNumber;

    /// <summary>
    /// Shows a view once it has what it needs, sliding from the side it lies on: pages further
    /// down the menu come from the right, a study session comes from the right and goes back to
    /// the left. A view the learner has already moved past is dropped.
    /// </summary>
    private void ShowView(AppView view, int position)
    {
        currentView?.Leave();
        currentView = view;
        _ = LoadAndSlideInAsync(view, position);
    }

    private async Task LoadAndSlideInAsync(AppView view, int position)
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

        if (!isStillWanted)
        {
            return;
        }

        var direction = ChooseSlideDirection(position);
        currentPagePosition = position;

        var isSession = view is SessionView;
        navigation.IsPaneVisible = !isSession;
        contentArea.CornerRadius = isSession ? new CornerRadius(0) : new CornerRadius(8, 0, 0, 0);
        Motion.SlideTo(pageHost, view, direction, app!.Theme.UsesAnimations);
    }

    private SlideDirection ChooseSlideDirection(int nextPosition)
    {
        var isEnteringSession = nextPosition == SessionPosition;
        var isLeavingSession = currentPagePosition == SessionPosition;

        if (isEnteringSession)
        {
            return SlideDirection.FromRight;
        }

        if (isLeavingSession)
        {
            return SlideDirection.FromLeft;
        }

        var isFurtherDown = nextPosition >= currentPagePosition;

        return isFurtherDown ? SlideDirection.FromRight : SlideDirection.FromLeft;
    }

    public void ShowLearn() => ShowPageNamed("learn");

    /// <summary>Shows a page by name, choosing it in the menu (which shows it).</summary>
    public void ShowPageNamed(string page)
    {
        page = DesktopPages.Destination(page);
        if (DesktopPages.SidebarSelection(page) == "profile")
        {
            ShowPage(page);
            return;
        }

        var item = navigation.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(item => (string)item.Tag == page);

        if (item is null)
        {
            return;
        }

        if (ReferenceEquals(navigation.SelectedItem, item))
        {
            ShowPage(page);
        }
        else
        {
            navigation.SelectedItem = item;
        }
    }

    public void StartSession(IReadOnlyList<string>? onlySymbols = null, SessionFocus? focus = null)
    {
        ShowView(new SessionView(app!, this, onlySymbols, focus, currentPage), SessionPosition);
    }

    public async Task OpenCharacterAsync(string symbol)
    {
        try
        {
            var viewBefore = currentView;
            var dialog = new CharacterDialog(app!, this, symbol);
            await dialog.ShowAsync();

            // The page stays as it was, unless what it shows was changed; then it is brought up to date in place.
            var isStillOnSamePage = currentView == viewBefore;
            var isOnBrowsingPage = currentView is CardsView or LearnView or ProfileView or DecksView;
            var showsOldState = dialog.HasChangedCharacter && isStillOnSamePage && isOnBrowsingPage;

            if (showsOldState)
            {
                await currentView!.RefreshAsync();
            }
        }
        catch (Exception error)
        {
            await ShowErrorAsync("This card could not be opened", error);
        }
    }
}
