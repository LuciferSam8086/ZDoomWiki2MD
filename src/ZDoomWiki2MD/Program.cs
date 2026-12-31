using System.Diagnostics;
using ZDoomWiki2MD;

if (args is not [var dump, var output])
{
    Console.Error.WriteLine("Usage: ZDoomWiki2MD <dump.xml> <output folder>");
    return 2;
}

try
{
    var clock = Stopwatch.StartNew();
    using var stream = new FileStream(dump, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
    var progress = new ConsoleProgress(Console.Error, !Console.IsErrorRedirected);
    ConversionResult result = ConversionPipeline.Run(stream, output, progress: progress);

    foreach ((string name, string page) in result.UnknownTemplates.OrderBy(pair => pair.Key, StringComparer.Ordinal))
    {
        Console.Error.WriteLine($"Unknown template, left as text: {{{{{name}}}}} in '{page}'");
    }

    Console.WriteLine(FormattableString.Invariant(
        $"Skipped: {result.Skipped}, converted: {result.Converted}, written: {result.Written}, deleted: {result.Deleted} ({clock.Elapsed.TotalSeconds:0.0} s)"));
    return 0;
}
catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
{
    Console.Error.WriteLine("Error: " + e.Message);
    return 1;
}
