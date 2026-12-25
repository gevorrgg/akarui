using Akarui.Linux.Services;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>What a question view needs: the app, and the step with the cards and words it refers to.</summary>
public sealed record QuestionContext(AppState App, INavigator Navigator, SessionStep Step)
{
    public Theme Theme => App.Theme;

    public Question Question => Step.Question!;

    public CardPresentation? FindCard(string symbol) => Step.Resources?.Cards.GetValueOrDefault(symbol);

    public WordPresentation? FindWord(string text) => Step.Resources?.Words.GetValueOrDefault(text);

    public StrokePresentation? FindStrokes(string symbol) => Step.Resources?.Strokes.GetValueOrDefault(symbol);

    public string FindComponentName(string component) => Step.Resources?.ComponentNames.GetValueOrDefault(component) ?? "";
}

/// <summary>
/// One kind of question on screen. It collects the learner's answer in the shape the engine expects
/// and, once the engine has judged it, shows what was right.
/// </summary>
public abstract class QuestionView
{
    protected QuestionView(QuestionContext context)
    {
        Context = context;
        Widget = Controls.Ui.Column(context.Theme.Gap);
    }

    protected QuestionContext Context { get; }
    protected Theme Theme => Context.Theme;
    protected AppState App => Context.App;

    /// <summary>Everything the question shows; subclasses fill it.</summary>
    public Gtk.Box Widget { get; }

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

    /// <summary>Puts the keyboard where the learner will answer, such as the answer box.</summary>
    public virtual void FocusFirstControl()
    {
    }

    /// <summary>Returns true when the question used the key.</summary>
    public virtual bool HandleKey(uint key) => false;

    /// <summary>Number keys 1–9 pick the options of choice questions, unless the learner is typing.</summary>
    protected int? ReadNumberKey(uint key)
    {
        var focused = Context.Navigator.Window.GetFocus();
        var isTyping = focused is Gtk.Text or Gtk.Entry or Gtk.TextView;
        var digitRowIndex = (int)key - (int)Gdk.Constants.KEY_1;
        var numberPadIndex = (int)key - (int)Gdk.Constants.KEY_KP_1;
        var isDigitRowKey = digitRowIndex is >= 0 and < 9;
        var isNumberPadKey = numberPadIndex is >= 0 and < 9;

        if (isTyping)
        {
            return null;
        }

        if (isDigitRowKey)
        {
            return digitRowIndex;
        }

        if (isNumberPadKey)
        {
            return numberPadIndex;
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
