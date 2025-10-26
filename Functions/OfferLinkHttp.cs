using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using BuyMyHouse.Domain;

public sealed class OfferLinkHttp
{
    private readonly IApplicationStatusReadModel _readModel;
    private readonly IOffersBlobStore _blobs;

    public OfferLinkHttp(IApplicationStatusReadModel readModel, IOffersBlobStore blobs)
    {
        _readModel = readModel;
        _blobs = blobs;
    }

    [Function("OfferLinkHttp")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", "post", Route = "offer/link")] HttpRequestData req,
        FunctionContext ctx)
    {
        var log = ctx.GetLogger("OfferLinkHttp");
        string? id = default;
        string? agencyId = default;

        try
        {
            // Accept either GET query or POST body
            var qs = System.Web.HttpUtility.ParseQueryString(req.Url.Query);
            id = qs["id"];
            agencyId = qs["agencyId"];

            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(agencyId))
            {
                try
                {
                    var body = await JsonSerializer.DeserializeAsync<Payload>(req.Body, new JsonSerializerOptions
                    {
                        PropertyNameCaseInsensitive = true
                    });
                    id ??= body?.ApplicationId?.ToString();
                    agencyId ??= body?.AgencyId;
                }
                catch { }
            }

            if (!Guid.TryParse(id, out var appId) || string.IsNullOrWhiteSpace(agencyId))
            {
                var bad = req.CreateResponse(HttpStatusCode.BadRequest);
                await bad.WriteStringAsync("Provide id (GUID) and agencyId via query or JSON body.");
                return bad;
            }

            // Read current status from SQL read model
            var status = await _readModel.GetAsync(appId, default);
            if (status is null)
            {
                var nf = req.CreateResponse(HttpStatusCode.NotFound);
                await nf.WriteStringAsync("Application not found in read model.");
                return nf;
            }
            if (!string.Equals(status.Status, "OfferReady", StringComparison.OrdinalIgnoreCase))
            {
                var cf = req.CreateResponse(HttpStatusCode.Conflict);
                await cf.WriteStringAsync($"Application is not OfferReady (current: {status.Status}).");
                return cf;
            }

            // Determine blob name and return a fresh 72h SAS link
            var blobName = string.IsNullOrWhiteSpace(status.OfferBlobName)
                ? $"offers/{appId}.pdf"
                : status.OfferBlobName;

            var url = await _blobs.GetTimeLimitedLinkAsync(blobName, TimeSpan.FromHours(72), default);

            var ub = new UriBuilder(url);
            if (ub.Host.Equals("azurite", StringComparison.OrdinalIgnoreCase) ||
                ub.Host.Equals("azurite-blob", StringComparison.OrdinalIgnoreCase))
            {
                ub.Host = "localhost";
                ub.Scheme = "http";
                if (ub.Port <= 0) ub.Port = 10000;
            }
            var finalUrl = ub.Uri;

            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(new
            {
                applicationId = appId,
                blobName,
                url = finalUrl.ToString()
            });
            log.LogInformation("Provided SAS link for {id}", appId);
            return ok;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "OfferLinkHttp failed.");
            var resp = req.CreateResponse(HttpStatusCode.InternalServerError);
            await resp.WriteStringAsync(ex.ToString());
            return resp;
        }
    }

    private sealed record Payload(Guid? ApplicationId, string? AgencyId);
}
