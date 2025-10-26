using System.Net;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;
using BuyMyHouse.Domain;

public sealed class OfferGeneratorHttp
{
    private readonly IApplicationsWriteStore _apps;
    private readonly IOfferPdfGenerator _pdf;
    private readonly IOffersBlobStore _blobs;
    private readonly IApplicationStatusReadModel _readModel;
    private readonly IMessageBus _bus;
    private readonly IEmailSender _email;  

    public OfferGeneratorHttp(
        IApplicationsWriteStore apps,
        IOfferPdfGenerator pdf,
        IOffersBlobStore blobs,
        IApplicationStatusReadModel readModel,
        IMessageBus bus,
        IEmailSender email)
    {
        _apps = apps; _pdf = pdf; _blobs = blobs; _readModel = readModel; _bus = bus; _email = email;
    }

    [Function("OfferGeneratorHttp")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "offer/generate")] HttpRequestData req,
        FunctionContext ctx)
    {
        var log = ctx.GetLogger("OfferGeneratorHttp");
        try
        {
            Payload? body = null;
            try
            {
                body = await JsonSerializer.DeserializeAsync<Payload>(req.Body, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Body deserialization failed; treating as empty payload.");
            }

            var processed = new List<object>();

            if (body?.ApplicationId is Guid id && !string.IsNullOrWhiteSpace(body.AgencyId))
            {
                var app = await _apps.GetAsync(id.ToString(), body.AgencyId!, default);
                if (app is null)
                {
                    var nf = req.CreateResponse(HttpStatusCode.NotFound);
                    await nf.WriteStringAsync("Application not found.");
                    return nf;
                }
                if (string.Equals(app.Status, "OfferReady", StringComparison.OrdinalIgnoreCase))
                {
                    var cf = req.CreateResponse(HttpStatusCode.Conflict);
                    await cf.WriteStringAsync("Offer already generated.");
                    return cf;
                }
                processed.Add(await ProcessOneAsync(app, log));
            }
            else
            {
                var pending = await _apps.GetPendingAsync(DateTime.UtcNow, default);
                foreach (var app in pending)
                    processed.Add(await ProcessOneAsync(app, log));
            }

            var ok = req.CreateResponse(HttpStatusCode.OK);
            await ok.WriteAsJsonAsync(new { processedCount = processed.Count, items = processed });
            return ok;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "OfferGeneratorHttp failed.");
            var resp = req.CreateResponse(HttpStatusCode.InternalServerError);
            await resp.WriteStringAsync(ex.ToString());
            return resp;
        }
    }

    private async Task<object> ProcessOneAsync(MortgageApplication app, ILogger log)
    {
        // generate PDF + save to blob
        var pdf = await _pdf.GenerateAsync(app, default);
        var blobName = await _blobs.SaveOfferAsync(Guid.Parse(app.Id), pdf, default);

        // mark ready in Cosmos + SQL
        await _apps.UpdateStatusAsync(app.Id, app.AgencyId, "OfferReady", default);
        await _readModel.UpsertAsync(
            new ApplicationStatusDto(Guid.Parse(app.Id), app.ApplicantEmail, app.ListingId, "OfferReady", blobName, DateTime.UtcNow),
            default);

        // enqueue for background processing (keeps event-driven design)
        await _bus.PublishEmailRequestAsync(new EmailRequest(app.ApplicantEmail, Guid.Parse(app.Id), blobName), default);

        var url = await _blobs.GetTimeLimitedLinkAsync(blobName, TimeSpan.FromHours(72), default);
        await _email.SendOfferAsync(app.ApplicantEmail, url, default);
        log.LogInformation("Offer generated via HTTP for {id}. Inline DEV email sent.", app.Id);

        return new
        {
            applicationId = app.Id,
            agencyId = app.AgencyId,
            status = "OfferReady",
            offerBlobName = blobName,
            previewUrl = url.ToString()   
        };
    }

    private sealed record Payload(Guid? ApplicationId, string? AgencyId, int? Limit);
}
