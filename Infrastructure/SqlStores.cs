using BuyMyHouse.Domain;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BuyMyHouse.Infrastructure;

public sealed class ListingsReadStore : IListingsReadStore
{
    private readonly string _cs;
    public ListingsReadStore(string connectionString) => _cs = connectionString;

    public async Task<IReadOnlyList<ListingDto>> SearchAsync(string? city, int? minPrice, int? maxPrice, int? bedrooms, CancellationToken ct)
    {
        using var conn = new SqlConnection(_cs);
        var sql = """
            SELECT ListingId, AddressLine1, City, Price, Bedrooms, Bathrooms, ImageBlobName
            FROM dbo.Listings
            WHERE IsActive = 1
              AND (@city IS NULL OR City = @city)
              AND (@min IS NULL OR Price >= @min)
              AND (@max IS NULL OR Price <= @max)
              AND (@bed IS NULL OR Bedrooms >= @bed)
            """;
        var rows = await conn.QueryAsync<ListingDto>(new CommandDefinition(sql, new { city, min = minPrice, max = maxPrice, bed = bedrooms }, cancellationToken: ct));
        return rows.ToList();
    }
}

public sealed class ApplicationStatusReadModel : IApplicationStatusReadModel
{
    private readonly string _cs;
    public ApplicationStatusReadModel(string connectionString) => _cs = connectionString;

    public async Task<ApplicationStatusDto?> GetAsync(Guid id, CancellationToken ct)
    {
        using var conn = new SqlConnection(_cs);
        var sql = """
            SELECT ApplicationId, ApplicantEmail, ListingId, Status, OfferBlobName, LastUpdatedUtc
            FROM dbo.ApplicationStatus WHERE ApplicationId=@id
            """;
        return await conn.QuerySingleOrDefaultAsync<ApplicationStatusDto>(new CommandDefinition(sql, new { id }, cancellationToken: ct));
    }

    public async Task UpsertAsync(ApplicationStatusDto s, CancellationToken ct)
    {
        using var conn = new SqlConnection(_cs);
        var sql = """
            MERGE dbo.ApplicationStatus AS T
            USING (SELECT @ApplicationId AS ApplicationId) AS S
            ON (T.ApplicationId = S.ApplicationId)
            WHEN MATCHED THEN UPDATE SET ApplicantEmail=@ApplicantEmail, ListingId=@ListingId, Status=@Status, OfferBlobName=@OfferBlobName, LastUpdatedUtc=@LastUpdatedUtc
            WHEN NOT MATCHED THEN INSERT (ApplicationId, ApplicantEmail, ListingId, Status, OfferBlobName, LastUpdatedUtc)
            VALUES (@ApplicationId, @ApplicantEmail, @ListingId, @Status, @OfferBlobName, @LastUpdatedUtc);
            """;
        await conn.ExecuteAsync(new CommandDefinition(sql, s, cancellationToken: ct));
    }
}
