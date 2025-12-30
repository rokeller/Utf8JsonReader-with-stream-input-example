using System.Diagnostics;
using System.Text.Json;

namespace JsonStreamReadingExample;

internal sealed class JsonStreamProvider(
    Stream stream,
    int? maxTokenSize = null
) : IDisposable
{
    private const int DefaultBufferSize = 4 * 1024;
    private readonly BufferManager buffer = new(maxTokenSize.HasValue ? 2 * maxTokenSize.Value : DefaultBufferSize);

    private StateMachineState state = StateMachineState.Initialized;

    public void Dispose()
    {
        stream.Dispose();
        buffer.Dispose();
    }

    public Utf8JsonReader CreateReader(JsonReaderOptions options)
    {
        if (state != StateMachineState.Initialized)
        {
            throw new InvalidOperationException("The reader was already created.");
        }

        bool hasMore = buffer.FillCurrentSegment(stream);
        if (!hasMore)
        {
            // We couldn't fill the entire buffer, so we must have reached
            // the end of the stream and have it buffered.
            state = StateMachineState.BufferedToEnd;
        }
        else
        {
            state = StateMachineState.Reading;
        }
        JsonReaderState readerState = new(options);
        return new(buffer.GetSequence(),
                   isFinalBlock: !hasMore,
                   readerState);
    }

    public bool Read(ref Utf8JsonReader reader)
    {
        switch (state)
        {
            case StateMachineState.Initialized:
                throw new InvalidOperationException(
                    "Cannot read in Initialized state. Call CreateReader(...) first.");

            case StateMachineState.Reading:
            case StateMachineState.BufferedToEnd:
                return ReadInternal(ref reader);

            case StateMachineState.BufferMore:
                return BufferMoreFromStream(ref reader);

            case StateMachineState.Finished:
            default:
                return false;
        }
    }

    private bool ReadInternal(ref Utf8JsonReader reader)
    {
        Debug.Assert(state is StateMachineState.Reading or StateMachineState.BufferedToEnd);

        bool result = reader.Read();
        if (!result && !reader.IsFinalBlock)
        {
            Debug.Assert(state != StateMachineState.BufferedToEnd);
            // Let's read more from the stream and try again.
            state = StateMachineState.BufferMore;
            return Read(ref reader);
        }
        else if (!result) // && reader.IsFinalBlock
        {
            Debug.Assert(state == StateMachineState.BufferedToEnd);
            // We have read through all data from the stream and found that
            // there are no more JSON tokens. So we're finished here.
            state = StateMachineState.Finished;
        }
        return result;
    }

    private bool BufferMoreFromStream(ref Utf8JsonReader reader)
    {
        Debug.Assert(state == StateMachineState.BufferMore);

        // Update the current buffer to "hide" previously consumed bytes.
        buffer.Consume(reader.BytesConsumed);

        // Append a new segment to the buffer and fill it with data from the stream.
        bool hasMore = buffer.AppendAndFill(stream);
        if (!hasMore)
        {
            // We couldn't fill the entire buffer, so we must have reached the
            // end of the stream.
            state = StateMachineState.BufferedToEnd;
        }
        else
        {
            // We're going back to normal reading of data buffered from the
            // stream, assuming that at some point we might need to fetch/buffer
            // more data from the stream.
            state = StateMachineState.Reading;
        }
        reader = new(buffer.GetSequence(),
                     isFinalBlock: !hasMore,
                     reader.CurrentState);
        return Read(ref reader);
    }

    public void Skip(ref Utf8JsonReader reader)
    {
        if (reader.TokenType == JsonTokenType.PropertyName && !Read(ref reader))
        {
            return;
        }

        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
        {
            int depth = reader.CurrentDepth;
            do
            {
                if (!Read(ref reader))
                {
                    return;
                }
            }
            while (depth < reader.CurrentDepth);
        }
    }

    private enum StateMachineState
    {
        Initialized,
        Reading,
        BufferMore,
        BufferedToEnd,
        Finished,
    }
}
