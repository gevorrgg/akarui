using Akarui.Linux.Controls;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

public sealed partial class SessionView
{
    /// <summary>Keep the same controls during a single-target question and its feedback.
    /// A pending save may have been submitted after the feedback request.</summary>
    private void ShowMark(MarkState? mark)
    {
        if (mark is not null && currentMarkId == mark.Id)
        {
            return;
        }

        currentMarkId = mark?.Id;
        Ui.RemoveAllChildren(markHost);
        markHost.SetVisible(mark is not null);
        if (mark is not null)
        {
            markHost.Append(MarkButtons.Create(mark, App, Navigator));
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
