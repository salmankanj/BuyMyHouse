using System.Text.Json;
using BuyMyHouse.Domain;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

public sealed class EmailSenderServiceBus 
{
    private readonly IOffersBlobStore _blobs;
    private readonly IEmailSender _email;
    private readonly TimeSpan _ttl;

    public EmailSenderServiceBus(IOffersBlobStore blobs, IEmailSender email, IConfiguration cfg)
    { _blobs = blobs; _email = email; _ttl = TimeSpan.FromHours(int.TryParse(cfg["Application:OfferValidityHours"], out var h) ? h : 72); }

    [Function("EmailSender")]
    public async Task Run([ServiceBusTrigger("%ServiceBus:EmailQueue%", Connection = "ServiceBus")] string message, FunctionContext ctx)
    {
        var log = ctx.GetLogger("EmailSender");
        var req = JsonSerializer.Deserialize<EmailRequest>(message)!;
        var url = await _blobs.GetTimeLimitedLinkAsync(req.OfferBlobName, _ttl, default);
        await _email.SendOfferAsync(req.ToEmail, url, default);
        log.LogInformation("Cloud email sent to {email} for {id}", req.ToEmail, req.ApplicationId);
    }
}
