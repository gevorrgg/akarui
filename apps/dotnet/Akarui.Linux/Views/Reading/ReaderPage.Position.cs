using System.Globalization;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;

namespace Akarui.Linux.Views.Reading;

/// <summary>Keeping the reading position: which paragraph is at the top, saved as the learner scrolls and restored on return.</summary>
public sealed partial class ReaderPage
{
    private int FirstVisibleParagraph()
    {
        var top = scroller.GetVadjustment()!.GetValue();

        for (var index = 0; index < paragraphs.Count; index++)
        {
            var widget = (Gtk.Widget?)paragraphs[index]?.Area;

            if (widget is null)
            {
                continue;
            }

            if (widget.ComputePoint(column, new Graphene.Point(), out var point) && point.Y + widget.GetHeight() > top)
            {
                return index;
            }
        }

        return Math.Max(0, paragraphs.Count - 1);
    }

    private void RecordPositionSoon()
    {
        if (positionTimer != 0)
        {
            GLib.Functions.SourceRemove(positionTimer);
        }

        positionTimer = GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT, 600, () =>
        {
            positionTimer = 0;
            RecordPositionNow();

            return false;
        });
    }

    private void RecordPositionNow()
    {
        if (document is null || paragraphs.Count == 0)
        {
            return;
        }

        var paragraph = FirstVisibleParagraph();

        if (paragraph != lastRecordedParagraph)
        {
            lastRecordedParagraph = paragraph;
            _ = Reading.RecordPositionAsync(uid, paragraph);
        }
    }

    /// <summary>Back where the learner left off, once the paragraphs have their sizes.</summary>
    private void RestorePosition()
    {
        var paragraph = Reading.Entry(uid)?.Paragraph ?? 0;

        if (paragraph > 0)
        {
            ScrollToParagraphWhenLaidOut(paragraph);
        }
    }

    private void ScrollToParagraphWhenLaidOut(int paragraph, int attempts = 0)
    {
        GLib.Functions.TimeoutAdd(GLib.Constants.PRIORITY_DEFAULT_IDLE, 60, () =>
        {
            var target = (Gtk.Widget?)paragraphs.ElementAtOrDefault(paragraph)?.Area;

            if (target is not null && target.ComputePoint(column, new Graphene.Point(), out var point) && point.Y > 0)
            {
                scroller.GetVadjustment()!.SetValue(point.Y);
                lastRecordedParagraph = paragraph;
            }
            else if (attempts < 20)
            {
                ScrollToParagraphWhenLaidOut(paragraph, attempts + 1);
            }

            return false;
        });
    }

    private void RebuildKeepingPosition()
    {
        var paragraph = FirstVisibleParagraph();
        BuildText();

        if (paragraph > 0)
        {
            ScrollToParagraphWhenLaidOut(paragraph);
        }
    }
}
