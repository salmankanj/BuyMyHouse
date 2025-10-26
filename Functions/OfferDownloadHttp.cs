using System.Net;
using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using BuyMyHouse.Domain;

public sealed class OfferDownloadHttp
{
    private readonly IApplicationStatusReadModel _readModel;
    private readonly BlobServiceClient _blobSvc;
    private readonly string _containerName;

    public OfferDownloadHttp(IApplicationStatusReadModel readModel, BlobServiceClient blobSvc, IConfiguration cfg)
    {
        _readModel = readModel;
        _blobSvc = blobSvc;
        _containerName = cfg["Storage:DocumentsContainer"] ?? "documents";
    }

    [Function("OfferDownloadHttp")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "offer/download")] HttpRequestData req,
        FunctionContext ctx)
    {
        var log = ctx.GetLogger("OfferDownloadHttp");
        var qs = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
        var idRaw = qs["id"];
        var agencyId = qs["agencyId"];

        if (!Guid.TryParse(idRaw, out var appId) || string.IsNullOrWhiteSpace(agencyId))
        {
            var bad = req.CreateResponse(HttpStatusCode.BadRequest);
            await bad.WriteStringAsync("Provide id (GUID) and agencyId as query params.");
            return bad;
        }

        var status = await _readModel.GetAsync(appId, default);
        if (status is null)
        {
            var nf = req.CreateResponse(HttpStatusCode.NotFound);
            await nf.WriteStringAsync("Application not found.");
            return nf;
        }
        if (!string.Equals(status.Status, "OfferReady", StringComparison.OrdinalIgnoreCase))
        {
            var cf = req.CreateResponse(HttpStatusCode.Conflict);
            await cf.WriteStringAsync($"Application is not OfferReady (current: {status.Status}).");
            return cf;
        }

        var blobName = string.IsNullOrWhiteSpace(status.OfferBlobName)
            ? $"offers/{appId}.pdf"
            : status.OfferBlobName;

        var container = _blobSvc.GetBlobContainerClient(_containerName);
        var blob = container.GetBlobClient(blobName);

        if (!await blob.ExistsAsync())
        {
            var nf = req.CreateResponse(HttpStatusCode.NotFound);
            await nf.WriteStringAsync("Offer PDF not found.");
            return nf;
        }

        var bytes = (await blob.DownloadContentAsync()).Value.Content.ToArray();

        var ok = req.CreateResponse(HttpStatusCode.OK);
        ok.Headers.Add("Content-Type", "application/pdf");
        ok.Headers.Add("Content-Disposition", $"inline; filename=\"{appId}.pdf\"");
        await ok.WriteBytesAsync(bytes);
        log.LogInformation("Served PDF for {id}", appId);
        return ok;
    }
}
