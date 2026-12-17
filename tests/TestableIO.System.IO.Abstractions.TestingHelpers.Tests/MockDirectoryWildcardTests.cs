using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace System.IO.Abstractions.TestingHelpers.Tests;

using XFS = MockUnixSupport;

[TestFixture]
public class MockDirectoryWildcardTests
{
    [TestCase("*.rreq.*.*.*", "result.rreq.001.afd", true)]
    [TestCase("*.rreq.*.*.*.*.*.*.*.*.*", "result.rreq.001.afd", true)]
    [TestCase("*.rreq.*", "result.rreq", true)]
    [TestCase("*.*", "README", true)]
    [TestCase("*.*.*", "README", true)]
    [TestCase("*.txt.*", "file.txt", true)]
    [TestCase("prefix.*", "prefixSuffix", false)]
    [TestCase("foo.*.bar", "foo.bar", false)]
    [TestCase("foo.*.bar", "fooXbar", false)]
    [TestCase("*.rreq.*.*.*", "result.other.001.afd", false)]
    [TestCase("*.txt", "file.txt", true)]
    [TestCase("*.txt", "file.txtx", false)]
    [TestCase("?a.*", "a", false)]
    [TestCase("?a.*", ".a", false)]
    [TestCase("?a.*", "ba", true)]
    [TestCase("*?a.*", "a", false)]
    [TestCase("a?a.*", "aa", false)]
    [TestCase("a?a.*", "a.a", false)]
    [TestCase("a?a.*", "aba", true)]
    [TestCase("a?.*", "a", true)]
    [TestCase("a?.*", "a.b", true)]
    [TestCase("a??.*", "a", true)]
    public async Task WildcardDotsMatchADotOrTheEndOfTheName(string pattern, string name, bool matches)
    {
        foreach (var isDirectory in new[] { false, true })
        {
            var fileSystem = new MockFileSystem();
            var root = XFS.Path(@"c:\test");
            var path = fileSystem.Path.Combine(root, name);
            if (isDirectory)
            {
                fileSystem.AddDirectory(path);
            }
            else
            {
                fileSystem.AddFile(path, new MockFileData("content"));
            }

            var expectedEntries = matches ? new[] { path } : Array.Empty<string>();
            var expectedFiles = isDirectory ? Array.Empty<string>() : expectedEntries;
            var expectedDirectories = isDirectory ? expectedEntries : Array.Empty<string>();

            foreach (var searchOption in new[] { SearchOption.TopDirectoryOnly, SearchOption.AllDirectories })
            {
                await That(fileSystem.Directory.GetFiles(root, pattern, searchOption)).IsEqualTo(expectedFiles);
                await That(fileSystem.Directory.EnumerateFiles(root, pattern, searchOption)).IsEqualTo(expectedFiles);
                await That(fileSystem.Directory.GetDirectories(root, pattern, searchOption)).IsEqualTo(expectedDirectories);
                await That(fileSystem.Directory.EnumerateDirectories(root, pattern, searchOption)).IsEqualTo(expectedDirectories);
                await That(fileSystem.Directory.GetFileSystemEntries(root, pattern, searchOption)).IsEqualTo(expectedEntries);
                await That(fileSystem.Directory.EnumerateFileSystemEntries(root, pattern, searchOption)).IsEqualTo(expectedEntries);

                var info = fileSystem.DirectoryInfo.New(root);
                await That(info.GetFiles(pattern, searchOption).Select(entry => entry.FullName)).IsEqualTo(expectedFiles);
                await That(info.GetDirectories(pattern, searchOption).Select(entry => entry.FullName)).IsEqualTo(expectedDirectories);
                await That(info.GetFileSystemInfos(pattern, searchOption).Select(entry => entry.FullName)).IsEqualTo(expectedEntries);
            }
        }
    }

    [Test]
    public async Task RepeatedWildcardDotsRespectTheSearchDepth()
    {
        var parent = XFS.Path(@"c:\test\result.rreq.001.afd");
        var child = XFS.Path(@"c:\test\nested\result.rreq.002.afd");
        var fileSystem = new MockFileSystem(new Dictionary<string, MockFileData>
        {
            { parent, new MockFileData("parent") },
            { child, new MockFileData("child") }
        });

        await That(fileSystem.Directory.EnumerateFiles(XFS.Path(@"c:\test"), "*.rreq.*.*.*", SearchOption.TopDirectoryOnly))
            .IsEqualTo(new[] { parent });
        await That(fileSystem.Directory.EnumerateFiles(XFS.Path(@"c:\test"), "*.rreq.*.*.*", SearchOption.AllDirectories))
            .IsEqualTo(new[] { parent, child });
    }

#if FEATURE_ENUMERATION_OPTIONS
    [TestCase(MatchType.Simple, false)]
    [TestCase(MatchType.Win32, true)]
    public async Task WildcardDotsRespectTheEnumerationMatchType(MatchType matchType, bool matches)
    {
        var fileSystem = new MockFileSystem();
        var root = XFS.Path(@"c:\test");
        var file = fileSystem.Path.Combine(root, "file.txt");
        var directory = fileSystem.Path.Combine(root, "directory.txt");
        fileSystem.AddFile(file, new MockFileData("content"));
        fileSystem.AddDirectory(directory);
        var options = new EnumerationOptions { MatchType = matchType };
        var expectedFiles = matches ? new[] { file } : Array.Empty<string>();
        var expectedDirectories = matches ? new[] { directory } : Array.Empty<string>();
        var expectedEntries = matches ? new[] { file, directory } : Array.Empty<string>();

        await That(fileSystem.Directory.EnumerateFiles(root, "*.txt.*", options)).IsEqualTo(expectedFiles);
        await That(fileSystem.Directory.EnumerateDirectories(root, "*.txt.*", options)).IsEqualTo(expectedDirectories);
        await That(fileSystem.Directory.EnumerateFileSystemEntries(root, "*.txt.*", options)).IsEqualTo(expectedEntries);

        if (matchType == MatchType.Simple)
        {
            await That(fileSystem.Directory.GetFiles(root, "*.txt.*", options)).IsEqualTo(expectedFiles);
            await That(fileSystem.DirectoryInfo.New(root).GetFiles("*.txt.*", options).Select(entry => entry.FullName))
                .IsEqualTo(expectedFiles);
        }
        else
        {
            Action getFiles = () => fileSystem.Directory.GetFiles(root, "*.txt.*", options);
            await That(getFiles).Throws<NotSupportedException>();
        }
    }
#endif
}
