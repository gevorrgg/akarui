using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Akarui.Windows.Views;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;

namespace Akarui.Windows.Controls;

/// <summary>
/// A short look at a character or a deck while its tile is held down, as on the Mac: after a moment
/// (long enough that a slow click is still a click) the page dims and the card grows in its middle; it folds away as soon as the mouse button,
/// pen or finger is let go. Holding never opens the tile, and the card has nothing to click, since it
/// is gone once the press ends.
/// </summary>
public sealed class PeekLayer
{
    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(400);

    private readonly Border dim = new() { Background = new SolidColorBrush(global::Windows.UI.Color.FromArgb(31, 0, 0, 0)), Opacity = 0 };
    private readonly Border cardHost = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly ScaleTransform cardScale = new() { ScaleX = 0.82, ScaleY = 0.82 };
    private Storyboard? running;
    private int holdNumber;
    private UIElement? peekedElement;

    public PeekLayer()
    {
        cardHost.RenderTransform = cardScale;
        cardHost.RenderTransformOrigin = new global::Windows.Foundation.Point(0.5, 0.5);
        cardHost.Opacity = 0;
        Root.Children.Add(dim);
        Root.Children.Add(cardHost);
    }

    /// <summary>Laid over the pages; it never takes a click.</summary>
    public Grid Root { get; } = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };

    /// <summary>Whether a click on this element opens it: not when holding it showed the card.</summary>
    public bool ShouldOpen(UIElement element)
    {
        if (!ReferenceEquals(peekedElement, element))
        {
            return true;
        }

        peekedElement = null;

        return false;
    }

    /// <summary>
    /// Lets an element be held for a look. The press is watched even when the element handles it
    /// itself, as a button does; its click should ask <see cref="ShouldOpen"/> first.
    /// </summary>
    public void Attach(UIElement element, Func<Task<FrameworkElement?>> makeCard)
    {
        DispatcherTimer? timer = null;
        var number = 0;

        void End()
        {
            timer?.Stop();
            timer = null;
            Release(number);
        }

        element.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, args) =>
        {
            var point = args.GetCurrentPoint(element);

            if (!point.Properties.IsLeftButtonPressed)
            {
                return;
            }

            peekedElement = null;
            timer?.Stop();
            timer = new DispatcherTimer { Interval = HoldTime };
            timer.Tick += (_, _) =>
            {
                timer?.Stop();
                timer = null;
                peekedElement = element;
                number = Hold(makeCard);
            };
            timer.Start();
        }), handledEventsToo: true);

        element.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => End()), handledEventsToo: true);
        element.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler((_, _) => End()), handledEventsToo: true);
        element.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => End()), handledEventsToo: true);
        // The long press of touch: the card is the look, so the system's own menu does not come.
        element.Holding += (_, args) => args.Handled = true;
    }

    /// <summary>Lets a character's tile be held for a look at the character.</summary>
    public void AttachCharacter(UIElement element, Func<string> symbol, EngineConnection engine, Theme theme) =>
        Attach(element, async () =>
        {
            var shown = symbol();

            return shown.Length == 0 ? null : CharacterCard(await engine.SendAsync<CharacterDetail>("character", new { symbol = shown }), theme);
        });

    /// <summary>Lets a deck's row be held for a look at the deck.</summary>
    public void AttachDeck(UIElement element, string id, EngineConnection engine, Theme theme) =>
        Attach(element, async () => DeckCard(await engine.SendAsync<DeckDetail>("deck", new { id }), theme));

    private int Hold(Func<Task<FrameworkElement?>> makeCard)
    {
        var number = ++holdNumber;
        _ = ShowAsync(number, makeCard);

        return number;
    }

    private void Release(int number)
    {
        if (number == 0 || number != holdNumber)
        {
            return;
        }

        holdNumber++;
        Animate(isOpen: false);
    }

    private async Task ShowAsync(int number, Func<Task<FrameworkElement?>> makeCard)
    {
        FrameworkElement? card;

        try
        {
            card = await makeCard();
        }
        catch (Exception error) when (error is EngineException or System.Text.Json.JsonException or InvalidOperationException)
        {
            // Only a look: when it cannot be made, there is simply nothing to see.
            return;
        }

        if (card is null || number != holdNumber)
        {
            return;
        }

        cardHost.Child = card;
        Root.Visibility = Visibility.Visible;
        Animate(isOpen: true);
    }

    private void Animate(bool isOpen)
    {
        // Stopping an animation puts back the values from before it, so what is on screen is read first:
        // the card then folds away from how it looks now, also when it had not fully opened.
        var dimNow = dim.Opacity;
        var cardNow = cardHost.Opacity;
        var scaleNow = cardScale.ScaleX;
        running?.Stop();

        var storyboard = new Storyboard();
        var duration = new Duration(TimeSpan.FromMilliseconds(isOpen ? 240 : 180));
        EasingFunctionBase easing = isOpen ? new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut } : new CubicEase { EasingMode = EasingMode.EaseIn };

        void Add(DependencyObject target, string property, double from, double to, EasingFunctionBase? curve)
        {
            var animation = new DoubleAnimation { From = from, To = to, Duration = duration, EasingFunction = curve };
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }

        Add(dim, "Opacity", dimNow, isOpen ? 1 : 0, null);
        Add(cardHost, "Opacity", cardNow, isOpen ? 1 : 0, null);
        Add(cardScale, "ScaleX", scaleNow, isOpen ? 1 : 0.82, easing);
        Add(cardScale, "ScaleY", scaleNow, isOpen ? 1 : 0.82, easing);

        if (!isOpen)
        {
            storyboard.Completed += (_, _) =>
            {
                if (ReferenceEquals(running, storyboard))
                {
                    Root.Visibility = Visibility.Collapsed;
                    cardHost.Child = null;
                }
            };
        }

        running = storyboard;
        storyboard.Begin();
    }

    // The cards

    /// <summary>The character, its meaning, a line for each kind of reading, and how well it is known.</summary>
    public static FrameworkElement CharacterCard(CharacterDetail detail, Theme theme)
    {
        var card = detail.Card;
        var symbol = Ui.Centered(Ui.Japanese(card.Symbol, theme, 84));
        var meaning = Ui.Centered(Ui.Text(card.Meaning, theme, Ui.BodyLargeSize + 2));
        meaning.FontWeight = FontWeights.SemiBold;
        meaning.TextAlignment = TextAlignment.Center;
        meaning.MaxLines = 2;
        meaning.TextTrimming = TextTrimming.CharacterEllipsis;
        var column = Ui.Column(10, symbol, meaning);

        var readings = PeekText.Readings(card);

        if (readings.Count > 0)
        {
            var lines = Ui.Column(4);

            foreach (var line in readings)
            {
                var label = Ui.Muted(line.Label, theme, 12);
                label.VerticalAlignment = VerticalAlignment.Center;
                var text = Ui.Japanese(line.Text, theme, 15);
                text.TextTrimming = TextTrimming.CharacterEllipsis;
                var row = Ui.Row(8, label, text);
                row.HorizontalAlignment = HorizontalAlignment.Center;
                lines.Children.Add(row);
            }

            column.Children.Add(lines);
        }

        column.Children.Add(Ui.Centered(Ui.Muted(PeekText.CharacterSummary(detail), theme, Ui.CaptionSize)));

        return Frame(column, 300, theme);
    }

    /// <summary>A deck at a glance: its name, what it is about, its kanji and how many are learned.</summary>
    public static FrameworkElement DeckCard(DeckDetail detail, Theme theme)
    {
        var name = Ui.Centered(Ui.Text(detail.Name, theme, Ui.BodyLargeSize + 2));
        name.FontWeight = FontWeights.SemiBold;
        name.TextAlignment = TextAlignment.Center;
        var column = Ui.Column(12, name);

        if (detail.Description.Length > 0)
        {
            var description = Ui.Centered(Ui.Muted(detail.Description, theme));
            description.TextAlignment = TextAlignment.Center;
            description.MaxLines = 2;
            description.TextTrimming = TextTrimming.CharacterEllipsis;
            column.Children.Add(description);
        }

        var tiles = new WrapPanel { Spacing = 6, LineSpacing = 6, CentersLines = true };

        foreach (var kanji in detail.Kanji.Take(PeekText.ShownKanji))
        {
            tiles.Children.Add(KanjiTiles.Peek(kanji, theme));
        }

        column.Children.Add(tiles);
        column.Children.Add(Ui.Centered(Ui.Muted(PeekText.DeckSummary(detail), theme, Ui.CaptionSize)));

        return Frame(column, 400, theme);
    }

    private static Border Frame(StackPanel column, double width, Theme theme)
    {
        return new Border
        {
            Child = column,
            Width = width,
            Padding = new Thickness(20),
            Background = new SolidColorBrush(theme.Surface),
            BorderBrush = new SolidColorBrush(theme.Ghost),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(24),
            Translation = new System.Numerics.Vector3(0, 0, 32),
            Shadow = new ThemeShadow(),
        };
    }
}
