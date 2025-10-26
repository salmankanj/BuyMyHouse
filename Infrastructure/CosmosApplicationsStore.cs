using BuyMyHouse.Domain;
using Microsoft.Azure.Cosmos;

namespace BuyMyHouse.Infrastructure;

public sealed class CosmosApplicationsStore : IApplicationsWriteStore
{
    private readonly Container _container;
    public CosmosApplicationsStore(CosmosClient client, string db, string container) =>
        _container = client.GetContainer(db, container);

    public Task CreateAsync(MortgageApplication app, CancellationToken ct)
    {
        var doc = new
        {
            id = app.Id,                    
            agencyId = app.AgencyId,       
            app.ListingId,
            app.ApplicantEmail,
            app.FullName,
            app.AnnualIncome,
            app.DownPayment,
            app.SubmittedUtc,
            app.Status
        };

        return _container.CreateItemAsync(doc, new PartitionKey(app.AgencyId), cancellationToken: ct);
    }

    public async Task<IReadOnlyList<MortgageApplication>> GetPendingAsync(DateTime olderThanUtc, CancellationToken ct)
    {
        var q = new QueryDefinition("SELECT * FROM c WHERE c.Status = @s")
            .WithParameter("@s", "Submitted");

        var it = _container.GetItemQueryIterator<MortgageApplication>(q);
        var list = new List<MortgageApplication>();
        while (it.HasMoreResults) list.AddRange(await it.ReadNextAsync(ct));
        return list;
    }

    public Task UpdateStatusAsync(string id, string agencyId, string newStatus, CancellationToken ct) =>
        _container.PatchItemAsync<MortgageApplication>(
            id,
            new PartitionKey(agencyId),
            new[] { PatchOperation.Replace("/Status", newStatus) },
            cancellationToken: ct
        );

    public async Task<MortgageApplication?> GetAsync(string id, string agencyId, CancellationToken ct)
    {
        try
        {
            var resp = await _container.ReadItemAsync<MortgageApplication>(id, new PartitionKey(agencyId), cancellationToken: ct);
            return resp.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }
}
