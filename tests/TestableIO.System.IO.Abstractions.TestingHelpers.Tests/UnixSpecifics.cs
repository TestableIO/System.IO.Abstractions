namespace System.IO.Abstractions.TestingHelpers.Tests;

internal static class UnixSpecifics
{
    public const string SlashRoot = "Filesystem root is just '/' on Unix";

    public const string CaseSensitivity = "Paths are case-sensitive on Unix";

    public const string WhitespaceOnlyNames = "Whitespace-only names are legal on Unix";

    public const string OpenFileDeletion = "Unix allows deleting a file that is still open";
}