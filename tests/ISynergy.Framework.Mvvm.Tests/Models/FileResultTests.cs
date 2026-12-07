using ISynergy.Framework.Core.Extensions;
using ISynergy.Framework.Core.Models.Results;

#pragma warning disable CS0618 // These tests intentionally cover the deprecated synchronous accessors.

namespace ISynergy.Framework.Mvvm.Models.Tests;

[TestClass]
public class FileResultTests
{
    private const string TestFilePath = @"C:\test\file.txt";
    private const string TestFileName = "file.txt";
    private byte[] _testData;
    private MemoryStream _testStream;

    public FileResultTests()
    {
        _testData = new byte[] { 1, 2, 3, 4, 5 };
        _testStream = new MemoryStream(_testData);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _testStream?.Dispose();
    }

    [TestMethod]
    public void Constructor_InitializesProperties()
    {
        // Arrange & Act
        var fileResult = new FileResult(TestFilePath, () => _testStream);

        // Assert
        Assert.AreEqual(TestFilePath, fileResult.FilePath);
        Assert.AreEqual(TestFileName, fileResult.FileName);
    }

    [TestMethod]
    public async Task GetStreamAsync_ReturnsReadableStream()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => _testStream);

        // Act
        using var stream = await fileResult.GetStreamAsync();

        // Assert
        Assert.IsNotNull(stream);
        Assert.IsTrue(stream.CanRead);
    }

    [TestMethod]
    public async Task GetFileAsync_ReturnsAllBytes()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => new MemoryStream(_testData));

        // Act
        var resultData = await fileResult.GetFileAsync();

        // Assert
        Assert.AreSequenceEqual(_testData, resultData);
    }

    [TestMethod]
    public async Task GetFileAsync_ReturnsCorrectData()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => Task.FromResult<Stream>(new MemoryStream(_testData)));

        // Act
        var resultData = await fileResult.GetFileAsync();

        // Assert
        Assert.AreSequenceEqual(_testData, resultData);
    }

    [TestMethod]
    public async Task GetStreamAsync_ReturnsValidStream()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => Task.FromResult<Stream>(new MemoryStream(_testData)));

        // Act
        using var stream = await fileResult.GetStreamAsync();

        // Assert
        Assert.IsNotNull(stream);
        Assert.IsTrue(stream.CanRead);
    }

    [TestMethod]
    public async Task GetStreamAsync_WhenDisposed_ThrowsObjectDisposedException()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => _testStream);
        fileResult.Dispose();

        // Act
        await Assert.ThrowsAsync<ObjectDisposedException>(() => fileResult.GetStreamAsync());
    }

    [TestMethod]
    public void FileName_Get_WhenDisposed_ThrowsObjectDisposedException()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => _testStream);
        fileResult.Dispose();

        // Act
        Assert.Throws<ObjectDisposedException>(() => _ = fileResult.FileName);
    }

    [TestMethod]
    public void FilePath_Get_WhenDisposed_ThrowsObjectDisposedException()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => _testStream);
        fileResult.Dispose();

        // Act
        Assert.Throws<ObjectDisposedException>(() => _ = fileResult.FilePath);
    }

    [TestMethod]
    public void ReadFully_ReturnsCorrectData()
    {
        // Arrange
        using var stream = new MemoryStream(_testData);

        // Act
        var result = stream.ToByteArray();

        // Assert
        Assert.AreSequenceEqual(_testData, result);
    }

    [TestMethod]
    public void Dispose_CallsDisposeAction()
    {
        // Arrange
        bool disposeCalled = false;
        var fileResult = new FileResult(TestFilePath, () => _testStream,
            disposing => disposeCalled = true);

        // Act
        fileResult.Dispose();

        // Assert
        Assert.IsTrue(disposeCalled);
    }

    [TestMethod]
    public void Dispose_CanBeCalledMultipleTimes()
    {
        // Arrange
        int disposeCount = 0;
        var fileResult = new FileResult(TestFilePath, () => _testStream,
            disposing => disposeCount++);

        // Act
        fileResult.Dispose();
        fileResult.Dispose();

        // Assert
        Assert.AreEqual(1, disposeCount, "Dispose should only execute once");
    }

    [TestMethod]
    public async Task Dispose_SetsIsDisposedFlag()
    {
        // Arrange
        var fileResult = new FileResult(TestFilePath, () => _testStream);

        // Act
        fileResult.Dispose();

        // Assert - verify through property access exceptions
        await Assert.ThrowsAsync<ObjectDisposedException>(() => fileResult.GetStreamAsync());
    }
}

#pragma warning restore CS0618
