using System.Buffers;
using System.Diagnostics;

namespace JsonStreamReadingExample;

internal sealed partial class BufferManager : IDisposable
{
    private readonly int initialMinimumLength;
    private Segment? first;
    private Segment? last;

    public BufferManager(int initialMinimumLength)
    {
        this.initialMinimumLength = initialMinimumLength;
        first = new(initialMinimumLength);
        last = first;
#if DEBUG_ALLOC
        Console.WriteLine("+++ Adding new buffer of length {0}", first.BufferLength);
#endif
    }

    public ReadOnlySequence<byte> GetSequence()
    {
        if (null == first || null == last)
        {
            throw new ObjectDisposedException(nameof(BufferManager));
        }
        ReadOnlySequence<byte> result = new(first, first.BufferHead, last, last.BufferTail);
        return result;
    }

    public void Consume(long numBytes)
    {
        if (null == first || null == last)
        {
            throw new ObjectDisposedException(nameof(BufferManager));
        }

        long remaining = numBytes;
        Segment? seg = first;
        while (seg != null && remaining > 0)
        {
            if (remaining >= seg.UsedLength)
            {
                // We do not need this segment anymore, so we can remove it
                // from the list and dispose it.
                first = seg.NextSegment;
                if (null == seg.Next)
                {
                    // The current segment is the last segment. Since we're
                    // about to dispose it, we cannot refer to it anymore through
                    // last.
                    last = null;
                }
                seg.Dispose();
                remaining -= seg.UsedLength;
                seg = first;
            }
            else
            {
                // The current segment has only partially been consumed. Let's
                // reset its head to the first unconsumed byte.
                // seg.SetBufferHead(Convert.ToInt32(remaining));
                seg.BufferHead = Convert.ToInt32(remaining);
                remaining = 0;
            }
            // Update bookkeeping of the running index: since we remove buffers
            // or partial buffers from the head of the segment list, we need to
            // update the RunningIndex for the rest of the list.
            seg?.ResetRunningIndex();
        }

        // We may have cleaned up the entire list. In that case, let's just
        // initialize it again with a new segment.
        if (null == first)
        {
            Debug.Assert(null == last); // We must also have disposed of the last entry.
            last = first = new(initialMinimumLength);
        }
    }

    /// <summary>
    /// Fills the current segment with data from the <paramref name="stream"/>.
    /// </summary>
    /// <param name="stream">
    /// The <see cref="Stream"/> to get data from.
    /// </param>
    /// <returns>
    /// <c>True</c> if the entire buffer of the segment was filled and there
    /// likely is more data on the stream.
    /// </returns>
    /// <exception cref="ObjectDisposedException">
    /// Thrown when the <see cref="BufferManager"/> is disposed.
    /// </exception>
    public bool FillCurrentSegment(Stream stream)
    {
        return null == last ?
            throw new ObjectDisposedException(nameof(BufferManager)) :
            last.Fill(stream);
    }

    public bool AppendAndFill(Stream stream, int? minimumLength = null)
    {
        Segment seg = Append(minimumLength);
        return seg.Fill(stream);
    }

    private Segment Append(int? minimumLength = null)
    {
        if (null == first || null == last)
        {
            throw new ObjectDisposedException(nameof(BufferManager));
        }
        if (!minimumLength.HasValue)
        {
            // Make sure we have a minimumLength going forward.
            minimumLength = last.BufferLength;
        }
        last = last.Append(minimumLength.Value);
#if DEBUG_ALLOC
        Console.WriteLine("+++ Adding new buffer of length {0}", last.BufferLength);
#endif
        return last;
    }

    public void Dispose()
    {
        Segment? seg = first;
        while (null != seg)
        {
            seg.Dispose();
            // Disposing of the segment above does NOT reset the 'NextSegment' reference.
            seg = seg.NextSegment;
        }
        first = last = null;
    }
}
