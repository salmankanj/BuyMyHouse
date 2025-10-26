namespace BuyMyHouse.Domain;

public interface IListingsReadStore
{
    Task<IReadOnlyList<ListingDto>> SearchAsync(string? city, int? minPrice, int? maxPrice, int? bedrooms, CancellationToken ct);
}

public interface IApplicationStatusReadModel
{
    Task<ApplicationStatusDto?> GetAsync(Guid id, CancellationToken ct);
    Task UpsertAsync(ApplicationStatusDto status, CancellationToken ct);
}

public interface IApplicationsWriteStore
{
    Task CreateAsync(MortgageApplication app, CancellationToken ct);
    Task<IReadOnlyList<MortgageApplication>> GetPendingAsync(DateTime olderThanUtc, CancellationToken ct);
    Task UpdateStatusAsync(string id, string agencyId, string newStatus, CancellationToken ct);
    Task<MortgageApplication?> GetAsync(string id, string agencyId, CancellationToken ct);
}

public interface IOfferPdfGenerator
{
    Task<byte[]> GenerateAsync(MortgageApplication app, CancellationToken ct);
}

public interface IOffersBlobStore
{
    Task<string> SaveOfferAsync(Guid applicationId, byte[] pdf, CancellationToken ct);
    Task<Uri> GetTimeLimitedLinkAsync(string blobName, TimeSpan ttl, CancellationToken ct);
}

public record EmailRequest(string ToEmail, Guid ApplicationId, string OfferBlobName);

public interface IMessageBus
{
    Task PublishEmailRequestAsync(EmailRequest msg, CancellationToken ct);
}

public interface IEmailSender
{
    Task SendOfferAsync(string to, Uri offerUrl, CancellationToken ct);
}
