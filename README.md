# MassTransit Hangfire Routing Key Bug Repro

Minimal reproduction for: Hangfire scheduled messages lose their routing key when delivered.

## The Bug

When scheduling messages via Hangfire to RabbitMQ topic exchanges with routing keys configured via `UseRoutingKeyFormatter`, the routing key is lost when the Hangfire job fires.

## Possible Root Cause

In `HangfireScheduledMessageData.cs` (lines 68-73), transport properties are captured from the **ScheduleMessage command's** receive context, not the original message being scheduled:

```csharp
if (context.ReceiveContext.TryGetPayload<TransportReceiveContext>(out var transportReceiveContext))
{
    IDictionary<string, object>? properties = transportReceiveContext.GetTransportProperties();
    // This captures the ScheduleMessage's routing key, NOT the original message's routing key
}
```

The `context` is `ConsumeContext<ScheduleMessage>` - the context of consuming the scheduling command, not the original message.

## Prerequisites

- Docker
- .NET 8+

## Run the Repro

```bash
# Start SQL Server (port 1434) and RabbitMQ
docker compose up -d

# Run the app (auto-creates database)
cd RoutingKeyRepro
dotnet run
```

## Verify in Database

Inspect the Hangfire Job table to see what TransportProperties were captured:

```sql
SELECT Id, Arguments FROM [HangfireRepro].[Hangfire].[Job]
```

The `Arguments` JSON contains `TransportProperties`, but it is null

## Related Discussion

https://github.com/MassTransit/MassTransit/discussions/6194
