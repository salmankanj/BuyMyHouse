using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Hosting;

namespace BuyMyHouse.Api;

sealed class CosmosBootstrapper : IHostedService
{
    private readonly CosmosClient _client;
    private readonly string _db;
    private readonly string _container;

    public CosmosBootstrapper(CosmosClient client, string databaseName, string containerName)
    {
        _client = client;
        _db = databaseName;
        _container = containerName;
    }

    public async Task StartAsync(CancellationToken ct)
    {
        const int maxAttempts = 30;               // ~2.5 minutes
        var delay = TimeSpan.FromSeconds(5);

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                Console.WriteLine($"[CosmosBootstrapper(API)] Attempt {attempt}/{maxAttempts}…");
                var db = await _client.CreateDatabaseIfNotExistsAsync(_db, cancellationToken: ct);
                await db.Database.CreateContainerIfNotExistsAsync(_container, "/agencyId", cancellationToken: ct);
                Console.WriteLine("[CosmosBootstrapper(API)] Database & container ensured.");
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && !ct.IsCancellationRequested)
            {
                Console.WriteLine($"[CosmosBootstrapper(API)] Attempt {attempt} failed: {ex.Message}");
                await Task.Delay(delay, ct);
            }
        }

        // Final throw if still failing
        var finalDb = await _client.CreateDatabaseIfNotExistsAsync(_db, cancellationToken: ct);
        await finalDb.Database.CreateContainerIfNotExistsAsync(_container, "/agencyId", cancellationToken: ct);
    }

    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
