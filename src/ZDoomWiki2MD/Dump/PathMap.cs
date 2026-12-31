using System.Globalization;
using System.Text;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Dump;

/// <summary>Output paths, unique also on case-insensitive file systems.</summary>
public sealed class PathMap : IPathMap
{
    private const string Extension = ".md";

    private static readonly string[] s_folders = ["Classes", "Structs", "CVARs", "CCMDs", "Raze"];

    private static readonly HashSet<string> s_deviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    private readonly Dictionary<int, string> _paths = [];

    public PathMap(IEnumerable<(int Id, string Title, PageType Type)> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);

        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var colliding = new List<(int Id, string Stem)>();

        // All clean names are claimed before any suffix, so a suffixed name can never steal one.
        foreach ((int id, string title, PageType type) in pages.OrderBy(p => p.Id))
        {
            string stem = type.ToFolder() + "/" + Stem(title);
            if (taken.Add(stem + Extension))
            {
                _paths.Add(id, stem + Extension);
            }
            else
            {
                colliding.Add((id, stem));
            }
        }

        foreach ((int id, string stem) in colliding)
        {
            string suffix = "~" + id.ToString(CultureInfo.InvariantCulture);
            string candidate = stem + suffix;
            while (!taken.Add(candidate + Extension))
            {
                candidate += suffix;
            }

            _paths.Add(id, candidate + Extension);
        }
    }

    public string GetPath(int pageId) => _paths[pageId];

    /// <summary>Path of a title inside its type folder, without extension.</summary>
    private static string Stem(string title)
    {
        int colon = title.IndexOf(':');
        if (colon > 0 && colon + 1 < title.Length && title[colon + 1] is not (' ' or '_'))
        {
            string prefix = title[..colon];
            string? folder = Array.Find(s_folders, f => f.Equals(prefix, StringComparison.OrdinalIgnoreCase));
            if (folder is not null)
            {
                return folder + "/" + FileName(title[(colon + 1)..]);
            }
        }

        return FileName(title);
    }

    private static string FileName(string title)
    {
        var builder = new StringBuilder(title.Length);
        foreach (char raw in title)
        {
            bool forbidden = char.IsControl(raw) || char.IsWhiteSpace(raw)
                || raw is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*';
            char c = forbidden ? '_' : raw;
            if (c != '_' || builder.Length == 0 || builder[^1] != '_')
            {
                builder.Append(c);
            }
        }

        string name = builder.ToString().Trim('_', '.');
        if (name.Length == 0)
        {
            return "page";
        }

        // Windows reserves device names whatever the extension.
        int dot = name.IndexOf('.');
        string baseName = dot < 0 ? name : name[..dot];
        return s_deviceNames.Contains(baseName) ? baseName + "_" + name[baseName.Length..] : name;
    }
}
