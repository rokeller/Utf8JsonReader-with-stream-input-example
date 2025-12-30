using System.Buffers;

namespace JsonStreamReadingExample;

partial class BufferManager
{
    private sealed class Segment : ReadOnlySequenceSegment<byte>, IDisposable
    {
        private byte[]? buffer;

        public Segment(int minimumLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumLength);
            buffer = ArrayPool<byte>.Shared.Rent(minimumLength);
            Memory = new ReadOnlyMemory<byte>(buffer);
        }

        public Segment Append(int minimumLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(minimumLength);
            byte[] buf = BufferOrThrow();
            Segment newSegment = new(minimumLength)
            {
                RunningIndex = RunningIndex + buf.Length,
            };
            NextSegment = newSegment;
            Next = NextSegment;
            return newSegment;
        }

        /// <summary>
        /// Fills the buffer with data from the <paramref name="stream"/>.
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
        public bool Fill(Stream stream)
        {
            int len = BufferLength;
            int read = stream.ReadAtLeast(Span, len, throwOnEndOfStream: false);
            BufferTail = read;
            return read == len;
        }

        public Segment? NextSegment { get; private set; }
        public int BufferLength => BufferOrThrow().Length;
        public int UsedLength => BufferTail - BufferHead;
        public Span<byte> Span => BufferOrThrow().AsSpan();

        public int BufferHead { get; internal set; }
        public int BufferTail { get; internal set; }

        public void ResetRunningIndex()
        {
            long nextStart = RunningIndex = 0;
            nextStart += UsedLength;
            Segment? seg = NextSegment;
            // Cascade and accumulate the running index updates to the end of the list.
            while (null != seg)
            {
                seg.RunningIndex = nextStart;
                nextStart += seg.UsedLength;
                seg = seg.NextSegment;
            }
        }

        public void Dispose()
        {
            if (null != buffer)
            {
#if DEBUG_ALLOC
                Console.WriteLine("--- Freeing buffer segment of length {0}", buffer.Length);
#endif
                ArrayPool<byte>.Shared.Return(buffer);
                buffer = null;
            }
        }

        private byte[] BufferOrThrow()
        {
            return buffer ?? throw new ObjectDisposedException(nameof(Segment));
        }
    }
}
