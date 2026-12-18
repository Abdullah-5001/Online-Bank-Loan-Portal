using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Documents;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Domain.Enums;
using LoanPortal.UnitTests.Fakes;

namespace LoanPortal.UnitTests.Application;

public class DocumentAndKiborTests
{
    [Theory]
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D }, "a.pdf", "application/pdf")]
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "a.jpg", "image/jpeg")]
    [InlineData(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, "a.png", "image/png")]
    public void Genuine_files_are_detected(byte[] header, string name, string expected)
    {
        Assert.Equal(expected, FileSignature.Detect(header, name));
    }

    [Theory]
    [InlineData(new byte[] { 0x4D, 0x5A, 0x90, 0x00 }, "cnic.pdf")]      // renamed .exe
    [InlineData(new byte[] { 0x25, 0x50, 0x44, 0x46 }, "statement.png")] // PDF bytes with a PNG name
    [InlineData(new byte[] { 0x25, 0x50 }, "short.pdf")]
    public void Spoofed_or_truncated_files_are_rejected(byte[] header, string name)
    {
        Assert.Null(FileSignature.Detect(header, name));
    }

    [Fact]
    public async Task Only_customers_upload_and_oversized_files_are_rejected()
    {
        var w = new TestWorld();
        w.CurrentUser.As(w.Officer1);
        await Assert.ThrowsAsync<ForbiddenException>(() => w.Documents.UploadAsync(new DocumentUpload(TestWorld.PdfBytes, "a.pdf", DocumentType.IdentityCard)));

        w.CurrentUser.As(w.Customer);
        var big = new byte[DocumentService.MaxFileBytes + 1];
        TestWorld.PdfBytes.CopyTo(big, 0);
        await Assert.ThrowsAsync<ValidationException>(() => w.Documents.UploadAsync(new DocumentUpload(big, "big.pdf", DocumentType.IdentityCard)));
    }

    [Fact]
    public async Task Documents_are_only_visible_to_owner_assigned_officers_and_admins()
    {
        var w = new TestWorld();
        var app = await w.SubmitAndAssignAsync();
        var docId = app.Documents.First().Id;

        w.CurrentUser.As(w.OtherCustomer);
        await Assert.ThrowsAsync<NotFoundException>(() => w.Documents.DownloadAsync(docId));
        w.CurrentUser.As(w.Officer3);
        await Assert.ThrowsAsync<NotFoundException>(() => w.Documents.DownloadAsync(docId));

        foreach (var user in new[] { w.Customer, w.Officer1, w.Admin })
        {
            w.CurrentUser.As(user);
            var file = await w.Documents.DownloadAsync(docId);
            Assert.Equal(TestWorld.PdfBytes, file.Content);
        }
    }

    [Fact]
    public async Task Publishing_requires_all_tenors_and_rejects_duplicates_and_inverted_quotes()
    {
        var w = new TestWorld();
        var tomorrow = DateOnly.FromDateTime(TestWorld.Now).AddDays(1);
        var today = DateOnly.FromDateTime(TestWorld.Now);
        var full = Enum.GetValues<KiborTenor>().Select(t => new PublishKiborRateItem(t, 10.50m, 10.75m)).ToList();

        await Assert.ThrowsAsync<ValidationException>(() => w.Kibor.PublishSheetAsync(new PublishKiborSheetRequest(tomorrow, "SBP", full), w.Admin.Id));
        await Assert.ThrowsAsync<ValidationException>(() => w.Kibor.PublishSheetAsync(new PublishKiborSheetRequest(today.AddDays(-1), "SBP", full.Take(3).ToList()), w.Admin.Id));
        await Assert.ThrowsAsync<ValidationException>(() => w.Kibor.PublishSheetAsync(new PublishKiborSheetRequest(today.AddDays(-1), "SBP",
            full.Select(r => r with { Bid = 11m, Offer = 10m }).ToList()), w.Admin.Id));
        await Assert.ThrowsAsync<ConflictException>(() => w.Kibor.PublishSheetAsync(new PublishKiborSheetRequest(today, "SBP", full), w.Admin.Id));
    }

    [Fact]
    public async Task New_kibor_sheet_reprices_new_applications_and_reports_change_in_bps()
    {
        var w = new TestWorld();
        w.Clock.Advance(TimeSpan.FromDays(1));
        var full = Enum.GetValues<KiborTenor>().Select(t => new PublishKiborRateItem(t, 10.25m, 10.50m)).ToList();
        var sheet = await w.Kibor.PublishSheetAsync(new PublishKiborSheetRequest(DateOnly.FromDateTime(w.Clock.UtcNow), "SBP", full), w.Admin.Id);

        Assert.All(sheet.Rates, r => Assert.Equal(-50m, r.ChangeBps));
        var app = await w.SubmitCarLoanAsync();
        Assert.Equal(14.00m, app.Summary.AnnualInterestRate); // 10.50 + 3.50
    }
}
