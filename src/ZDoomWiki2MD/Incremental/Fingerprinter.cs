using System.Security.Cryptography;
using System.Text;
using ZDoomWiki2MD.Conversion;
using ZDoomWiki2MD.Dump;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Incremental;

public sealed class Fingerprinter : IFingerprinter
{
    public string ComputeSource(IReadOnlyList<string> inclusions, ITitleIndex titles)
    {
        ArgumentNullException.ThrowIfNull(inclusions);
        ArgumentNullException.ThrowIfNull(titles);

        return Hash(writer =>
        {
            writer.Write(inclusions.Count);
            foreach (string title in inclusions)
            {
                writer.Write(title);
                WikiPage? page = titles.Find(title);
                writer.Write(page is not null);
                if (page is not null)
                {
                    writer.Write(page.Id);
                    writer.Write(page.RevisionId);
                    WriteOptional(writer, page.RedirectTitle);
                }
            }
        });
    }

    public string ComputeOutput(
        PageType type, string path, IReadOnlyList<string> aliases, IReadOnlyList<LinkTarget> links, ILinkResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(aliases);
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(resolver);

        return Hash(writer =>
        {
            writer.Write(type.ToText());
            writer.Write(path);
            writer.Write(aliases.Count);
            foreach (string alias in aliases)
            {
                writer.Write(alias);
            }

            writer.Write(links.Count);
            foreach (LinkTarget link in links)
            {
                writer.Write(link.ToString());
                ResolvedLink? resolved = resolver.Resolve(link);
                WriteOptional(writer, resolved?.Path);
                WriteOptional(writer, resolved?.Fragment);
                writer.Write(resolved?.IsCode ?? false);
            }
        });
    }

    private static void WriteOptional(BinaryWriter writer, string? value)
    {
        writer.Write(value is not null);
        if (value is not null)
        {
            writer.Write(value);
        }
    }

    // BinaryWriter prefixes every string with its length, so field boundaries are unambiguous.
    private static string Hash(Action<BinaryWriter> write)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
        {
            write(writer);
        }

        return Convert.ToHexStringLower(SHA256.HashData(buffer.ToArray()).AsSpan(0, 16));
    }
}
