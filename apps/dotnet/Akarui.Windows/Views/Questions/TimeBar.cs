using System.Diagnostics;
using Akarui.Shared;
using Akarui.Shared.Protocol;
using Akarui.Windows.Controls;
using Akarui.Windows.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Akarui.Windows.Views.Questions;

/// <summary>A thin bar that empties while the time for a timed question runs out.</summary>
public sealed class TimeBar : UserControl
{
    private readonly ProgressBar bar = new() { Minimum = 0, Maximum = 1, Value = 1, Height = 4 };
    private readonly DispatcherQueueTimer timer;
    private readonly Stopwatch elapsed = new();
    private readonly double totalSeconds;

    public TimeBar(int seconds, Theme theme, Func<Task> onTimeOut)
    {
        totalSeconds = seconds;
        bar.Foreground = new SolidColorBrush(theme.Accent);
        AutomationProperties.SetName(bar, $"{seconds} seconds");
        Content = bar;

        timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(50);
        timer.Tick += async (_, _) =>
        {
            var share = 1 - (elapsed.Elapsed.TotalSeconds / totalSeconds);
            bar.Value = Math.Max(0, share);

            if (share <= 0)
            {
                Stop();
                await onTimeOut();
            }
        };

        elapsed.Start();
        timer.Start();
    }

    public void Stop()
    {
        timer.Stop();
        elapsed.Stop();
    }
}
