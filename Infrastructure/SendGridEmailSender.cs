using BuyMyHouse.Domain;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace BuyMyHouse.Infrastructure;

public sealed class SendGridEmailSender : IEmailSender // FOR CLOUD RUN
{
    private readonly string _apiKey, _fromEmail, _fromName;
    public SendGridEmailSender(string apiKey, string fromEmail, string fromName)
    { _apiKey = apiKey; _fromEmail = fromEmail; _fromName = fromName; }

    public async Task SendOfferAsync(string to, Uri offerUrl, CancellationToken ct)
    {
        var client = new SendGridClient(_apiKey);
        var msg = new SendGridMessage
        {
            From = new EmailAddress(_fromEmail, _fromName),
            Subject = "Your Mortgage Offer",
            HtmlContent = $"Your offer is ready. Link (expires soon): <a href=\"{offerUrl}\">{offerUrl}</a>"
        };
        msg.AddTo(to);
        await client.SendEmailAsync(msg, ct);
    }
}
