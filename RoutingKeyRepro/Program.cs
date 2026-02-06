using Hangfire;
using Hangfire.SqlServer;
using MassTransit;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RoutingKeyRepro;

// Ensure database exists
var connStringBuilder = new SqlConnectionStringBuilder
{
    DataSource = "localhost,1434",
    UserID = "sa",
    Password = "Repro123!",
    TrustServerCertificate = true
};

await using (var conn = new SqlConnection(connStringBuilder.ConnectionString))
{
    await conn.OpenAsync();
    await using var cmd = new SqlCommand("IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'HangfireRepro') CREATE DATABASE HangfireRepro", conn);
    await cmd.ExecuteNonQueryAsync();
    Console.WriteLine("Database ready.");
}

connStringBuilder.InitialCatalog = "HangfireRepro";
var connectionString = connStringBuilder.ConnectionString;

// Configure Hangfire with SQL Server storage
GlobalConfiguration.Configuration.UseSqlServerStorage(connectionString, new SqlServerStorageOptions
{
    PrepareSchemaIfNecessary = true
});

var builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddMassTransit(x =>
{
    x.AddConsumer<TestMessageConsumer>();
    x.AddPublishMessageScheduler();

    x.UsingRabbitMq((context, cfg) =>
    {
        cfg.Host("localhost", "/", h =>
        {
            h.Username("guest");
            h.Password("guest");
        });

        // Configure send topology: TestMessage should use "test-routing-key" as routing key
        cfg.Send<TestMessage>(s => s.UseRoutingKeyFormatter(_ => "test-routing-key"));

        // Publish to a topic exchange
        cfg.Publish<TestMessage>(p =>
        {
            p.ExchangeType = "topic";
        });

        // Configure Hangfire scheduler
        cfg.UseHangfireScheduler();

        // Consumer endpoint bound to specific routing key
        cfg.ReceiveEndpoint("test-consumer-queue", e =>
        {
            e.ConfigureConsumeTopology = false; // Don't auto-bind

            // Manually bind to the topic exchange with our routing key
            e.Bind<TestMessage>(b =>
            {
                b.ExchangeType = "topic";
                b.RoutingKey = "test-routing-key";
            });

            e.ConfigureConsumer<TestMessageConsumer>(context);
        });
    });
});

var host = builder.Build();

// Start the host
await host.StartAsync();

var scheduler = host.Services.GetRequiredService<IMessageScheduler>();

Console.WriteLine("=== MassTransit Hangfire Routing Key Repro ===\n");

// Schedule a message for 3 seconds from now
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Scheduling TestMessage for delivery in 3 seconds...");
Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Expected routing key: 'test-routing-key'\n");

await scheduler.SchedulePublish(
    DateTime.UtcNow.AddSeconds(3),
    new TestMessage { Text = "Hello from scheduled message!" });

Console.WriteLine("Waiting for message... (check RabbitMQ Management UI for routing key)");
Console.WriteLine("Press Ctrl+C to exit.\n");

await host.WaitForShutdownAsync();