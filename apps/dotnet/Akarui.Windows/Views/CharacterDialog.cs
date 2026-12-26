using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using ShapePath = Microsoft.UI.Xaml.Shapes.Path;

namespace Akarui.Windows.Views;

/// <summary>
/// Everything about one character: its card, the stroke order, which readings the card shows,
/// words, how strong each skill is and when it comes back, a note, and practice writing.
/// </summary>
public sealed class CharacterDialog
{
    private readonly AppState app;
    private readonly INavigator navigator;
    private readonly string symbol;
    /// <summary>The width of the content when the window has room for it.</summary>
    private const double FullContentWidth = 640;

    /// <summary>The space the dialog keeps on both sides of its content together.</summary>
    private const double DialogSideSpace = 50;

    /// <summary>Below this width the strokes go under the card instead of beside it.</summary>
    private const double WidthForStrokesBesideCard = 560;

    private readonly ContentDialog dialog;
    private readonly ScrollViewer body = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden };
    private CharacterDetail? detail;
    private TextBox? noteBox;
    private StackPanel? contentColumn;
    private StackPanel? strokeOrder;
    private CancellationTokenSource? strokeAnimation;

    public CharacterDialog(AppState app, INavigator navigator, string symbol)
    {
        this.app = app;
        this.navigator = navigator;
        this.symbol = symbol;

        dialog = new ContentDialog
        {
            XamlRoot = navigator.XamlRoot,
            RequestedTheme = app.Theme.ElementTheme,
            Content = body,
            CloseButtonText = "Close",
            PrimaryButtonText = "Study it now",
            DefaultButton = ContentDialogButton.None,
            Background = new SolidColorBrush(app.Theme.Page),
        }.ClosedByClickOutside().OpeningSmoothly(app.Theme.UsesAnimations);

        dialog.Resources["ContentDialogMaxWidth"] = 720.0;
        dialog.Resources["ContentDialogMaxHeight"] = 900.0;
        app.Theme.ApplyToStandardControls(dialog.Resources);
        dialog.PrimaryButtonClick += (_, _) => StudyNow();
        dialog.Closing += async (_, _) => await SaveNoteAsync();
    }

    private Theme Theme => app.Theme;

    /// <summary>Whether something was changed that the page behind shows: how well it is known, its list, its readings.</summary>
    public bool HasChangedCharacter { get; private set; }

    public async Task ShowAsync()
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character", new { symbol });
        ShowDetail();
        navigator.XamlRoot.Changed += OnWindowChanged;
        await dialog.ShowAsync();
        navigator.XamlRoot.Changed -= OnWindowChanged;
        strokeAnimation?.Cancel();
    }

    private void OnWindowChanged(XamlRoot window, XamlRootChangedEventArgs change) => FitToWindow();

    /// <summary>A dialog does not shrink its content by itself, so in a narrow window it would be cut off.</summary>
    private void FitToWindow()
    {
        var availableWidth = navigator.XamlRoot.Size.Width - DialogSideSpace;
        var contentWidth = Math.Clamp(availableWidth, 0, FullContentWidth);
        var isBesideCard = contentWidth >= WidthForStrokesBesideCard;

        contentColumn!.Width = contentWidth;
        Grid.SetColumn(strokeOrder!, isBesideCard ? 1 : 0);
        Grid.SetRow(strokeOrder!, isBesideCard ? 0 : 1);
    }

    private void ShowDetail()
    {
        var current = detail!;
        var column = Ui.Column(Theme.Gap);
        contentColumn = column;
        column.Children.Add(CreateHeader(current));

        if (current.Mastery is { } mastery)
        {
            column.Children.Add(MasteryStars.CreateWithDescription(mastery, Theme));
        }

        column.Children.Add(CreateReadingChoices("On’yomi on the card", "on", current.OnReadingChoices));
        column.Children.Add(CreateReadingChoices("Kun’yomi on the card", "kun", current.KunReadingChoices));
        AddRepeatSwitch(column, current);
        column.Children.Add(Ui.Divider(Theme));
        column.Children.Add(CreatePracticeArea(current));
        AddWords(column, current);
        AddSkills(column, current);
        column.Children.Add(CreateNoteBox(current));
        column.Children.Add(CreateActions(current));
        body.Content = column;
        FitToWindow();
    }

    // The character and its strokes

    private Grid CreateHeader(CharacterDetail current)
    {
        var header = new Grid { ColumnSpacing = 24, RowSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var card = CharacterCardView.Create(current.Card with { Words = [] }, app);
        strokeOrder = CreateStrokeOrder(current.Strokes);
        strokeOrder.HorizontalAlignment = HorizontalAlignment.Center;
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.Children.Add(card);
        header.Children.Add(strokeOrder);

        return header;
    }

    /// <summary>The strokes, numbered, drawn one by one in the right order.</summary>
    private StackPanel CreateStrokeOrder(StrokePresentation strokes)
    {
        var canvas = new StrokeCanvas(Theme, 180);
        canvas.AddGrid();
        var paths = new List<ShapePath>();
        var lengths = new List<double>();

        for (var index = 0; index < strokes.Paths.Count; index++)
        {
            paths.Add(canvas.AddStroke(strokes.Paths[index], Theme.Ink));
            lengths.Add(StrokeCanvas.MeasureLength(strokes.Points[index]));
        }

        AddStrokeNumbers(canvas, strokes);
        AutomationProperties.SetName(canvas, $"Stroke order of {strokes.Symbol}, {strokes.Paths.Count} strokes");

        var surface = Ui.Surface(canvas, Theme.Surface, Theme.OptionRadius, 0);
        var playButton = Ui.ToolButton(Glyphs.Play, "Stroke order", (_, _) => PlayStrokes(paths, lengths));
        playButton.HorizontalAlignment = HorizontalAlignment.Center;
        surface.Loaded += (_, _) => PlayStrokes(paths, lengths);

        return Ui.Column(8, surface, playButton);
    }

    private void AddStrokeNumbers(StrokeCanvas canvas, StrokePresentation strokes)
    {
        for (var index = 0; index < strokes.NumberPositions.Count; index++)
        {
            var position = strokes.NumberPositions[index];
            var number = new TextBlock
            {
                Text = (index + 1).ToString(),
                FontSize = 6.5,
                Foreground = new SolidColorBrush(Theme.Accent),
            };

            Canvas.SetLeft(number, position.X - 2);
            Canvas.SetTop(number, position.Y - 5);
            canvas.Layer.Children.Add(number);
        }
    }

    private void PlayStrokes(List<ShapePath> paths, List<double> lengths)
    {
        strokeAnimation?.Cancel();
        strokeAnimation = new CancellationTokenSource();
        _ = StrokeCanvas.AnimateStrokesAsync(paths, lengths, Theme.UsesAnimations, strokeAnimation.Token);
    }

    // Readings

    /// <summary>The readings of one kind. The chosen one is what cards and questions use.</summary>
    private UIElement CreateReadingChoices(string title, string kind, IReadOnlyList<ReadingChoice> choices)
    {
        if (choices.Count == 0)
        {
            return new Border();
        }

        var chips = new WrapPanel { Spacing = 8 };

        foreach (var choice in choices)
        {
            var chip = new ToggleButton
            {
                Content = CharacterCardView.CreateReadingText(choice.Reading, Theme, Ui.BodyLargeSize),
                IsChecked = choice.IsChosen,
                CornerRadius = new CornerRadius(Theme.OptionRadius),
                Padding = new Thickness(14, 4, 14, 6),
            };

            var description = choice.Reading.IsRare ? "Rare" : choice.Reading.Romaji;
            ToolTipService.SetToolTip(chip, description);
            AutomationProperties.SetName(chip, $"{choice.Reading.Stem}{choice.Reading.Okurigana}");
            chip.Click += async (_, _) => await PreferReadingAsync(kind, choice);
            chips.Children.Add(chip);
        }

        return Ui.Column(6, Ui.Muted(title, Theme, Ui.CaptionSize), chips);
    }

    private async Task PreferReadingAsync(string kind, ReadingChoice choice)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character.prefer-reading", new { symbol, kind, reading = choice.StoredForm });
        HasChangedCharacter = true;
        ShowDetail();
    }

    // Practice

    private StackPanel CreatePracticeArea(CharacterDetail current)
    {
        var area = Ui.Column(10);
        var startButton = Ui.ToolButton(Glyphs.Pencil, "Practice writing", async (_, _) => await StartPracticeAsync(area));
        startButton.HorizontalAlignment = HorizontalAlignment.Center;
        area.Children.Add(startButton);

        return area;
    }

    private async Task StartPracticeAsync(StackPanel area)
    {
        var drawing = await app.Engine.SendAsync<DrawingState>("drawing.start", new { symbol });
        var pad = new DrawingPad(app, drawing, isLocked: false, onFinished: null);
        pad.Loaded += (_, _) => pad.BringIntoViewWithFocus();
        area.Children.Clear();
        area.Children.Add(pad);
    }

    // Words and skills

    private void AddWords(StackPanel column, CharacterDetail current)
    {
        if (current.Words.Count == 0)
        {
            return;
        }

        column.Children.Add(Ui.Heading("Words", Theme, Ui.BodyLargeSize));

        foreach (var word in current.Words)
        {
            column.Children.Add(CharacterCardView.CreateWordRow(word, app));

            if (word.Example is ExampleSentence example)
            {
                var sentence = Furigana.Create(example.Segments, Theme, Ui.BodyLargeSize);
                var translation = Ui.Muted(example.Translation, Theme, Ui.CaptionSize);
                var exampleColumn = Ui.Column(2, sentence, translation);
                exampleColumn.Margin = new Thickness(12, 0, 0, 8);
                column.Children.Add(exampleColumn);
            }
        }
    }

    /// <summary>Each skill with its strength and when it is due, so the schedule is never a mystery.</summary>
    private void AddSkills(StackPanel column, CharacterDetail current)
    {
        if (!current.IsIntroduced || current.Skills.Count == 0)
        {
            return;
        }

        column.Children.Add(Ui.Heading("Memory", Theme, Ui.BodyLargeSize));

        foreach (var skill in current.Skills)
        {
            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });

            var name = Ui.Text(skill.Name, Theme);
            var strength = new ProgressBar { Minimum = 0, Maximum = 1, Value = skill.Strength, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(strength, $"{skill.Name}: {Math.Round(skill.Strength * 100)}% strong");
            var nextReview = Ui.Muted(skill.NextReview, Theme, Ui.CaptionSize);
            nextReview.VerticalAlignment = VerticalAlignment.Center;

            Grid.SetColumn(strength, 1);
            Grid.SetColumn(nextReview, 2);
            row.Children.Add(name);
            row.Children.Add(strength);
            row.Children.Add(nextReview);
            column.Children.Add(row);
        }
    }

    /// <summary>"Repeat more often", for a character that has been met: only those are repeated at all.</summary>
    private void AddRepeatSwitch(StackPanel column, CharacterDetail current)
    {
        if (current.IsIntroduced)
        {
            var description = "For a difficult card: it comes back about twice as often";
            column.Children.Add(SettingRows.SwitchRow(Theme, "Repeat more often", description, current.IsRepeatedOften, isRepeated => _ = RepeatMoreOftenAsync(isRepeated)));
        }
    }

    private async Task RepeatMoreOftenAsync(bool isRepeated)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>("character.repeat-often", new { symbol, isRepeated });
        HasChangedCharacter = true;
    }

    // Note and actions

    private TextBox CreateNoteBox(CharacterDetail current)
    {
        noteBox = new TextBox
        {
            Header = "Note",
            PlaceholderText = "A memory aid, a sentence, anything",
            Text = current.Note,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            MinHeight = 72,
        };

        noteBox.LostFocus += async (_, _) => await SaveNoteAsync();

        return noteBox;
    }

    private async Task SaveNoteAsync()
    {
        var hasChanged = noteBox is not null && detail is not null && noteBox.Text != detail.Note;

        if (!hasChanged)
        {
            return;
        }

        await app.Engine.SendAsync("character.note", new { symbol, text = noteBox!.Text });
        detail = detail! with { Note = noteBox.Text };
    }

    private StackPanel CreateActions(CharacterDetail current)
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var listGlyph = current.IsListed ? Glyphs.StarFilled : Glyphs.Star;
        var listLabel = current.IsListed ? "In my list" : "Add to my list";
        actions.Children.Add(Ui.ToolButton(listGlyph, listLabel, async (_, _) => await ToggleListAsync()));

        if (current.IsIntroduced)
        {
            var forgetButton = Ui.QuietButton("Forget", (_, _) => { });
            forgetButton.Flyout = CreateConfirmation("Its progress and schedule are removed; it is taught again as new.", "Forget it", "character.forget");
            actions.Children.Add(forgetButton);
        }
        else
        {
            var knownButton = Ui.QuietButton("I know it already", async (_, _) => await ChangeAsync("character.mark-known"));
            ToolTipService.SetToolTip(knownButton, "It will come only as a review");
            actions.Children.Add(knownButton);
        }

        return actions;
    }

    private Flyout CreateConfirmation(string text, string confirmLabel, string command)
    {
        var flyout = new Flyout();
        var confirmButton = Ui.PrimaryButton(confirmLabel, async (_, _) =>
        {
            flyout.Hide();
            await ChangeAsync(command);
        });

        var message = Ui.Text(text, Theme);
        message.MaxWidth = 280;
        flyout.Content = Ui.Column(12, message, confirmButton);

        return flyout;
    }

    private async Task ToggleListAsync()
    {
        await ChangeAsync("character.toggle-list");
    }

    private async Task ChangeAsync(string command)
    {
        detail = await app.Engine.SendAsync<CharacterDetail>(command, new { symbol });

        if (command == "character.mark-known" && app.Settings.Study.FollowsKanaCourse)
        {
            await app.ReloadSettingsAsync();
        }

        HasChangedCharacter = true;
        ShowDetail();
    }

    private void StudyNow()
    {
        navigator.StartSession([symbol]);
    }
}
