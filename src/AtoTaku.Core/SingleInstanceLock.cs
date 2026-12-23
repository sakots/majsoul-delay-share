namespace AtoTaku.Core;

/// <summary>
/// 名前付きミューテックスで、あと卓を同時に1つしか起動させない。
/// ミューテックスは取得したスレッドでしか手放せないため、Dispose も同じスレッドで呼ぶ。
/// </summary>
public sealed class SingleInstanceLock : IDisposable
{
    /// <summary>Local\ はログオンセッションごとの名前空間なので、置いたフォルダに関係なく1つになる。</summary>
    public const string AppMutexName = @"Local\AtoTaku.App";

    private readonly Mutex _mutex;
    private bool _released;

    private SingleInstanceLock(Mutex mutex) => _mutex = mutex;

    /// <summary>既に他で起動しているときは null を返す。</summary>
    public static SingleInstanceLock? TryAcquire(string name)
    {
        var mutex = new Mutex(initiallyOwned: false, name);
        try
        {
            if (mutex.WaitOne(TimeSpan.Zero))
            {
                return new SingleInstanceLock(mutex);
            }
        }
        catch (AbandonedMutexException)
        {
            // 前の持ち主が手放さずに終わった（異常終了）。所有権はこちらに移っている。
            return new SingleInstanceLock(mutex);
        }

        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_released)
        {
            return;
        }

        _released = true;
        _mutex.ReleaseMutex();
        _mutex.Dispose();
    }
}
