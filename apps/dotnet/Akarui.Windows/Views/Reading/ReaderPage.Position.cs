using System.Globalization;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Shared.Reading;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Akarui.Windows.Views.Reading;

/// <summary>Keeping the reading position: which paragraph is at the top, saved as the learner scrolls and restored on return.</summary>
public sealed partial class ReaderPage
{
    private int FirstVisibleParagraph()
    {
        var top = scroller.VerticalOffset;

        for (var index = 0; index < paragraphs.Count; index++)
        {
            if (paragraphs[index]?.Element is not FrameworkElement element)
            {
                continue;
            }

            var position = element.TransformToVisual(column).TransformPoint(new global::Windows.Foundation.Point(0, 0));

            if (position.Y + element.ActualHeight > top)
            {
                return index;
            }
        }

        return Math.Max(0, paragraphs.Count - 1);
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
            _ = ScrollToParagraphWhenLaidOutAsync(paragraph);
        }
    }

    private async Task ScrollToParagraphWhenLaidOutAsync(int paragraph)
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            await Task.Delay(60);

            if (paragraphs.ElementAtOrDefault(paragraph)?.Element is FrameworkElement target && target.ActualHeight > 0)
            {
                var position = target.TransformToVisual(column).TransformPoint(new global::Windows.Foundation.Point(0, 0));
                scroller.ChangeView(null, position.Y, null, disableAnimation: true);
                lastRecordedParagraph = paragraph;

                return;
            }
        }
    }

    private void RebuildKeepingPosition()
    {
        var paragraph = FirstVisibleParagraph();
        BuildText();

        if (paragraph > 0)
        {
            _ = ScrollToParagraphWhenLaidOutAsync(paragraph);
        }
    }
}
