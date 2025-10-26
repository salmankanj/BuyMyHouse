using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using BuyMyHouse.Domain;

public sealed class OfferGenerator 
{
    private readonly IApplicationsWriteStore _apps;
    private readonly IOfferPdfGenerator _pdf;
    private readonly IOffersBlobStore _blobs;
    private readonly IApplicationStatusReadModel _readModel;
    private readonly IMessageBus _bus;

    public OfferGenerator(IApplicationsWriteStore apps, IOfferPdfGenerator pdf, IOffersBlobStore blobs, IApplicationStatusReadModel readModel, IMessageBus bus)
    { _apps = apps; _pdf = pdf; _blobs = blobs; _readModel = readModel; _bus = bus; }

    [Function("OfferGenerator")]
    public async Task Run([TimerTrigger("%Timer:OfferCron%")] TimerInfo timer, FunctionContext ctx)
    {
        var log = ctx.GetLogger("OfferGenerator");
        var pending = await _apps.GetPendingAsync(DateTime.UtcNow, default);
        foreach (var app in pending)
        {
            var pdf = await _pdf.GenerateAsync(app, default);
            var blobName = await _blobs.SaveOfferAsync(Guid.Parse(app.Id), pdf, default);

            await _apps.UpdateStatusAsync(app.Id, app.AgencyId, "OfferReady", default);
            await _readModel.UpsertAsync(new ApplicationStatusDto(Guid.Parse(app.Id), app.ApplicantEmail, app.ListingId, "OfferReady", blobName, DateTime.UtcNow), default);
            await _bus.PublishEmailRequestAsync(new EmailRequest(app.ApplicantEmail, Guid.Parse(app.Id), blobName), default);

            log.LogInformation("Offer generated & email queued for {id}", app.Id);
        }
    }
}
