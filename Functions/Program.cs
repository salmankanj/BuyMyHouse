using System;
using System.Net.Http; 
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Configuration;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.Azure.Cosmos;
using BuyMyHouse.Domain;
using BuyMyHouse.Infrastructure;

var host = new HostBuilder()
    .ConfigureAppConfiguration((context, config) =>
    {
        var env = Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") ?? "Production";
        config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
              .AddJsonFile($"appsettings.{env}.json", optional: true, reloadOnChange: true)
              .AddEnvironmentVariables();
    })
    .ConfigureFunctionsWorkerDefaults()
    .ConfigureServices((context, services) =>
    {
        var cfg = context.Configuration;

        var storageCs = cfg.GetConnectionString("Storage") ?? "UseDevelopmentStorage=true";
        services.AddSingleton(new BlobServiceClient(storageCs));
        services.AddSingleton(new QueueServiceClient(storageCs));

        services.AddSingleton<IOffersBlobStore, OffersBlobStore>();

        var cosmosEndpoint = cfg["Cosmos:Endpoint"] ?? "https://cosmos:8081";
        var cosmosKey = cfg["Cosmos:Key"] ??
            "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8dUT8Qp+X2vCw=="; // emulator default key

        services.AddSingleton(sp =>
        {
            var handler = new HttpClientHandler
            {
                // LOCAL DEV ONLY: accept emulator certificate
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            return new CosmosClient(
                cosmosEndpoint,
                cosmosKey,
                new CosmosClientOptions
                {
                    ConnectionMode = ConnectionMode.Gateway,
                    HttpClientFactory = () => new HttpClient(handler, disposeHandler: false)
                });
        });

        services.AddSingleton<IApplicationsWriteStore>(sp =>
            new CosmosApplicationsStore(
                sp.GetRequiredService<CosmosClient>(),
                "mortgage",       // database
                "applications"    // container
            ));

        var sqlCs = cfg.GetConnectionString("Sql")
                   ?? "Server=sql;Database=BuyMyHouse;User Id=sa;Password=Your_strong_Password123;TrustServerCertificate=true;";

        services.AddSingleton<IApplicationStatusReadModel>(sp => new ApplicationStatusReadModel(sqlCs));
        services.AddSingleton<IOfferPdfGenerator, OfferPdfGenerator>();
        services.AddSingleton<IEmailSender, DevEmailSender>();
        services.AddSingleton<IMessageBus>(sp =>
            new StorageQueueMessageBus(
                sp.GetRequiredService<QueueServiceClient>(),
                cfg["Messaging:QueueName"] ?? "emails"));
    })
    .Build();

host.Run();
