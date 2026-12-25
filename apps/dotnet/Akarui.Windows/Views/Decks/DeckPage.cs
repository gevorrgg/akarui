using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views;

/// <summary>
/// One deck: what it is, Start Exercise and Add to Study, and its kanji in centred rows, each with its
/// meaning and reading, outlined by how well it is known. A kanji opens the same character dialog as
/// everywhere else; on the learner's own decks a right click offers to take one out.
/// </summary>
public sealed class DeckPage
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly PageStack stack;
    private readonly Action deleted;
    private ScrollViewer? shownPage;
    private readonly Grid pageHost = new();
    private DeckDetail detail;

    public DeckPage(AppState app, INavigator navigator, PageStack stack, DeckDetail detail, Action deleted)
    {
        this.app = app;
        this.navigator = navigator;
        this.stack = stack;
        this.detail = detail;
        this.deleted = deleted;
        Element = pageHost;
        Show();
    }

    public FrameworkElement Element { get; }

    private Theme Theme => app.Theme;

    private UIElement CreateMenuButton()
    {
        var menu = new MenuFlyout();
        var edit = new MenuFlyoutItem { Text = "Edit Lesson…", Icon = new FontIcon { Glyph = Glyphs.Edit, FontFamily = Theme.SymbolFont } };
        edit.Click += (_, _) => _ = EditAsync();
        var delete = new MenuFlyoutItem { Text = "Delete Lesson…", Icon = new FontIcon { Glyph = Glyphs.Delete, FontFamily = Theme.SymbolFont } };
        delete.Click += (_, _) => _ = DeleteAsync();
        menu.Items.Add(edit);
        menu.Items.Add(delete);

        var button = Ui.IconButton(Glyphs.More, "Edit or Delete This Lesson", (sender, _) => menu.ShowAt((FrameworkElement)sender), 36);

        return button;
    }

    /// <summary>Shows the deck again from <see cref="detail"/>, after it was opened, saved or changed elsewhere.</summary>
    private void Show()
    {
        var column = Ui.Column(18);
        column.Children.Add(AboutTheDeck());
        column.Children.Add(DeckActions());

        var isPartlyInStudy = detail.StudyCount > 0 && !detail.IsInStudy;

        if (isPartlyInStudy)
        {
            column.Children.Add(Ui.Muted($"{detail.StudyCount} of {detail.Count} already in My list", Theme, Ui.CaptionSize));
        }

        if (detail.Kanji.Count == 0)
        {
            column.Children.Add(Ui.Muted("No kanji yet. Add kanji to this lesson with Edit Lesson.", Theme));
        }
        else
        {
            column.Children.Add(KanjiGrid());
            column.Children.Add(KnowledgeLegend(detail.StarsExplanation, detail.HasStartedKanji));
            AddWords(column);
        }

        ShowPageWithTitleAndMenu(column);
    }

    /// <summary>The description, then the size and how much is learned, learning and not started.</summary>
    private StackPanel AboutTheDeck()
    {
        var about = Ui.Column(4);

        if (detail.Description.Length > 0)
        {
            about.Children.Add(Ui.Text(detail.Description, Theme, Ui.BodyLargeSize));
        }

        about.Children.Add(Ui.Muted(DeckWording.Progress(detail), Theme));

        return about;
    }

    /// <summary>Start Exercise and Add to Study (or Remove from Study); both off for a deck without kanji.</summary>
    private StackPanel DeckActions()
    {
        var hasKanji = detail.Kanji.Count > 0;

        var start = Ui.PrimaryButton("Start Lesson", (_, _) => navigator.StartSession(detail.Kanji.Select(kanji => kanji.Symbol).ToList()));
        start.IsEnabled = hasKanji;

        var studyLabel = detail.IsInStudy ? "Remove from Study" : "Add to Study";
        var study = Ui.QuietButton(studyLabel, (_, _) => _ = ToggleStudyAsync());
        study.IsEnabled = hasKanji;

        return Ui.Row(12, start, study);
    }

    /// <summary>The deck's kanji in centred rows.</summary>
    private WrapPanel KanjiGrid()
    {
        var tiles = new WrapPanel { Spacing = 6, CentersLines = true };

        foreach (var kanji in detail.Kanji)
        {
            tiles.Children.Add(CreateKanjiItem(kanji));
        }

        return tiles;
    }

    /// <summary>Common words that use the kanji of the lesson, as on the page of a character.</summary>
    private void AddWords(StackPanel column)
    {
        if (detail.Words is not { Count: > 0 } words)
        {
            return;
        }

        column.Children.Add(Ui.Heading("Words", Theme, Ui.BodyLargeSize));

        foreach (var word in words)
        {
            column.Children.Add(CharacterCardView.CreateWordRow(word, app));
        }
    }

    /// <summary>
    /// What the stars under the kanji mean and, once some kanji have one, what their outlines mean.
    /// Before any kanji of the lesson is studied there are no outlines, so explaining them would only puzzle.
    /// </summary>
    private UIElement KnowledgeLegend(string starsExplanation, bool showsOutlines)
    {
        var legend = Ui.Centered(Ui.Column(8, StarsLegendItem(starsExplanation)));

        if (showsOutlines)
        {
            legend.Children.Add(Ui.Centered(Ui.Row(16, LegendItem("learned", "Learned"), LegendItem("learning", "Learning"))));
        }

        return legend;
    }

    private StackPanel StarsLegendItem(string explanation)
    {
        var star = Ui.Text("★", Theme, Ui.CaptionSize, Theme.Accent);
        star.VerticalAlignment = VerticalAlignment.Center;

        return Ui.Centered(Ui.Row(6, star, Ui.Muted(explanation, Theme, Ui.CaptionSize)));
    }

    /// <summary>Builds the page again, so its title follows a renamed deck; the learner's own decks get the Edit or Delete menu. It stays scrolled to the same place.</summary>
    private void ShowPageWithTitleAndMenu(StackPanel column)
    {
        var actions = detail.IsCustom ? new[] { CreateMenuButton() } : [];
        var placeInPage = shownPage?.VerticalOffset ?? 0;
        shownPage = AppView.CreateScrollingPage(column, 820);
        pageHost.Children.Clear();
        pageHost.Children.Add(stack.CreatePage(detail.Name, shownPage, actions));
        AppView.ScrollTo(shownPage, placeInPage);
    }

    private StackPanel LegendItem(string state, string label)
    {
        var swatch = new Border
        {
            Width = 14,
            Height = 14,
            CornerRadius = new CornerRadius(4),
            BorderBrush = new SolidColorBrush(KanjiTiles.StateColor(state, Theme)!.Value),
            BorderThickness = new Thickness(1.5),
            VerticalAlignment = VerticalAlignment.Center,
        };

        return Ui.Row(6, swatch, Ui.Muted(label, Theme, Ui.CaptionSize));
    }

    /// <summary>One kanji, without a box: the character, its meaning and its kun reading (or on reading).</summary>
    private Button CreateKanjiItem(DeckKanji kanji)
    {
        var reading = kanji.KunReading.Length > 0 ? kanji.KunReading : kanji.OnReading;
        var meaning = Ui.Centered(Ui.Text(kanji.Meaning, Theme, Ui.CaptionSize));
        meaning.FontWeight = FontWeights.SemiBold;
        meaning.TextWrapping = TextWrapping.NoWrap;
        meaning.TextTrimming = TextTrimming.CharacterEllipsis;
        meaning.MaxWidth = 80;

        var readingText = Ui.Centered(Ui.Japanese(reading, Theme, 11, Theme.Muted));
        readingText.TextWrapping = TextWrapping.NoWrap;
        readingText.TextTrimming = TextTrimming.CharacterEllipsis;
        readingText.MaxWidth = 80;

        var symbol = Ui.Centered(Ui.Japanese(kanji.Symbol, Theme, 36));
        var color = KanjiTiles.StateColor(kanji.State, Theme);
        var button = new Button
        {
            Content = Ui.Column(2, symbol, meaning, readingText, MasteryStars.Create(kanji.StarCount, kanji.MostStars, Theme, 11)),
            Width = 88,
            Padding = new Thickness(4, 8, 4, 8),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderBrush = color is { } stroke ? new SolidColorBrush(stroke) : new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
        };

        var stateName = kanji.State switch { "learned" => "learned", "learning" => "learning", _ => "not started" };
        var description = $"{kanji.Symbol}, {kanji.Meaning}, {reading}, {stateName}, {MasteryWording.Stars(kanji.StarCount, kanji.MostStars)}";
        AutomationProperties.SetName(button, description);
        ToolTipService.SetToolTip(button, description);
        button.Click += (_, _) =>
        {
            if (navigator.Peek.ShouldOpen(button))
            {
                _ = navigator.OpenCharacterAsync(kanji.Symbol);
            }
        };
        navigator.Peek.AttachCharacter(button, () => kanji.Symbol, app.Engine, Theme);

        if (detail.IsCustom)
        {
            var menu = new MenuFlyout();
            var remove = new MenuFlyoutItem { Text = "Remove from Lesson" };
            remove.Click += (_, _) =>
            {
                var symbols = string.Concat(detail.Kanji.Where(other => other.Symbol != kanji.Symbol).Select(other => other.Symbol));
                _ = SaveAsync(new { id = detail.Id, symbols }, $"{kanji.Symbol} could not be removed");
            };
            menu.Items.Add(remove);
            button.ContextFlyout = menu;
        }

        return button;
    }

    /// <summary>Reads the deck again, after something it shows was changed elsewhere.</summary>
    public async Task ReloadAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck", new { id = detail.Id });
            Show();
        }
        catch (EngineException)
        {
            // The deck is gone (deleted elsewhere); the library shows what is left.
        }
    }

    private async Task ToggleStudyAsync()
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.study", new { id = detail.Id, add = !detail.IsInStudy });
            Show();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("Your study list could not be changed", error);
        }
    }

    private async Task SaveAsync(object changes, string failure)
    {
        try
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", changes);
            Show();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync(failure, error);
        }
    }

    private async Task EditAsync()
    {
        var symbols = string.Concat(detail.Kanji.Select(kanji => kanji.Symbol));
        await DeckEditor.EditAsync(navigator, Theme, "Edit Lesson", detail.Name, detail.Description, symbols, async (name, description, chosen) =>
        {
            detail = await app.Engine.SendAsync<DeckDetail>("deck.save", new { id = detail.Id, name, description, symbols = chosen });
            Show();

            return detail;
        });
    }

    private async Task DeleteAsync()
    {
        var isConfirmed = await navigator.ConfirmAsync($"Delete “{detail.Name}”?", "The kanji and your progress with them stay.", "Delete", isDestructive: true);

        if (!isConfirmed)
        {
            return;
        }

        try
        {
            await app.Engine.SendAsync("deck.delete", new { id = detail.Id });
            deleted();
        }
        catch (Exception error)
        {
            await navigator.ShowErrorAsync("The lesson could not be deleted", error);
        }
    }
}
