namespace System.IO.Abstractions.TestingHelpers.Tests;

using System.Collections.Generic;
using System.Threading.Tasks;

using NUnit.Framework;

using XFS = MockUnixSupport;

[TestFixture]
public class MockFileStreamTests
{
    [Test]
    public async Task MockFileStream_SharedReadWrite_SecondHandleSeesWritesFromFirstHandle()
    {
        // Arrange
        var filename = XFS.Path(@"C:\temp\shared.bin");
        var fileSystem = new MockFileSystem();
        fileSystem.AddEmptyFile(filename);
        var results = new List<int>();

        // Act
        using (var file1 = fileSystem.FileStream.New(filename, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite))
        using (var file2 = fileSystem.FileStream.New(filename, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
        {
            var buffer = new byte[4];
            for (int ix = 0; ix < 10; ix++)
            {
                var bytes = BitConverter.GetBytes(ix);
                file1.Position = 0;
                file1.Write(bytes, 0, bytes.Length);
                file1.Flush();

                file2.Position = 0;
                file2.Flush();
                var bytesRead = file2.Read(buffer, 0, buffer.Length);
                await That(bytesRead).IsEqualTo(buffer.Length);
                results.Add(BitConverter.ToInt32(buffer, 0));
            }
        }

        // Assert
        await That(results).IsEqualTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 });
    }

    [Test]
    public async Task MockFileStream_Flush_WritesByteToFile()
    {
        // Arrange
        var filepath = XFS.Path(@"C:\something\foo.txt");
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>());
        fileSystem.AddDirectory(XFS.Path(@"C:\something"));

        var cut = new MockFileStream(fileSystem, filepath, FileMode.Create);

        // Act
        cut.WriteByte(255);
        cut.Flush();

        // Assert
        await That(fileSystem.GetFile(filepath).Contents)
            .IsEqualTo(new byte[] { 255 });
    }

    [Test]
    public async Task MockFileStream_FlushAsync_WritesByteToFile()
    {
        // bug replication test for issue
        // https://github.com/TestableIO/System.IO.Abstractions/issues/959

        // Arrange
        var filepath = XFS.Path(@"C:\something\foo.txt");
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>());
        fileSystem.AddDirectory(XFS.Path(@"C:\something"));

        var cut = new MockFileStream(fileSystem, filepath, FileMode.Create);

        // Act
        await cut.WriteAsync(new byte[] { 255 }, 0, 1);
        await cut.FlushAsync();

        // Assert
        await That(fileSystem.GetFile(filepath).Contents)
            .IsEqualTo(new byte[] { 255 });
    }

    [Test]
    public async Task MockFileStream_Dispose_ShouldNotResurrectFile()
    {
        // path in this test case is a subject to Directory.GetParent(path) Linux issue
        // https://github.com/TestableIO/System.IO.Abstractions/issues/395
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\some_folder\\test");
        var directory = fileSystem.Path.GetDirectoryName(path);
        fileSystem.AddFile(path, new MockFileData("Bla"));
        var stream = fileSystem.File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Delete);

        var fileCount1 = fileSystem.Directory.GetFiles(directory, "*").Length;
        fileSystem.File.Delete(path);
        var fileCount2 = fileSystem.Directory.GetFiles(directory, "*").Length;
        stream.Dispose();
        var fileCount3 = fileSystem.Directory.GetFiles(directory, "*").Length;

        await That(fileCount1).IsEqualTo(1).Because("File should have existed");
        await That(fileCount2).IsEqualTo(0).Because("File should have been deleted");
        await That(fileCount3).IsEqualTo(0).Because("Disposing stream should not have resurrected the file");
    }

    [Test]
    public async Task MockFileStream_Constructor_Reading_Nonexistent_File_Throws_Exception()
    {
        // Arrange
        var nonexistentFilePath = XFS.Path(@"c:\something\foo.txt");
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>());
        fileSystem.AddDirectory(XFS.Path(@"C:\something"));

        // Act
        await That(() => new MockFileStream(fileSystem, nonexistentFilePath, FileMode.Open)).Throws<FileNotFoundException>();

        // Assert - expect an exception
    }

    [Test]
    public async Task MockFileStream_Constructor_ReadTypeNotWritable()
    {
        // Arrange
        var filePath = @"C:\test.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("hi") }
        });

        // Act
        var stream = new MockFileStream(fileSystem, filePath, FileMode.Open, FileAccess.Read);

        await That(stream.CanWrite).IsFalse();
        await That(() => stream.WriteByte(1)).Throws<NotSupportedException>();
    }

    [Test]
    [TestCase(FileAccess.Write)]
    [TestCase(FileAccess.ReadWrite)]
    public async Task MockFileStream_Constructor_WriteAccessOnReadOnlyFile_Throws_Exception(
        FileAccess fileAccess)
    {
        // Arrange
        var filePath = @"C:\test.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("hi") { Attributes = FileAttributes.ReadOnly } }
        });

        // Act
        await That(() => new MockFileStream(fileSystem, filePath, FileMode.Open, fileAccess)).Throws<UnauthorizedAccessException>();
    }

    [Test]
    public async Task MockFileStream_Constructor_ReadAccessOnReadOnlyFile_Does_Not_Throw_Exception()
    {
        // Arrange
        var filePath = @"C:\test.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("hi") { Attributes = FileAttributes.ReadOnly } }
        });

        // Act
        await That(() => new MockFileStream(fileSystem, filePath, FileMode.Open, FileAccess.Read)).DoesNotThrow();
    }


    [Test]
    public async Task MockFileStream_Constructor_WriteAccessOnNonReadOnlyFile_Does_Not_Throw_Exception()
    {
        // Arrange
        var filePath = @"C:\test.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("hi") { Attributes = FileAttributes.Normal } }
        });

        // Act
        await That(() => new MockFileStream(fileSystem, filePath, FileMode.Open, FileAccess.Write)).DoesNotThrow();
    }

    [Test]
    [TestCase(FileShare.None, FileAccess.Read)]
    [TestCase(FileShare.None, FileAccess.ReadWrite)]
    [TestCase(FileShare.None, FileAccess.Write)]
    [TestCase(FileShare.Read, FileAccess.Write)]
    [TestCase(FileShare.Read, FileAccess.ReadWrite)]
    [TestCase(FileShare.Write, FileAccess.Read)]
    public async Task MockFileStream_Constructor_Insufficient_FileShare_Throws_Exception(
        FileShare allowedFileShare,
        FileAccess fileAccess)
    {
        var filePath = @"C:\locked.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("cannot access") { AllowedFileShare = allowedFileShare } }
        });

        await That(() => new MockFileStream(fileSystem, filePath, FileMode.Open, fileAccess)).Throws<IOException>();
    }

    [Test]
    [TestCase(FileShare.Read, FileAccess.Read)]
    [TestCase(FileShare.Read | FileShare.Write, FileAccess.Read)]
    [TestCase(FileShare.Read | FileShare.Write, FileAccess.ReadWrite)]
    [TestCase(FileShare.ReadWrite, FileAccess.Read)]
    [TestCase(FileShare.ReadWrite, FileAccess.ReadWrite)]
    [TestCase(FileShare.ReadWrite, FileAccess.Write)]
    public async Task MockFileStream_Constructor_Sufficient_FileShare_Does_Not_Throw_Exception(
        FileShare allowedFileShare,
        FileAccess fileAccess)
    {
        var filePath = @"C:\locked.txt";
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { filePath, new MockFileData("cannot access") { AllowedFileShare = allowedFileShare } }
        });

        await That(() => new MockFileStream(fileSystem, filePath, FileMode.Open, fileAccess)).DoesNotThrow();
    }

    [Test]
    public async Task MockFileStream_Close_MultipleCallsDoNotThrow()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        var stream = fileSystem.File.OpenRead(path);

        // Act
        stream.Close();

        // Assert
        await That(() => stream.Close()).DoesNotThrow();
    }

    [Test]
    public async Task MockFileStream_Dispose_MultipleCallsDoNotThrow()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test");
        fileSystem.AddFile(path, new MockFileData("Bla"));
        var stream = fileSystem.File.OpenRead(path);

        // Act
        stream.Dispose();

        // Assert
        await That(() => stream.Dispose()).DoesNotThrow();
    }

    [Test]
    public async Task MockFileStream_Dispose_OperationsAfterDisposeThrow()
    {
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test");
        fileSystem.AddFile(path, new MockFileData(new byte[0]));
        var stream = fileSystem.FileInfo.New(path).OpenWrite();

        // Act
        stream.Dispose();

        // Assert
        await That(() => stream.WriteByte(0)).Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task MockFileStream_Flush_ShouldNotChangePosition()
    {
        // Arrange
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test");
        fileSystem.AddFile(path, new MockFileData(new byte[0]));

        using (var stream = fileSystem.FileInfo.New(path).OpenWrite())
        {
            // Act
            stream.Write(new byte[400], 0, 400);
            stream.Seek(200, SeekOrigin.Begin);
            stream.Flush();

            // Assert
            await That(stream.Position).IsEqualTo(200);
        }
    }

    [Test]
    public async Task MockFileStream_FlushBool_ShouldNotChangePosition([Values] bool flushToDisk)
    {
        // Arrange
        var fileSystem = new MockFileSystem();
        var path = XFS.Path("C:\\test");
        fileSystem.AddFile(path, new MockFileData(new byte[0]));

        using (var stream = fileSystem.FileInfo.New(path).OpenWrite())
        {
            // Act
            stream.Write(new byte[400], 0, 400);
            stream.Seek(200, SeekOrigin.Begin);
            stream.Flush(flushToDisk);

            // Assert
            await That(stream.Position).IsEqualTo(200);
        }
    }

    [Test]
    public async Task MockFileStream_Null_ShouldReturnSingletonObject()
    {
        var result1 = MockFileStream.Null;
        var result2 = MockFileStream.Null;

        await That(result1).IsSameAs(result2);
    }
        
#if FEATURE_ASYNC_FILE
    [Test]
    public async Task MockFileStream_DisposeAsync_ShouldNotThrow()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        {
            await using var reportStream = fileSystem.File.OpenRead("foo.txt");
        }
    }
#endif

    [Test]
    public async Task MockFileStream_Null_ShouldHaveExpectedProperties()
    {
        var result = MockFileStream.Null;

        await That(result.Name).IsEqualTo(".");
        await That(result.Length).IsEqualTo(0);
        await That(result.IsAsync).IsTrue();
    }
        
    [Test]
    [TestCase(0)]
    [TestCase(-1)]
    public async Task MockFileStream_WhenBufferSizeIsNotPositive_ShouldThrowArgumentNullException(int bufferSize)
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        fileSystem.File.WriteAllText("bar.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenRead();
        using var destination = fileSystem.FileInfo.New(@"bar.txt").OpenWrite();

        async Task Act() =>
            await source.CopyToAsync(destination, bufferSize);
        await That(Act).Throws<ArgumentOutOfRangeException>();
    }
        
    [Test]
    public async Task MockFileStream_WhenDestinationIsClosed_ShouldThrowObjectDisposedException()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenRead();
        using var destination = new MemoryStream();
        destination.Close();

        async Task Act() =>
            await source.CopyToAsync(destination);
        await That(Act).Throws<ObjectDisposedException>();
    }
        
    [Test]
    public async Task MockFileStream_WhenDestinationIsNull_ShouldThrowArgumentNullException()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenRead();

        async Task Act() =>
            await source.CopyToAsync(null);
        await That(Act).Throws<ArgumentNullException>();
    }
        
    [Test]
    public async Task MockFileStream_WhenDestinationIsReadOnly_ShouldThrowNotSupportedException()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        fileSystem.File.WriteAllText("bar.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenRead();
        using var destination = fileSystem.FileInfo.New(@"bar.txt").OpenRead();

        async Task Act() =>
            await source.CopyToAsync(destination);
        await That(Act).Throws<NotSupportedException>();
    }

    [Test]
    public async Task MockFileStream_WhenSourceIsClosed_ShouldThrowObjectDisposedException()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        fileSystem.File.WriteAllText("bar.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenRead();
        using var destination = fileSystem.FileInfo.New(@"bar.txt").OpenWrite();
        source.Close();

        async Task Act() =>
            await source.CopyToAsync(destination);
        await That(Act).Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task MockFileStream_WhenSourceIsWriteOnly_ShouldThrowNotSupportedException()
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        fileSystem.File.WriteAllText("bar.txt", "");
        using var source = fileSystem.FileInfo.New(@"foo.txt").OpenWrite();
        using var destination = fileSystem.FileInfo.New(@"bar.txt").OpenWrite();

        async Task Act() =>
            await source.CopyToAsync(destination);
        await That(Act).Throws<NotSupportedException>();
    }

    [Test]
    [TestCase(FileShare.None, FileAccess.Read)]
    [TestCase(FileShare.None, FileAccess.ReadWrite)]
    [TestCase(FileShare.None, FileAccess.Write)]
    [TestCase(FileShare.Read, FileAccess.Write)]
    [TestCase(FileShare.Read, FileAccess.ReadWrite)]
    [TestCase(FileShare.Write, FileAccess.Read)]
    public async Task MockFileStream_ConflictingShareOrAccess_ShouldThrowUntilHandleReleased(
        FileShare share,
        FileAccess access)
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        using (new MockFileStream(fileSystem, "foo.txt", FileMode.Open, FileAccess.Read, share))
        {
            await That(() => new MockFileStream(fileSystem, "foo.txt", FileMode.Open, access)).Throws<IOException>();
        }
        await That(() => new MockFileStream(fileSystem, "foo.txt", FileMode.Open, access)).DoesNotThrow();
    }

    [Test]
    [TestCase(FileShare.Read, FileAccess.Read)]
    [TestCase(FileShare.Read | FileShare.Write, FileAccess.Read)]
    [TestCase(FileShare.Read | FileShare.Write, FileAccess.ReadWrite)]
    [TestCase(FileShare.ReadWrite, FileAccess.Read)]
    [TestCase(FileShare.ReadWrite, FileAccess.ReadWrite)]
    [TestCase(FileShare.ReadWrite, FileAccess.Write)]
    public async Task MockFileStream_CompatibleShareOrAccess_ShouldNotThrow(
        FileShare share,
        FileAccess access)
    {
        var fileSystem = new MockFileSystem();
        fileSystem.File.WriteAllText("foo.txt", "");
        using (new MockFileStream(fileSystem, "foo.txt", FileMode.Open, FileAccess.Read, share))
        {
            await That(() => new MockFileStream(fileSystem, "foo.txt", FileMode.Open, access)).DoesNotThrow();
        }
    }

    [Test]
    public async Task MockFileStream_Flush_WhenFileIsRemovedBeforeFetch_ShouldNotThrow()
    {
        var path = XFS.Path(@"C:\temp\flush-race.txt");
        var fileSystem = new MockFileSystem();
        fileSystem.AddFile(path, new MockFileData("abc"));
        var accessor = new RemoveBeforeFirstGetFileAccessor(fileSystem);
        using var stream = new MockFileStream(accessor, path, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);
        stream.WriteByte(1);
        accessor.RemoveFileBeforeNextGetFile = true;

        await That(() => stream.Flush()).DoesNotThrow();
        await That(accessor.GetFileInterceptionConsumed).IsTrue();
        await That(fileSystem.File.Exists(path)).IsFalse();
    }

    private sealed class RemoveBeforeFirstGetFileAccessor(MockFileSystem inner) : IMockFileDataAccessor
    {
        public bool RemoveFileBeforeNextGetFile { get; set; }

        public bool GetFileInterceptionConsumed { get; private set; }

        public bool FileExists(string path) => inner.FileExists(path);

        public MockFileData GetFile(string path)
        {
            if (RemoveFileBeforeNextGetFile)
            {
                RemoveFileBeforeNextGetFile = false;
                GetFileInterceptionConsumed = true;
                inner.RemoveFile(path);
            }

            return inner.GetFile(path);
        }

        public MockFileData AdjustTimes(MockFileData fileData, TimeAdjustments timeAdjustments) => inner.AdjustTimes(fileData, timeAdjustments);
        public MockDriveData GetDrive(string name) => inner.GetDrive(name);
        public void AddFile(string path, MockFileData mockFile, bool verifyAccess = true) => inner.AddFile(path, mockFile, verifyAccess);
        public void AddDirectory(string path) => inner.AddDirectory(path);
        public void AddDrive(string name, MockDriveData mockDrive) => inner.AddDrive(name, mockDrive);
        public void AddFileFromEmbeddedResource(string path, System.Reflection.Assembly resourceAssembly, string embeddedResourcePath) => inner.AddFileFromEmbeddedResource(path, resourceAssembly, embeddedResourcePath);
        public void AddFilesFromEmbeddedNamespace(string path, System.Reflection.Assembly resourceAssembly, string embeddedResourcePath) => inner.AddFilesFromEmbeddedNamespace(path, resourceAssembly, embeddedResourcePath);
        public void MoveDirectory(string sourcePath, string destPath) => inner.MoveDirectory(sourcePath, destPath);
        public void RemoveFile(string path, bool verifyAccess = true) => inner.RemoveFile(path, verifyAccess);
        public IEnumerable<string> AllPaths => inner.AllPaths;
        public IEnumerable<string> AllFiles => inner.AllFiles;
        public IEnumerable<string> AllDirectories => inner.AllDirectories;
        public IEnumerable<string> AllDrives => inner.AllDrives;
        public StringOperations StringOperations => inner.StringOperations;
        public PathVerifier PathVerifier => inner.PathVerifier;
        public IFileSystem FileSystem => inner.FileSystem;
        public FileHandles FileHandles => inner.FileHandles;
        public IFile File => inner.File;
        public IDirectory Directory => inner.Directory;
        public IFileInfoFactory FileInfo => inner.FileInfo;
        public IFileStreamFactory FileStream => inner.FileStream;
        public IPath Path => inner.Path;
        public IDirectoryInfoFactory DirectoryInfo => inner.DirectoryInfo;
        public IDriveInfoFactory DriveInfo => inner.DriveInfo;
        public IFileSystemWatcherFactory FileSystemWatcher => inner.FileSystemWatcher;
        public IFileVersionInfoFactory FileVersionInfo => inner.FileVersionInfo;
#if FEATURE_RANDOM_ACCESS
        public IRandomAccess RandomAccess => inner.RandomAccess;
#endif
    }
}
