using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Azure.Storage.Blobs;
using Azure.Storage.Queues;
using Microsoft.Azure.Cosmos;
using BuyMyHouse.Domain;   

public sealed class DebugDepsHttp
{
    [Function("DebugDepsHttp")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "debug/deps")] HttpRequestData req,
        FunctionContext ctx)
    {
        var log = ctx.GetLogger("DebugDepsHttp");
        var sp = ctx.InstanceServices;

        var result = new Dictionary<string, object?>();

        object? TryGet<T>(string name)
        {
            try { var s = sp.GetService(typeof(T)); result[name] = s is not null ? "ok" : "missing"; return s; }
            catch (Exception ex) { result[name] = ex.ToString(); return null; }
        }

        var cfg = (IConfiguration?)TryGet<IConfiguration>("IConfiguration");
        var blob = (BlobServiceClient?)TryGet<BlobServiceClient>("BlobServiceClient");
        var que = (QueueServiceClient?)TryGet<QueueServiceClient>("QueueServiceClient");
        var cos = (CosmosClient?)TryGet<CosmosClient>("CosmosClient");
        var pdf = (IOfferPdfGenerator?)TryGet<IOfferPdfGenerator>("IOfferPdfGenerator");
        var store = (IOffersBlobStore?)TryGet<IOffersBlobStore>("IOffersBlobStore");
        var apps = (IApplicationsWriteStore?)TryGet<IApplicationsWriteStore>("IApplicationsWriteStore");
        var read = (IApplicationStatusReadModel?)TryGet<IApplicationStatusReadModel>("IApplicationStatusReadModel");
        var bus = (IMessageBus?)TryGet<IMessageBus>("IMessageBus");
        var mail = (IEmailSender?)TryGet<IEmailSender>("IEmailSender");

        var contName = cfg?["Storage:DocumentsContainer"] ?? "documents";
        var queueName = cfg?["Messaging:QueueName"] ?? "emails";
        var storageCs = cfg?["ConnectionStrings:Storage"];
        var sqlCs = cfg?["ConnectionStrings:Sql"];
        var cosmosEp = cfg?["Cosmos:Endpoint"];

        result["config"] = new
        {
            storage = storageCs is null ? "missing" : "present",
            sql = sqlCs is null ? "missing" : "present",
            documentsContainer = contName,
            queueName,
            cosmosEndpoint = cosmosEp ?? "(none)"
        };

        // 1) Blob write + SAS
        try
        {
            if (blob is not null && store is not null)
            {
                var container = blob.GetBlobContainerClient(contName);
                await container.CreateIfNotExistsAsync();
                var healthName = $"healthchecks/{Guid.NewGuid():N}.txt";
                await container.GetBlobClient(healthName).UploadAsync(BinaryData.FromString("ok"), overwrite: true);
                var sas = await store.GetTimeLimitedLinkAsync(healthName, TimeSpan.FromMinutes(10), default);
                result["blob"] = new { write = "ok", sas = sas.ToString() };
            }
            else result["blob"] = "skipped (service missing)";
        }
        catch (Exception ex) { result["blob"] = ex.ToString(); }

        // 2) Queue peek
        try
        {
            if (que is not null)
            {
                var q = que.GetQueueClient(queueName);
                await q.CreateIfNotExistsAsync();
                var props = await q.GetPropertiesAsync();
                result["queue"] = new { approx = props.Value.ApproximateMessagesCount };
            }
            else result["queue"] = "skipped (service missing)";
        }
        catch (Exception ex) { result["queue"] = ex.ToString(); }

        // 3) Cosmos quick call (container exists?)
        try
        {
            if (cos is not null)
            {
                var db = cos.GetDatabase("mortgage");
                var col = db.GetContainer("applications");
                await col.ReadContainerAsync();
                result["cosmos"] = "ok (container exists)";
            }
            else result["cosmos"] = "skipped (client missing)";
        }
        catch (Exception ex) { result["cosmos"] = ex.ToString(); }

        // 4) SQL ping via read model (executes a query under the hood)
        try
        {
            if (read is not null)
            {
                var _ = await read.GetAsync(Guid.NewGuid(), default);
                result["sql"] = "ok (query executed)";
            }
            else result["sql"] = "skipped (read model missing)";
        }
        catch (Exception ex) { result["sql"] = ex.ToString(); }

        // 5) PDF generate (smoke test) – create a minimal domain object using your ctor signature
        try
        {
            if (pdf is not null)
            {
                // ctor: (string id, string agencyId, Guid listingId, string applicantEmail, string fullName,
                //        decimal annualIncome, decimal downPayment, DateTime createdUtc, string status)
                var app = new MortgageApplication(
                    Guid.NewGuid().ToString(),
                    "agency-001",
                    Guid.Empty,
                    "health@example.com",
                    "Health Check",
                    50000m,
                    10000m,
                    DateTime.UtcNow,
                    "Submitted"
                );

                var bytes = await pdf.GenerateAsync(app, default);
                result["pdf"] = bytes?.Length > 0 ? "ok" : "zero bytes";
            }
            else result["pdf"] = "skipped (service missing)";
        }
        catch (Exception ex) { result["pdf"] = ex.ToString(); }

        var resp = req.CreateResponse(HttpStatusCode.OK);
        await resp.WriteStringAsync(JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        return resp;
    }
}
