using BuyMyHouse.Domain;
using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace BuyMyHouse.Infrastructure;

public sealed class OfferPdfGenerator : IOfferPdfGenerator
{
    static OfferPdfGenerator()
    {
        
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.CheckIfAllTextGlyphsAreAvailable = false;
    }

    public Task<byte[]> GenerateAsync(MortgageApplication app, CancellationToken ct)
    {
        var bytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(40);
                page.Header().Text("BuyMyHouse - Mortgage Offer").FontSize(20).Bold();
                page.Content().PaddingVertical(10).Column(col =>
                {
                    col.Item().Text($"Applicant: {app.FullName} <{app.ApplicantEmail}>");
                    col.Item().Text($"Listing: {app.ListingId}");
                    col.Item().Text($"Annual Income: {app.AnnualIncome:C}");
                    col.Item().Text($"Down Payment: {app.DownPayment:C}");
                    var amount = Math.Min(app.AnnualIncome * 4, 1_000_000m);
                    col.Item().PaddingTop(10).Text("Provisional Offer").Bold();
                    col.Item().Text($"Max Loan Amount: {amount:C}");
                    col.Item().Text("Illustrative Rate: 5.25%");
                    col.Item().Text("Validity: 72 hours from email receipt.");
                });
                page.Footer().AlignCenter().Text("� BuyMyHouse");
            });
        }).GeneratePdf();

        return Task.FromResult(bytes);
    }
}
