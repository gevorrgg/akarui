using System.Text.Json;
using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>Recall the card, turn it over, and say honestly which rows were remembered.</summary>
public sealed class CardRecallView : QuestionView
{
    private readonly CardRecallQuestion question;
    private readonly HashSet<string> rememberedRows;
    private Gtk.Button? turnButton;
    private bool isTurned;

    public CardRecallView(QuestionContext context) : base(context)
    {
        question = (CardRecallQuestion)context.Question;
        rememberedRows = [.. question.Rows];
        ShowFront();
    }

    private void ShowFront()
    {
        turnButton = Ui.PrimaryButton("Turn the card", ShowBack);
        turnButton.SetTooltipText("Turn the card (Space)");
        Widget.SetSpacing((int)(Theme.Gap * 1.5));
        Widget.Append(PromptView.BigCharacter(question.Symbol, Theme));
        Widget.Append(turnButton);
    }

    public override void FocusFirstControl() => turnButton?.GrabFocus();

    private void ShowBack()
    {
        isTurned = true;
        Ui.RemoveAllChildren(Widget);
        Widget.Append(CreateCard());
        Widget.Append(Ui.Centered(Ui.Muted("Leave selected what you remembered.")));

        var chips = Ui.Row(8);
        chips.SetHalign(Gtk.Align.Center);

        foreach (var row in question.Rows)
        {
            var chip = Gtk.ToggleButton.NewWithLabel(CardRowNames.Of(row));
            chip.SetActive(true);
            chip.AddCssClass("pill");
            chip.AddCssClass("rating");
            chip.OnToggled += (_, _) => ToggleRow(row, chip.GetActive());
            chips.Append(chip);
        }

        Widget.Append(chips);

        var doneButton = Ui.PrimaryButton("Done", async () => await SubmitRememberedRowsAsync());
        Widget.Append(doneButton);
        doneButton.GrabFocus();
    }

    private Gtk.Widget CreateCard()
    {
        var card = Context.FindCard(question.Symbol);

        if (card is null)
        {
            return PromptView.BigCharacter(question.Symbol, Theme);
        }

        return CharacterCardView.Create(card, App);
    }

    private void ToggleRow(string row, bool isRemembered)
    {
        if (isRemembered)
        {
            rememberedRows.Add(row);
        }
        else
        {
            rememberedRows.Remove(row);
        }
    }

    private async Task SubmitRememberedRowsAsync()
    {
        var answer = question.Rows.ToDictionary(row => row, rememberedRows.Contains);
        await SubmitAsync(Answers.CardRecall(answer));
    }

    public override void ShowResult(Feedback feedback)
    {
        Ui.RemoveAllChildren(Widget);
        Widget.Append(CreateCard());
    }

    public override bool HandleKey(uint key)
    {
        var isSpace = key == Gdk.Constants.KEY_space;

        if (isSpace && !isTurned && !IsAnswered)
        {
            ShowBack();

            return true;
        }

        return false;
    }
}
