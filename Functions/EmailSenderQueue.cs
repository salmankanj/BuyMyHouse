using System.Text;
using System.Text.Json;
using BuyMyHouse.Domain;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

public sealed class EmailSenderQueue 
{
    private readonly IOffersBlobStore _blobs;
    private readonly IEmailSender _email;
    private readonly TimeSpan _ttl;

    public EmailSenderQueue(IOffersBlobStore blobs, IEmailSender email, IConfiguration cfg)
    { _blobs = blobs; _email = email; _ttl = TimeSpan.FromHours(int.TryParse(cfg["Application:OfferValidityHours"], out var h) ? h : 72); }

    [Function("EmailSenderQueue")]
    public async Task Run([QueueTrigger("%Messaging:QueueName%", Connection = "AzureWebJobsStorage")] string base64, FunctionContext ctx)
    {
        var log = ctx.GetLogger("EmailSenderQueue");
        var json = Encoding.UTF8.GetString(Convert.FromBase64String(base64));
        var req = JsonSerializer.Deserialize<EmailRequest>(json)!;
        var url = await _blobs.GetTimeLimitedLinkAsync(req.OfferBlobName, _ttl, default);
        await _email.SendOfferAsync(req.ToEmail, url, default);
        log.LogInformation("DEV email sent to {email} for {id}", req.ToEmail, req.ApplicationId);
    }
}
