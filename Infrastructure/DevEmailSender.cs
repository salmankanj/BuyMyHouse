using BuyMyHouse.Domain;

namespace BuyMyHouse.Infrastructure;

public sealed class DevEmailSender : IEmailSender 
{
    public Task SendOfferAsync(string to, Uri offerUrl, CancellationToken ct)
    {
        Console.WriteLine($"[DEV EMAIL]\nTo: {to}\nLink: {offerUrl}\n(Expires soon)");
        return Task.CompletedTask;
    }
}
