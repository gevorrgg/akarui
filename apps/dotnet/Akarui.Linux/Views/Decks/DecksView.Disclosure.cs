using Akarui.Linux.Controls;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views;

public sealed partial class DecksView
{
    private static Gtk.Widget TopicLabel(string text)
    {
        var caption = Ui.Text(text, "lesson-topic");
        caption.SetMarginStart(12);
        return Ui.WithMargins(caption, 18, 6);
    }

    /// <summary>
    /// GTK's flat virtual list cannot reveal a group as one unit. While its height is changing,
    /// the heading owns just the rows that fit in the viewport. Exchange these for normal virtual
    /// rows in the same layout pass, without collapsing the heading or disturbing its focus.
    /// </summary>
    private (Gtk.Widget Body, Action Animate) DisclosureBody(
        Gtk.Button button, DeckLibrary page, LessonListRow heading, Action<LessonListRow> apply)
    {
        var strip = Gtk.Revealer.New();
        strip.SetTransitionType(Gtk.RevealerTransitionType.SlideDown);
        strip.SetCanTarget(false);
        strip.SetCanFocus(false);
        var running = false;
        strip.OnNotify += (_, args) =>
        {
            if (running && args.Pspec.GetName() == "child-revealed" && strip.GetChildRevealed() == heading.IsExpanded)
            {
                Finish();
            }
        };
        strip.OnUnmap += (_, _) =>
        {
            // Recycling a heading interrupts GTK's frame clock. Do not mutate the model inside unbind.
            if (!running) return;
            GLib.Functions.IdleAdd(GLib.Constants.PRIORITY_HIGH_IDLE, () =>
            {
                if (running && !strip.GetMapped()) Finish();
                return false;
            });
        };
        return (Ui.Column(0, Ui.WithMargins(button, 20, 8), strip), Animate);

        void Finish()
        {
            running = false;
            strip.SetTransitionDuration(0);
            strip.SetRevealChild(false);
            strip.SetChild(null);
            apply(heading);
        }

        void Animate()
        {
            if (!AnimateChanges || visibleList is not { } list || !strip.GetMapped() || heading.Section?.Decks.Count == 0)
            {
                Finish();
                return;
            }

            if (!running)
            {
                var prefix = heading.VisiblePrefix(list.GetHeight());
                var children = Ui.Column(0);
                for (var index = 0; index < prefix.Count; index++)
                {
                    var row = prefix[index];
                    children.Append(row.Deck is { } deck
                        ? LessonRow(deck, page.Results is not null, index == 0 || prefix[index - 1].IsTopic,
                            index == prefix.Count - 1 || prefix[index + 1].IsTopic)
                        : TopicLabel(row.Title));
                }

                strip.SetChild(children);
                strip.SetTransitionDuration(0);
                strip.SetRevealChild(!heading.IsExpanded);
                if (!heading.IsExpanded) apply(heading);
            }

            // Reversals use the current reveal fraction rather than restarting at either endpoint.
            running = true;
            strip.SetTransitionDuration(180);
            strip.SetRevealChild(heading.IsExpanded);
        }
    }
}
