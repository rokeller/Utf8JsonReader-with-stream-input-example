using System.Text.Json;

namespace JsonStreamReadingExample;

internal static class Producer
{
    public async static Task ProduceAsync(Stream destination, CancellationToken cancellationToken)
    {
        using (destination)
        {
            JsonWriterOptions options = new()
            {
                Indented = false,
                SkipValidation = false,

            };
            using Utf8JsonWriter writer = new(destination, options);

            writer.WriteStartArray();
            int start = Convert.ToInt32(Random.Shared.NextInt64(Int32.MinValue, Int32.MaxValue));
            int n = start;
            while (!cancellationToken.IsCancellationRequested)
            {
                writer.WriteNumberValue(n);
                n++;
                if (n % 1000 == 0)
                {
                    await Task.Yield();
                }
                if (n - start >= ProducerConsumerConsts.ItemCount)
                {
                    break;
                }
            }
            writer.WriteEndArray();
            await writer.FlushAsync(cancellationToken);
            Console.WriteLine("Producer finished, last value = {0}", n - 1);
        }
    }
}
