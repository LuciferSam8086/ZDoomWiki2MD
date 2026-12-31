using System.Diagnostics;
using System.Text.RegularExpressions;

namespace ZDoomWiki2MD.Tests;

public sealed class ConsoleProgressTests
{
    private static readonly Regex s_percent = new(@"(\d+)% \(", RegexOptions.CultureInvariant);

    [Fact]
    public void Percentage_reaches_100_when_skipped_pages_count()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: false);

        using (ConsoleProgress.Phase phase = progress.StartPhase("Converting", 10))
        {
            for (int i = 0; i < 6; i++)
            {
                phase.Skipped();
            }

            for (int i = 0; i < 4; i++)
            {
                phase.Processed(Stopwatch.GetTimestamp());
            }

            phase.Complete();
        }

        string output = text.ToString();
        Assert.Contains("Converting: 100% (10/10)", output);
        Assert.EndsWith("\n", output);
    }

    [Fact]
    public void Time_per_page_is_omitted_when_no_page_was_processed()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: false);

        using (ConsoleProgress.Phase phase = progress.StartPhase("Analyzing", 5))
        {
            for (int i = 0; i < 5; i++)
            {
                phase.Skipped();
            }

            phase.Complete();
        }

        Assert.DoesNotContain("ms/page", text.ToString());
        Assert.Contains("Analyzing:  100% (5/5)", text.ToString());
    }

    [Fact]
    public void Time_per_page_is_shown_when_pages_were_processed()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: false);

        using (ConsoleProgress.Phase phase = progress.StartPhase("Converting", 2))
        {
            phase.Processed(Stopwatch.GetTimestamp());
            phase.Processed(Stopwatch.GetTimestamp());
            phase.Complete();
        }

        Assert.Matches(@"Converting: 100% \(2/2\), \d+\.\d ms/page, \d+\.\d s\n$", text.ToString());
    }

    [Fact]
    public void Non_interactive_output_has_no_carriage_return()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: false);

        using (ConsoleProgress.Phase phase = progress.StartPhase("Converting", 1000))
        {
            for (int i = 0; i < 1000; i++)
            {
                phase.Skipped();
            }

            phase.Complete();
        }

        string output = text.ToString();
        Assert.DoesNotContain('\r', output);
        Assert.Equal(10, output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public void Parallel_updates_never_go_backwards()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: false);

        using (ConsoleProgress.Phase phase = progress.StartPhase("Converting", 100_000))
        {
            Parallel.For(0, 100_000, i =>
            {
                if (i % 3 == 0)
                {
                    phase.Processed(Stopwatch.GetTimestamp());
                }
                else
                {
                    phase.Skipped();
                }
            });

            phase.Complete();
        }

        int previous = -1;
        foreach (string line in text.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int percent = int.Parse(s_percent.Match(line).Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
            Assert.True(percent >= previous, $"Percentage went back: {line}");
            previous = percent;
        }

        Assert.Equal(100, previous);
    }

    [Fact]
    public void Interrupted_interactive_phase_ends_its_line()
    {
        var text = new StringWriter();
        var progress = new ConsoleProgress(text, interactive: true);

        Action interrupted = () =>
        {
            using ConsoleProgress.Phase phase = progress.StartPhase("Converting", 10);
            phase.Skipped();
            throw new InvalidOperationException("boom");
        };

        Assert.Throws<InvalidOperationException>(interrupted);

        Assert.Equal("\rConverting:  10% (1/10)\n", text.ToString());
    }
}
