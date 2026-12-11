namespace RootGameCapture.Tests;

public class OtherCaptureWatchTests
{
    [Fact]
    public void AloneItNeverLeaves()
    {
        var watch = new OtherCaptureWatch(() => 1);

        for (var second = 0; second <= 60; second++)
        {
            Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(second)));
        }
    }

    [Fact]
    public void LeavesOnTheSecondCheckInARowThatSeesAnotherHolder()
    {
        uint handles = 1;
        var watch = new OtherCaptureWatch(() => handles);

        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(1)));
        handles = 2;
        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(2)));
        Assert.True(watch.OtherCaptureJoined(TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public void TheHooksMomentaryOpenIsNotAnotherCapture()
    {
        var counts = new Queue<uint?>([1, 2, 1, 2, 1, 1]);
        var watch = new OtherCaptureWatch(() => counts.Dequeue());

        for (var second = 1; second <= 6; second++)
        {
            Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(second)));
        }
    }

    [Fact]
    public void ChecksOncePerInterval()
    {
        var checks = 0;
        var watch = new OtherCaptureWatch(() =>
        {
            checks++;
            return 2;
        });

        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromMilliseconds(250)));
        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromMilliseconds(1000)));
        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromMilliseconds(1250)));
        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromMilliseconds(1750)));
        Assert.True(watch.OtherCaptureJoined(TimeSpan.FromMilliseconds(2000)));
        Assert.Equal(2, checks);
    }

    [Fact]
    public void AFailedQueryCountsAsAlone()
    {
        var watch = new OtherCaptureWatch(() => null);

        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(1)));
        Assert.False(watch.OtherCaptureJoined(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public void HandleCountSeesASecondHolderOfANamedMutex()
    {
        var name = $"RootGameCaptureTest_{Guid.NewGuid():N}";
        using var mine = new Mutex(false, name, out var created);
        Assert.True(created);
        Assert.Equal(1u, Native.HandleCount(mine.SafeWaitHandle));

        using (Mutex.OpenExisting(name))
        {
            Assert.Equal(2u, Native.HandleCount(mine.SafeWaitHandle));
        }

        Assert.Equal(1u, Native.HandleCount(mine.SafeWaitHandle));
    }
}
