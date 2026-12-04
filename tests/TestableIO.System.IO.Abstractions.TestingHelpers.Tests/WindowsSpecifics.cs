namespace System.IO.Abstractions.TestingHelpers.Tests;

internal static class WindowsSpecifics
{
    public const string Drives = "Drives are a Windows-only concept";

    public const string AccessControlLists = "ACLs are a Windows-only concept";

    public const string UNCPaths = "UNC paths are a Windows-only concept";

    public const string StrictPathRules = "Windows has stricter path rules than other platforms";

    public const string CaseInsensitivity = "Paths are case-insensitive on Windows";

    public const string OpenFileDeletion = "Windows does not delete a file that is open without FileShare.Delete";
}