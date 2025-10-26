using BuyMyHouse.Domain;
using BuyMyHouse.Infrastructure;
using Microsoft.Azure.Cosmos;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Azure.Messaging.ServiceBus; 
using Microsoft.Extensions.Configuration;

var builder = WebApplication.CreateBuilder(args);
var storageCs = builder.Configuration.GetConnectionString("Storage") ?? "UseDevelopmentStorage=true";
builder.Services.AddSingleton(new BlobServiceClient(storageCs));
builder.Services.AddSingleton<IOffersBlobStore, OffersBlobStore>();

var cfg = builder.Configuration;

var useEmu = bool.TryParse(cfg["Cosmos:Emulator"], out var b) && b;
CosmosClientOptions? cosmosOpts = null;
if (useEmu)
{
    cosmosOpts = new CosmosClientOptions
    {
        ConnectionMode = ConnectionMode.Gateway,
        HttpClientFactory = () => new HttpClient(
            new HttpClientHandler
            {
                // LOCAL DEV ONLY: accept emulator self-signed cert
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            })
    };
}
builder.Services.AddHostedService(sp =>
    new BuyMyHouse.Api.CosmosBootstrapper(
        sp.GetRequiredService<CosmosClient>(),
        cfg["Cosmos:Database"]!,
        cfg["Cosmos:Container"]!));

builder.Services.AddSingleton(sp =>
    new CosmosClient(cfg["Cosmos:Endpoint"], cfg["Cosmos:Key"], cosmosOpts));

// Auto-create DB + container if missing
builder.Services.AddHostedService(sp => new CosmosBootstrapper(
    sp.GetRequiredService<CosmosClient>(),
    cfg["Cosmos:Database"]!, cfg["Cosmos:Container"]!));

builder.Services.AddSingleton<IApplicationsWriteStore>(sp =>
    new CosmosApplicationsStore(sp.GetRequiredService<CosmosClient>(), cfg["Cosmos:Database"]!, cfg["Cosmos:Container"]!));

// ---------- SQL read model ----------
builder.Services.AddSingleton<IListingsReadStore>(sp =>
    new ListingsReadStore(cfg.GetConnectionString("Sql")!));
builder.Services.AddSingleton<IApplicationStatusReadModel>(sp =>
    new ApplicationStatusReadModel(cfg.GetConnectionString("Sql")!));

// ---------- Storage (blobs + queues) ----------
builder.Services.AddSingleton(sp => new BlobServiceClient(cfg.GetConnectionString("Storage")));
builder.Services.AddSingleton<IOffersBlobStore>(sp =>
    new OffersBlobStore(new BlobServiceClient(storageCs), builder.Configuration));

// Messaging: Storage Queue for Docker/local
builder.Services.AddSingleton(sp => new QueueServiceClient(cfg.GetConnectionString("Storage")));
builder.Services.AddSingleton<IMessageBus>(sp =>
    new StorageQueueMessageBus(sp.GetRequiredService<QueueServiceClient>(), cfg["Messaging:QueueName"] ?? "emails"));

// ---------- Minimal API ----------
var app = builder.Build();

app.MapGet("/listings", async (IListingsReadStore store, string? city, int? minPrice, int? maxPrice, int? bedrooms, CancellationToken ct) =>
{
    var items = await store.SearchAsync(city, minPrice, maxPrice, bedrooms, ct);
    return Results.Ok(items);
});

app.MapPost("/applications", async (IApplicationsWriteStore write, IApplicationStatusReadModel readModel, MortgageApplicationInput input, CancellationToken ct) =>
{
    var id = Guid.NewGuid();
    var now = DateTime.UtcNow;
    var doc = new MortgageApplication(id.ToString(), input.AgencyId, input.ListingId, input.ApplicantEmail, input.FullName, input.AnnualIncome, input.DownPayment, now, "Submitted");
    await write.CreateAsync(doc, ct);
    await readModel.UpsertAsync(new ApplicationStatusDto(id, doc.ApplicantEmail, doc.ListingId, "Processing", null, now), ct);
    return Results.Created($"/applications/{id}/status", new { id });
});

app.MapGet("/applications/{id:guid}/status", async (Guid id, IApplicationStatusReadModel readModel, CancellationToken ct) =>
{
    var s = await readModel.GetAsync(id, ct);
    return s is null ? Results.NotFound() : Results.Ok(s);
});

app.Run();

public record MortgageApplicationInput(string AgencyId, Guid ListingId, string ApplicantEmail, string FullName, decimal AnnualIncome, decimal DownPayment);

// Helper to create Cosmos resources if missing
sealed class CosmosBootstrapper : IHostedService
{
    private readonly CosmosClient _client; private readonly string _db; private readonly string _container;
    public CosmosBootstrapper(CosmosClient c, string db, string container) { _client = c; _db = db; _container = container; }
    public async Task StartAsync(CancellationToken ct)
    {
        var db = await _client.CreateDatabaseIfNotExistsAsync(_db, cancellationToken: ct);
        await db.Database.CreateContainerIfNotExistsAsync(_container, "/agencyId", cancellationToken: ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
