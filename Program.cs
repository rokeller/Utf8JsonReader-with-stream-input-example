using System.IO.Pipelines;
using JsonStreamReadingExample;

Pipe pipe = new();
using CancellationTokenSource cts = new();

Console.CancelKeyPress += (sender, args) =>
{
    cts.Cancel();
};

Task producer = Producer.ProduceAsync(pipe.Writer.AsStream(), cts.Token);
Task consumer = Consumer.ConsumeAsync(pipe.Reader.AsStream(), default);

try
{
    await Task.WhenAny(producer, Task.Delay(TimeSpan.FromMinutes(5), cts.Token));
}
catch (Exception ex)
{
    await Console.Error.WriteLineAsync($"Error: {ex.Message}");
    cts.Cancel();
}

try
{
    await producer;
    await consumer;
}
catch (Exception ex)
{
    await Console.Error.WriteLineAsync($"Error: {ex.Message}");
}
