using MassTransit;

namespace RoutingKeyRepro;

public record TestMessage
{
    public string Text { get; init; } = "";
}

public class TestMessageConsumer : IConsumer<TestMessage>
{
    public Task Consume(ConsumeContext<TestMessage> context)
    {
        // Try to get the routing key from the RabbitMQ context
        string routingKey = "unknown";
        if (context.ReceiveContext.TryGetPayload(out RabbitMqBasicConsumeContext? rabbitMqContext))
        {
            routingKey = rabbitMqContext.RoutingKey ?? "";
        }

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] === MESSAGE RECEIVED ===");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Text: {context.Message.Text}");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Routing Key: '{routingKey}'");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Expected: 'test-routing-key'");
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Match: {(routingKey == "test-routing-key" ? "YES ✓" : "NO ✗ - BUG!")}\n");

        return Task.CompletedTask;
    }
}