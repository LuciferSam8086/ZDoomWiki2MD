using System.Diagnostics;
using System.Globalization;

namespace ZDoomWiki2MD;

/// <summary>
/// Progress of the conversion phases on a text writer: percentage, pages done and average time per processed page.
/// Phases run one after the other. Within a phase, pages may be reported from many threads at once.
/// </summary>
public sealed class ConsoleProgress
{
    private static readonly long s_updateInterval = Stopwatch.Frequency / 10;

    private readonly TextWriter _writer;
    private readonly bool _interactive;
    private readonly object _lock = new();
    private bool _lineOpen; // Interactive only. Guarded by _lock.
    private int _lastLength; // Length of the rewritten line. Guarded by _lock.

    /// <param name="writer">Destination, usually standard error.</param>
    /// <param name="interactive">True for a terminal: one line rewritten in place. False: one line every 10%.</param>
    public ConsoleProgress(TextWriter writer, bool interactive)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _writer = writer;
        _interactive = interactive;
    }

    /// <param name="total">Number of units (pages or bytes) the phase reaches at 100%.</param>
    public Phase StartPhase(string name, long total)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        return new Phase(this, name, total);
    }

    /// <summary>
    /// One phase. <see cref="Complete"/> writes its last line, with the elapsed time. Disposing it without completing
    /// (for example because an exception interrupted it) ends the line in progress, so that the next output starts on a new line.
    /// </summary>
    public sealed class Phase : IDisposable
    {
        private readonly ConsoleProgress _owner;
        private readonly string _name;
        private readonly long _total;
        private readonly long _started = Stopwatch.GetTimestamp();
        private long _done;
        private long _timedPages;
        private long _timedTicks;
        private long _nextTick; // Interactive: timestamp from which a line is due. Accessed with Volatile.
        private int _nextPercent = 10; // Non-interactive: percentage from which a line is due. Accessed with Volatile.
        private bool _finished; // Guarded by the owner's lock.

        internal Phase(ConsoleProgress owner, string name, long total)
        {
            _owner = owner;
            _name = name;
            _total = total;
        }

        /// <summary>A page that needed no work. It counts towards the percentage, not towards the time per page.</summary>
        public void Skipped() => Advance(Interlocked.Increment(ref _done));

        /// <summary>A page really processed, started at <paramref name="startTimestamp"/> (see <see cref="Stopwatch.GetTimestamp()"/>).</summary>
        public void Processed(long startTimestamp)
        {
            Interlocked.Add(ref _timedTicks, Stopwatch.GetTimestamp() - startTimestamp);
            Interlocked.Increment(ref _timedPages);
            Advance(Interlocked.Increment(ref _done));
        }

        /// <summary>Position of a sequential reader, in the units of the phase total. Never moves the percentage backwards.</summary>
        public void ReportPosition(long position)
        {
            long seen = Interlocked.Read(ref _done);
            while (position > seen)
            {
                long before = Interlocked.CompareExchange(ref _done, position, seen);
                if (before == seen)
                {
                    break;
                }

                seen = before;
            }

            Advance(position);
        }

        /// <summary>Writes the last line of the phase, at 100%, with its elapsed time.</summary>
        public void Complete()
        {
            lock (_owner._lock)
            {
                if (_finished)
                {
                    return;
                }

                _finished = true;
                Interlocked.Exchange(ref _done, _total);
                _owner.WriteFinal(Describe(_total, final: true));
            }
        }

        public void Dispose()
        {
            lock (_owner._lock)
            {
                if (_finished)
                {
                    return;
                }

                // Interrupted: leave the console on a clean line.
                _finished = true;
                _owner.EndOpenLine();
            }
        }

        private void Advance(long done)
        {
            if (!IsLineDue(done))
            {
                return;
            }

            lock (_owner._lock)
            {
                if (_finished)
                {
                    return;
                }

                // Checked again under the lock, so that lines are written in order and never go backwards.
                long current = Interlocked.Read(ref _done);
                if (!IsLineDue(current))
                {
                    return;
                }

                if (_owner._interactive)
                {
                    Volatile.Write(ref _nextTick, Stopwatch.GetTimestamp() + s_updateInterval);
                    _owner.Rewrite(Describe(current, final: false));
                }
                else
                {
                    Volatile.Write(ref _nextPercent, Percent(current) / 10 * 10 + 10);
                    _owner.WriteLine(Describe(current, final: false));
                }
            }
        }

        private bool IsLineDue(long done) => _owner._interactive
            ? Stopwatch.GetTimestamp() >= Volatile.Read(ref _nextTick)
            : Percent(done) >= Volatile.Read(ref _nextPercent) && Percent(done) < 100;

        private int Percent(long done) =>
            _total <= 0 ? 100 : (int)(Math.Min(done, _total) * 100 / _total);

        private string Describe(long done, bool final)
        {
            string line = string.Format(
                CultureInfo.InvariantCulture, "{0,-12}{1,3}% ({2}/{3})", _name + ":", Percent(done), done, _total);

            long pages = Interlocked.Read(ref _timedPages);
            if (pages > 0)
            {
                double msPerPage = Interlocked.Read(ref _timedTicks) * 1000.0 / Stopwatch.Frequency / pages;
                line += string.Format(CultureInfo.InvariantCulture, ", {0:F1} ms/page", msPerPage);
            }

            if (final)
            {
                line += string.Format(
                    CultureInfo.InvariantCulture, ", {0:F1} s", Stopwatch.GetElapsedTime(_started).TotalSeconds);
            }

            return line;
        }
    }

    // Callers hold the lock.

    private void Rewrite(string text)
    {
        int padding = Math.Max(0, _lastLength - text.Length);
        _writer.Write('\r');
        _writer.Write(text + new string(' ', padding));
        _lineOpen = true;
        _lastLength = text.Length;
    }

    private void WriteLine(string text) => _writer.Write(text + "\n");

    private void WriteFinal(string text)
    {
        if (_interactive)
        {
            Rewrite(text);
            EndOpenLine();
        }
        else
        {
            WriteLine(text);
        }
    }

    private void EndOpenLine()
    {
        if (_lineOpen)
        {
            _writer.Write('\n');
            _lineOpen = false;
            _lastLength = 0;
        }
    }
}

/// <summary>Read-only view of a seekable stream that reports its position to a phase after every read.</summary>
internal sealed class PhaseReportingStream(Stream inner, ConsoleProgress.Phase phase) : Stream
{
    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => inner.CanSeek;

    public override bool CanWrite => false;

    public override long Length => inner.Length;

    public override long Position
    {
        get => inner.Position;
        set => inner.Position = value;
    }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int read = inner.Read(buffer, offset, count);
        phase.ReportPosition(inner.Position);
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        int read = inner.Read(buffer);
        phase.ReportPosition(inner.Position);
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
