using Xunit;

namespace Akarui.Shared.Tests;

public sealed class IntroductionSpeechTests
{
    [Fact]
    public async Task ReattachingAndLeavingACardDoNotQueueAnotherPronunciation()
    {
        var speech = new IntroductionSpeech();
        var heard = new List<string>();
        var previous = speech.WhenShown(0, () => heard.Add("previous"));
        var skipped = speech.WhenShown(500, () => heard.Add("skipped"));
        previous();
        skipped();
        speech.Cancel();
        skipped();

        var displayed = speech.WhenShown(0, () => heard.Add("current"));
        Assert.Empty(heard);
        displayed();
        displayed();
        await Task.Delay(550, TestContext.Current.CancellationToken);
        Assert.Equal(["current"], heard);
    }
}
