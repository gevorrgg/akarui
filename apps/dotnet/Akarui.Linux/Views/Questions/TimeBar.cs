using System.Diagnostics;
using Akarui.Linux.Controls;
using Akarui.Linux.Services;
using Akarui.Shared;
using Akarui.Shared.Protocol;

namespace Akarui.Linux.Views.Questions;

/// <summary>A thin bar that empties while the time for a timed question runs out.</summary>
public sealed class TimeBar
{
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly double totalSeconds;
    private readonly Func<Task> onTimeOut;
    private bool isRunning = true;

    public TimeBar(int seconds, Func<Task> onTimeOut)
    {
        totalSeconds = seconds;
        this.onTimeOut = onTimeOut;
        Bar = Gtk.ProgressBar.New();
        Bar.AddCssClass("progress-track");
        Bar.SetFraction(1);
        Bar.SetTooltipText($"{seconds} seconds");
        _ = RunAsync();
    }

    public Gtk.ProgressBar Bar { get; }

    private async Task RunAsync()
    {
        while (isRunning)
        {
            var share = 1 - (elapsed.Elapsed.TotalSeconds / totalSeconds);
            Bar.SetFraction(Math.Max(0, share));

            if (share <= 0)
            {
                Stop();
                await onTimeOut();

                return;
            }

            await Task.Delay(50);
        }
    }

    public void Stop()
    {
        isRunning = false;
        elapsed.Stop();
    }
}
