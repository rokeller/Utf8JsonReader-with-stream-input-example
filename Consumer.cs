using System.Text.Json;

namespace JsonStreamReadingExample;

internal static class Consumer
{
    public static Task ConsumeAsync(Stream source, CancellationToken cancellationToken)
    {
        return Task.Run(() =>
        {
            try
            {
                Consume(source);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error in consumer: {ex}");
            }
        }, cancellationToken);
    }

    private static void Consume(Stream source)
    {
        using JsonStreamProvider streamProvider = new(source);
        JsonReaderOptions options = new()
        {
            AllowMultipleValues = false,
            AllowTrailingCommas = false,
            CommentHandling = JsonCommentHandling.Skip,
        };
        Utf8JsonReader reader = streamProvider.CreateReader(options);
        if (!streamProvider.Read(ref reader))
        {
            Console.Error.WriteLine("Error(root): StartArray expected, got nothing.");
        }

        if (reader.TokenType != JsonTokenType.StartArray)
        {
            Console.Error.WriteLine($"Error(root): StartArray expected, got {reader.TokenType}.");
        }

        ConsumeIntegers(streamProvider, ref reader);

        if (reader.TokenType != JsonTokenType.EndArray)
        {
            Console.Error.WriteLine($"Error(root): EndArray expected, got {reader.TokenType}.");
        }
    }

    private static void ConsumeIntegers(JsonStreamProvider streamProvider, ref Utf8JsonReader reader)
    {
        long count = 0;
        int? last = null;
        while (streamProvider.Read(ref reader) && reader.TokenType != JsonTokenType.EndArray)
        {
            switch (reader.TokenType)
            {
                case JsonTokenType.Number:
                    {
                        int cur = reader.GetInt32();
                        if (last.HasValue && last.Value != cur - 1)
                        {
                            throw new InvalidOperationException($"Expected {last.Value + 1}, got {cur}");
                        }
                        last = cur;

                        if (count >= ProducerConsumerConsts.ItemCount - 1)
                        {
                            Console.WriteLine("Read value {0}", cur);
                        }
                    }
                    count++;
                    break;

                default:
                    Console.Error.WriteLine($"Error(array): Expected number, got {reader.TokenType}.");
                    break;
            }
        }
        Console.WriteLine("Finished reading the array. Read {0:N0} value(s).", count);
    }
}
