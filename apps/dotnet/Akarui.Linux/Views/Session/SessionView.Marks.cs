using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

public sealed partial class SessionView
{
    /// <summary>Keep the same controls during a single-target question and its feedback.
    /// A pending save may have been submitted after the feedback request.</summary>
    private void ShowMark(MarkState? mark, bool startsStep = false)
    {
        if (mark is not null && currentMark is not null && currentMark.Displayed.Id == mark.Id)
        {
            if (startsStep)
            {
                currentMark.ApplyReview(mark);
            }
            return;
        }

        currentMark = mark is null ? null : new MarkEditor(App.Engine, mark);
        Ui.RemoveAllChildren(markHost);
        markHost.SetVisible(mark is not null);
        if (currentMark is not null)
        {
            markHost.Append(MarkButtons.Create(currentMark, App, Navigator));
        }
    }

    /// <summary>Only identified targets returned after checking get actions, never answer options.</summary>
    private void ShowCheckedTargets(IReadOnlyList<MarkedTarget>? targets)
    {
        if (targets is not { Count: > 0 })
        {
            return;
        }

        var actions = Ui.WrappingRow(10, centersLines: true);
        foreach (var target in targets)
        {
            var label = Ui.Japanese(target.Text, Theme, Ui.TitleSize);
            label.SetValign(Gtk.Align.Center);
            actions.Append(Ui.Row(4, label, MarkButtons.Create(target.Mark, App, Navigator)));
        }

        targetHost.Append(actions);
        targetHost.SetVisible(true);
    }
}
