using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Abstractions.TestingHelpers;

public class FileHandles
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<Guid, (FileAccess access, FileShare share)>> handles = new();

    public void AddHandle(string path, Guid guid, FileAccess access, FileShare share)
    {
        var pathHandles = handles.GetOrAdd(
            path, 
            _ => new ConcurrentDictionary<Guid, (FileAccess, FileShare)>());

        var requiredShare = AccessToShare(access);
        foreach (var (existingAccess, existingShare) in pathHandles.Values)
        {
            var existingRequiredShare = AccessToShare(existingAccess);
            var existingBlocksNew = (existingShare & requiredShare) != requiredShare;
            var newBlocksExisting = (share & existingRequiredShare) != existingRequiredShare;
            if (existingBlocksNew || newBlocksExisting)
            {
                throw CommonExceptions.ProcessCannotAccessFileInUse(path);
            }
        }
        
        pathHandles[guid] = (access, share);
    }

    public void RemoveHandle(string path, Guid guid)
    {
        if (handles.TryGetValue(path, out var pathHandles))
        {
            pathHandles.TryRemove(guid, out _);
            if (pathHandles.IsEmpty)
            {
                handles.TryRemove(path, out _);
            }
        }
    }

    /// <summary>
    /// Returns <see langword="true" /> when an open handle prevents deleting the file at <paramref name="path" />.
    /// On Windows, a file cannot be deleted while a handle opened without <see cref="FileShare.Delete" /> is open.
    /// Unix allows deleting a file that is still open.
    /// </summary>
    internal bool PreventsDeletion(string path, StringOperations stringOperations)
    {
        if (!MockUnixSupport.IsWindowsPlatform())
        {
            return false;
        }

        foreach (var pathHandles in handles)
        {
            if (!stringOperations.Equals(pathHandles.Key, path))
            {
                continue;
            }

            foreach (var (_, share) in pathHandles.Value.Values)
            {
                if (!share.HasFlag(FileShare.Delete))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static FileShare AccessToShare(FileAccess access)
    {
        var share = FileShare.None;
        if (access.HasFlag(FileAccess.Read))
        {
            share |= FileShare.Read;
        }
        if (access.HasFlag(FileAccess.Write))
        {
            share |= FileShare.Write;
        }
        return share;
    }
}