using System.Text.Json.Serialization;

namespace BuyMyHouse.Domain;

public record ListingDto(
    Guid ListingId,
    string AddressLine1,
    string City,
    int Price,
    int Bedrooms,
    int Bathrooms,
    string? ImageBlobName
);

public record ApplicationStatusDto(
    Guid ApplicationId,
    string ApplicantEmail,
    Guid ListingId,
    string Status,
    string? OfferBlobName,
    DateTime LastUpdatedUtc
);

public record MortgageApplication(
    [property: JsonPropertyName("id")] string Id,   
    string AgencyId,
    Guid ListingId,
    string ApplicantEmail,
    string FullName,
    decimal AnnualIncome,
    decimal DownPayment,
    DateTime SubmittedUtc,
    string Status
)
{
    public string id => Id;               
    public string agencyId => AgencyId;   
}
