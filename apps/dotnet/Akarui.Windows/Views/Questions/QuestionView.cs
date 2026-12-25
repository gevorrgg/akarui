using Akarui.Shared.Protocol;
using Akarui.Windows.Services;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Akarui.Windows.Views.Questions;

/// <summary>What a question view needs: the app, and the step with the cards and words it refers to.</summary>
public sealed record QuestionContext(AppState App, INavigator Navigator, SessionStep Step)
{
    public Theme Theme => App.Theme;

    public Question Question => Step.Question!;

    public CardPresentation? FindCard(string symbol)
    {
        var resources = Step.Resources;
        var hasCard = resources is not null && resources.Cards.ContainsKey(symbol);

        return hasCard ? resources!.Cards[symbol] : null;
    }

    public WordPresentation? FindWord(string text)
    {
        var resources = Step.Resources;
        var hasWord = resources is not null && resources.Words.ContainsKey(text);

        return hasWord ? resources!.Words[text] : null;
    }

    public StrokePresentation? FindStrokes(string symbol)
    {
        var resources = Step.Resources;
        var hasStrokes = resources is not null && resources.Strokes.ContainsKey(symbol);

        return hasStrokes ? resources!.Strokes[symbol] : null;
    }

    public string FindComponentName(string component)
    {
        var resources = Step.Resources;
        var hasName = resources is not null && resources.ComponentNames.ContainsKey(component);

        return hasName ? resources!.ComponentNames[component] : "";
    }
}

/// <summary>
/// One kind of question on screen. It collects the learner's answer in the shape the engine expects
/// and, once the engine has judged it, shows what was right.
/// </summary>
public abstract class QuestionView : UserControl
{
    protected QuestionView(QuestionContext context)
    {
        Context = context;
        Unloaded += (_, _) => Stop();
    }

    protected QuestionContext Context { get; }
    protected Theme Theme => Context.Theme;
    protected AppState App => Context.App;

    public bool IsAnswered { get; private set; }

    /// <summary>Whether the learner gave up instead of answering.</summary>
    protected bool HasGivenUp { get; private set; }

    /// <summary>Raised once, with the answer; the session sends it to the engine.</summary>
    public event Func<object?, Task>? Answered;

    protected async Task SubmitAsync(object? answer)
    {
        if (IsAnswered)
        {
            return;
        }

        IsAnswered = true;
        Stop();

        if (Answered is not null)
        {
            await Answered(answer);
        }
    }

    /// <summary>The learner chose "I don't know".</summary>
    public void GiveUp()
    {
        IsAnswered = true;
        HasGivenUp = true;
        Stop();
    }

    /// <summary>Shows the solution and how the answer compares, after the engine has judged it.</summary>
    public abstract void ShowResult(Feedback feedback);

    /// <summary>Stops timers and animations.</summary>
    public virtual void Stop()
    {
    }

    public virtual void HandleKey(KeyRoutedEventArgs args)
    {
    }

    /// <summary>Number keys 1–9 pick the options of choice questions, unless the learner is typing.</summary>
    protected static int? ReadNumberKey(KeyRoutedEventArgs args)
    {
        var isTyping = args.OriginalSource is TextBox;
        var isDigitRowKey = args.Key >= VirtualKey.Number1 && args.Key <= VirtualKey.Number9;
        var isNumberPadKey = args.Key >= VirtualKey.NumberPad1 && args.Key <= VirtualKey.NumberPad9;

        if (isTyping)
        {
            return null;
        }

        if (isDigitRowKey)
        {
            return args.Key - VirtualKey.Number1;
        }

        if (isNumberPadKey)
        {
            return args.Key - VirtualKey.NumberPad1;
        }

        return null;
    }

    public static QuestionView Create(QuestionContext context)
    {
        return context.Question switch
        {
            ChoiceQuestion => new ChoiceView(context),
            SelectionQuestion => new SelectionView(context),
            TypingQuestion => new TypingView(context),
            DrawingQuestion => new DrawingView(context),
            WordDrawingQuestion => new WordDrawingView(context),
            StrokeOrderQuestion => new StrokeOrderView(context),
            PairingQuestion => new PairingView(context),
            TilesQuestion => new TilesView(context),
            CardRecallQuestion => new CardRecallView(context),
            ProofreadingQuestion => new ProofreadingView(context),
            PassageQuestion => new PassageView(context),
            WordSprintQuestion => new WordSprintView(context),
            _ => throw new NotSupportedException($"No view for {context.Question.GetType().Name}."),
        };
    }
}
