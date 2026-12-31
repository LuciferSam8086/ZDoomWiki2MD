using System.Globalization;
using System.Xml;
using ZDoomWiki2MD.Model;

namespace ZDoomWiki2MD.Dump;

/// <summary>Streaming reader of a MediaWiki XML export, with or without history.</summary>
public static class DumpReader
{
    /// <summary>Latest revision of every page in a relevant namespace, ordered by id.</summary>
    /// <exception cref="InvalidDataException">
    /// The file is truncated or invalid. A partial result is never returned, because the pages missing from it
    /// would be deleted from the output.
    /// </exception>
    public static IReadOnlyList<WikiPage> Read(Stream xml)
    {
        ArgumentNullException.ThrowIfNull(xml);

        var pages = new List<WikiPage>();
        try
        {
            using var reader = XmlReader.Create(xml, new XmlReaderSettings { IgnoreComments = true });
            if (reader.MoveToContent() != XmlNodeType.Element || reader.LocalName != "mediawiki")
            {
                throw new InvalidDataException("Not a MediaWiki XML export: the root element is not <mediawiki>.");
            }

            if (Enter(reader))
            {
                while (reader.MoveToContent() != XmlNodeType.EndElement)
                {
                    if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "page")
                    {
                        if (ReadPage(reader) is { } page)
                        {
                            pages.Add(page);
                        }
                    }
                    else
                    {
                        reader.Skip();
                    }
                }

                reader.ReadEndElement();
            }

            // Anything after the root element makes the reader throw.
            while (reader.Read())
            {
            }
        }
        catch (Exception e) when (e is XmlException or FormatException or OverflowException)
        {
            throw new InvalidDataException("Invalid or truncated XML dump: " + e.Message, e);
        }

        pages.Sort((a, b) => a.Id.CompareTo(b.Id));
        return pages;
    }

    /// <summary>Moves inside the current element. False if it is empty, and then it is already consumed.</summary>
    private static bool Enter(XmlReader reader)
    {
        bool empty = reader.IsEmptyElement;
        reader.Read();
        return !empty;
    }

    private static WikiPage? ReadPage(XmlReader reader)
    {
        string? title = null;
        string? redirect = null;
        int? ns = null;
        int? id = null;
        Revision? latest = null;

        if (Enter(reader))
        {
            while (reader.MoveToContent() != XmlNodeType.EndElement)
            {
                if (reader.NodeType != XmlNodeType.Element || (ns is { } n && !WikiNamespace.IsRelevant(n)))
                {
                    reader.Skip();
                    continue;
                }

                switch (reader.LocalName)
                {
                    case "title":
                        title = reader.ReadElementContentAsString();
                        break;
                    case "ns":
                        ns = reader.ReadElementContentAsInt();
                        break;
                    case "id":
                        id = reader.ReadElementContentAsInt();
                        break;
                    case "redirect":
                        redirect = reader.GetAttribute("title")
                            ?? throw new InvalidDataException($"Redirect without target in page '{title}'.");
                        reader.Skip();
                        break;
                    case "revision":
                        latest = ReadRevision(reader, latest);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            reader.ReadEndElement();
        }

        if (ns is { } other && !WikiNamespace.IsRelevant(other))
        {
            return null;
        }

        if (title is null || ns is null || id is null || latest is not { } revision)
        {
            throw new InvalidDataException($"Incomplete page '{title}': title, ns, id and a revision are required.");
        }

        return new WikiPage(id.Value, ns.Value, title, redirect, revision.Id, revision.Timestamp, revision.Text);
    }

    /// <summary>Returns the newer of the current revision and <paramref name="latest"/>.</summary>
    private static Revision ReadRevision(XmlReader reader, Revision? latest)
    {
        long? id = null;
        DateTimeOffset? timestamp = null;
        string? text = null;

        if (Enter(reader))
        {
            while (reader.MoveToContent() != XmlNodeType.EndElement)
            {
                if (reader.NodeType != XmlNodeType.Element)
                {
                    reader.Skip();
                    continue;
                }

                // Only direct children are seen here, so the <id> of <contributor> is not mistaken for ours.
                switch (reader.LocalName)
                {
                    case "id":
                        id = reader.ReadElementContentAsLong();
                        break;
                    case "timestamp":
                        timestamp = DateTimeOffset.Parse(
                            reader.ReadElementContentAsString(),
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                        break;
                    case "text" when id is null || timestamp is null || IsNewer(timestamp.Value, id.Value, latest):
                        text = reader.ReadElementContentAsString();
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            reader.ReadEndElement();
        }

        if (id is null || timestamp is null)
        {
            throw new InvalidDataException("Revision without id or timestamp.");
        }

        return IsNewer(timestamp.Value, id.Value, latest)
            ? new Revision(id.Value, timestamp.Value, text ?? "")
            : latest!.Value;
    }

    private static bool IsNewer(DateTimeOffset timestamp, long id, Revision? other) =>
        other is not { } o || timestamp > o.Timestamp || (timestamp == o.Timestamp && id > o.Id);

    private readonly record struct Revision(long Id, DateTimeOffset Timestamp, string Text);
}
