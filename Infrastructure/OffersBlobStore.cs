using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using BuyMyHouse.Domain;
using Microsoft.Extensions.Configuration;

namespace BuyMyHouse.Infrastructure;

public sealed class OffersBlobStore : IOffersBlobStore
{
    private readonly BlobContainerClient _container;
    private readonly string _publicHostOverride; 

    public OffersBlobStore(BlobServiceClient svc, IConfiguration cfg)
    {
        var containerName = cfg["Storage:DocumentsContainer"] ?? "documents";
        _container = svc.GetBlobContainerClient(containerName);
        _publicHostOverride = cfg["Storage:PublicBlobHost"] ?? string.Empty;
    }

    public async Task<string> SaveOfferAsync(Guid appId, byte[] pdf, CancellationToken ct)
    {
        await _container.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);

        var blobName = $"offers/{appId}.pdf";
        var blob = _container.GetBlobClient(blobName);

        using var ms = new MemoryStream(pdf);
        await blob.UploadAsync(ms, overwrite: true, cancellationToken: ct);

        return blobName;
    }

    public Task<Uri> GetTimeLimitedLinkAsync(string blobName, TimeSpan ttl, CancellationToken ct)
    {
        var blob = _container.GetBlobClient(blobName);

        var builder = new BlobSasBuilder
        {
            BlobContainerName = _container.Name,
            BlobName = blobName,
            Resource = "b",
            StartsOn = DateTimeOffset.UtcNow.AddMinutes(-5),        // tolerate clock skew
            ExpiresOn = DateTimeOffset.UtcNow.Add(ttl),
            Protocol = SasProtocol.HttpsAndHttp,
        };
        builder.SetPermissions(BlobSasPermissions.Read);

        var sasUri = blob.GenerateSasUri(builder);

        var ub = new UriBuilder(sasUri);
        if (!string.IsNullOrWhiteSpace(_publicHostOverride))
        {
            ub.Host = _publicHostOverride;
            ub.Scheme = "http";
            if (ub.Port <= 0) ub.Port = 10000;
        }
        else if (ub.Host.Equals("azurite", StringComparison.OrdinalIgnoreCase) ||
                 ub.Host.Equals("azurite-blob", StringComparison.OrdinalIgnoreCase))
        {
            ub.Host = "localhost";
            ub.Scheme = "http";
            if (ub.Port <= 0) ub.Port = 10000;
        }

        return Task.FromResult(ub.Uri);
    }
}
