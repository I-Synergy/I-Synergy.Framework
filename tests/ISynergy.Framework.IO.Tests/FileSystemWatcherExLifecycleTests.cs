using ISynergy.Framework.IO.Watchers;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ISynergy.Framework.IO.Tests;

[TestClass]
public class FileSystemWatcherExLifecycleTests
{
    [TestMethod]
    public void StartFolderMonitor_CalledTwice_DoesNotThrow()
    {
        var folder = CreateFolder();
        using var watcher = new FileSystemWatcherEx(folder, 10);

        watcher.StartFolderMonitor();
        watcher.StartFolderMonitor();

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
        await Task.Delay(300);

        Assert.AreEqual(0, Volatile.Read(ref raised));
    }

    private static string CreateFolder()
    {
        var path = Path.Combine(Path.GetTempPath(), "isynergy-watcher-" + Guid.NewGuid().ToString("N"));
        return Directory.CreateDirectory(path).FullName;
    }
}
