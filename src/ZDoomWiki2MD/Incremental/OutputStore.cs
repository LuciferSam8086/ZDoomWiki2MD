using System.Collections.Concurrent;
using System.Text;

namespace ZDoomWiki2MD.Incremental;

/// <summary>
/// Paths are case-sensitive here, also on file systems that are not: a file whose name differs in letter
/// case does not exist, is not deleted, and is replaced when written.
/// </summary>
public sealed class OutputStore : IOutputStore
{
    private readonly string _root;

    // Exact file names per folder, listed once: asking the file system for the case of a name scans the folder.
    private readonly ConcurrentDictionary<string, Lazy<ConcurrentDictionary<string, bool>>> _folders =
        new(StringComparer.OrdinalIgnoreCase);

    public OutputStore(string root) => _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

    public bool Exists(string path)
    {
        string full = FullPath(path);
        return HasExactName(full) && File.Exists(full);
    }

    public bool Write(string path, string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        string full = FullPath(path);
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        if (HasExactName(full))
        {
            if (HasContent(full, bytes))
            {
                return false;
            }
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);

            // Present with another letter case, which overwriting would keep.
            if (File.Exists(full))
            {
                File.Delete(full);
                ForgetOtherCases(full);
            }
        }

        // Through a temporary file: an interrupted run must not leave a truncated page that looks up to date.
        string temporary = full + ".tmp";
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, full, overwrite: true);
        Names(full)[Path.GetFileName(full)] = true;
        return true;
    }

    public bool Delete(string path)
    {
        string full = FullPath(path);
        if (!HasExactName(full) || !File.Exists(full))
        {
            return false;
        }

        File.Delete(full);
        Names(full).TryRemove(Path.GetFileName(full), out _);

        for (string folder = Path.GetDirectoryName(full)!;
            folder.Length > _root.Length && !Directory.EnumerateFileSystemEntries(folder).Any();
            folder = Path.GetDirectoryName(folder)!)
        {
            Directory.Delete(folder);
        }

        return true;
    }

    internal static bool HasContent(string fullPath, ReadOnlySpan<byte> bytes)
    {
        var file = new FileInfo(fullPath);
        return file.Exists && file.Length == bytes.Length && bytes.SequenceEqual(File.ReadAllBytes(fullPath));
    }

    private void ForgetOtherCases(string full)
    {
        ConcurrentDictionary<string, bool> names = Names(full);
        foreach (string name in names.Keys.Where(n => n.Equals(Path.GetFileName(full), StringComparison.OrdinalIgnoreCase)))
        {
            names.TryRemove(name, out _);
        }
    }

    private bool HasExactName(string full) => Names(full).ContainsKey(Path.GetFileName(full));

    private ConcurrentDictionary<string, bool> Names(string full) =>
        _folders.GetOrAdd(Path.GetDirectoryName(full)!, folder => new(() => new(
            Directory.Exists(folder)
                ? Directory.EnumerateFiles(folder).Select(f => KeyValuePair.Create(Path.GetFileName(f), true))
                : [],
            StringComparer.Ordinal))).Value;

    private string FullPath(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        if (!Path.IsPathRooted(path) && !path.Contains(':') && !path.Split('/', '\\').Contains(".."))
        {
            string full = Path.GetFullPath(Path.Combine(_root, path));
            string prefix = Path.EndsInDirectorySeparator(_root) ? _root : _root + Path.DirectorySeparatorChar;
            if (full.StartsWith(prefix, StringComparison.Ordinal) && !Path.EndsInDirectorySeparator(full))
            {
                return full;
            }
        }

        throw new ArgumentException($"Path outside the output folder: '{path}'.", nameof(path));
    }
}
