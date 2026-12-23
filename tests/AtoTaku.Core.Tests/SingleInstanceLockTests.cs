namespace AtoTaku.Core.Tests;

/// <summary>ミューテックスはスレッドごとに所有されるため、別のスレッドを別のプロセスに見立てる。</summary>
public sealed class SingleInstanceLockTests
{
    private readonly string _name = $"AtoTaku.Tests.{Guid.NewGuid():N}";

    [Fact]
    public void SecondAcquireFailsWhileFirstIsHeld()
    {
        using var first = SingleInstanceLock.TryAcquire(_name);

        Assert.NotNull(first);
        Assert.False(OnOtherThread(() => SingleInstanceLock.TryAcquire(_name) is { } other && Release(other)));
    }

    [Fact]
    public void AcquireSucceedsAfterRelease()
    {
        SingleInstanceLock.TryAcquire(_name)!.Dispose();

        Assert.True(OnOtherThread(() => SingleInstanceLock.TryAcquire(_name) is { } other && Release(other)));
    }

    [Fact]
    public void AcquireSucceedsWhenPreviousOwnerEndedWithoutRelease()
    {
        Assert.True(OnOtherThread(() => SingleInstanceLock.TryAcquire(_name) is not null)); // 手放さずに終わる

        using var next = SingleInstanceLock.TryAcquire(_name);

        Assert.NotNull(next);
    }

    private static bool Release(SingleInstanceLock instanceLock)
    {
        instanceLock.Dispose();
        return true;
    }

    private static bool OnOtherThread(Func<bool> action)
    {
        var result = false;
        var thread = new Thread(() => result = action());
        thread.Start();
        thread.Join();
        return result;
    }
}
