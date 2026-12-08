namespace System.IO.Abstractions.TestingHelpers.Tests;

using System.Collections.Generic;
using NUnit.Framework;

using XFS = MockUnixSupport;

public class MockFileDeleteTests
{
    [Test]
    public async Task MockFile_Delete_ShouldDeleteFile()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\some_folder\\test");
        var directory = fileSystem.Path.GetDirectoryName(path);
        fileSystem.AddFile(path, new MockFileData("Bla"));

        var fileCount1 = fileSystem.Directory.GetFiles(directory, "*").Length;
        fileSystem.File.Delete(path);
        var fileCount2 = fileSystem.Directory.GetFiles(directory, "*").Length;

        await That(fileCount1).IsEqualTo(1).Because("File should have existed");
        await That(fileCount2).IsEqualTo(0).Because("File should have been deleted");
    }

    [TestCase(" ")]
    [TestCase("   ")]
    [WindowsOnly(WindowsSpecifics.StrictPathRules)]
    public async Task MockFile_Delete_ShouldThrowArgumentExceptionIfPathContainsOnlyWhitespaces(string path)
    {
        // Arrange
        var fileSystem = new MockFileSystem();

        // Act
        Action action = () => fileSystem.File.Delete(path);

        // Assert
        await That(action).Throws<ArgumentException>();
    }

    [Test]
    public async Task MockFile_Delete_ShouldThrowDirectoryNotFoundExceptionIfParentFolderAbsent()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test\\somefile.txt");

        await That(() => fileSystem.File.Delete(path)).Throws<DirectoryNotFoundException>();
    }

    [Test]
    public async Task MockFile_Delete_ShouldSilentlyReturnIfNonExistingFileInExistingFolder()
    {
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>()
        {
            { XFS.Path("C:\\temp\\exist.txt"), new MockFileData("foobar") },
        });

        string filePath = XFS.Path("C:\\temp\\somefile.txt");

        // Delete() returns void, so there is nothing to check here beside absense of an exception
        await That(() => fileSystem.File.Delete(filePath)).DoesNotThrow();
    }

    [Test]
    [WindowsOnly(WindowsSpecifics.OpenFileDeletion)]
    public async Task MockFile_Delete_ShouldThrowIOExceptionIfFileIsOpen()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        using var stream = fileSystem.File.OpenRead(path);

        var exception = await That(() => fileSystem.File.Delete(path)).Throws<IOException>();

        await That(exception.Message).IsEqualTo($"The process cannot access the file '{path}' because it is being used by another process.");
        await That(fileSystem.File.Exists(path)).IsTrue();
    }

    [Test]
    [WindowsOnly(WindowsSpecifics.OpenFileDeletion)]
    public async Task MockFileInfo_Delete_ShouldThrowIOExceptionIfFileIsOpen()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        var fileInfo = fileSystem.FileInfo.New(path);
        using var stream = fileInfo.OpenWrite();

        await That(() => fileInfo.Delete()).Throws<IOException>();
        await That(fileSystem.File.Exists(path)).IsTrue();
    }

    [Test]
    [WindowsOnly(WindowsSpecifics.OpenFileDeletion)]
    public async Task MockFile_Delete_ShouldThrowIOExceptionIfFileIsOpenWithDifferentCasing()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        using var stream = fileSystem.File.OpenRead(path.ToUpperInvariant());

        await That(() => fileSystem.File.Delete(path)).Throws<IOException>();
    }

    [Test]
    public async Task MockFile_Delete_ShouldDeleteFileIfOpenedWithFileShareDelete()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        using var stream = fileSystem.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

        fileSystem.File.Delete(path);

        await That(fileSystem.File.Exists(path)).IsFalse();
    }

    [Test]
    public async Task MockFile_Delete_ShouldDeleteFileAfterStreamIsDisposed()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        fileSystem.File.OpenRead(path).Dispose();

        fileSystem.File.Delete(path);

        await That(fileSystem.File.Exists(path)).IsFalse();
    }

    [Test]
    [UnixOnly(UnixSpecifics.OpenFileDeletion)]
    public async Task MockFile_Delete_ShouldDeleteOpenFileOnUnix()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path(@"C:\some_folder\test.txt");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        using var stream = fileSystem.File.OpenRead(path);

        fileSystem.File.Delete(path);

        await That(fileSystem.File.Exists(path)).IsFalse();
    }
}