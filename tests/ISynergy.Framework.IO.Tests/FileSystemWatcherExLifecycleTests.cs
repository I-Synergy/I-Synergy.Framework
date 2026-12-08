using ISynergy.Framework.IO.Watchers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.IO.Tests;

[TestClass]
public class FileSystemWatcherExLifecycleTests
{
    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task StartFolderMonitor_CalledTwice_StillReportsAFolderThatDisappears()
    {
        var folder = CreateFolder();
        var reported = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watcher = new FileSystemWatcherEx(folder, 10);
        watcher.PathAvailabilityEvent += (_, e) =>
        {
            if (!e.PathIsAvailable)
                reported.TrySetResult(true);
        };

        watcher.StartFolderMonitor();
        watcher.StartFolderMonitor();
        Directory.Delete(folder);

        Assert.IsTrue(await reported.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.CancellationToken),
            "The monitor did not report the missing folder after the second start.");
        watcher.StopFolderMonitor();
    }

    [TestMethod]
    public async Task Dispose_StopsMonitorThread()
    {
        var folder = CreateFolder();
        var raised = 0;
        var watcher = new FileSystemWatcherEx(folder, 10);
        watcher.PathAvailabilityEvent += (_, _) => Interlocked.Increment(ref raised);

        watcher.StartFolderMonitor();
        watcher.Dispose();

        Directory.Delete(folder);
        await Task.Delay(300, TestContext.CancellationToken);

        Assert.AreEqual(0, Volatile.Read(ref raised));
    }

    private static string CreateFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "isynergy-watcher-" + Guid.NewGuid().ToString("N"));
        return Directory.CreateDirectory(path).FullName;
    }
}
