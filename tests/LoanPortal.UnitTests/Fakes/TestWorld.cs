using LoanPortal.Application.Features.Applications;
using LoanPortal.Application.Features.Auth;
using LoanPortal.Application.Features.Documents;
using LoanPortal.Application.Features.Kibor;
using LoanPortal.Application.Features.Payments;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.UnitTests.Fakes;

/// <summary>A fully wired in-memory "bank" for use-case tests.</summary>
public sealed class TestWorld
{
    public static readonly DateTime Now = new(2026, 11, 16, 9, 0, 0, DateTimeKind.Utc);

    public InMemoryDatabase Db { get; } = new();
    public FakeClock Clock { get; } = new(Now);
    public FakeCurrentUser CurrentUser { get; } = new();
    public FakePasswordHasher Hasher { get; } = new();
    public InMemoryDocumentStorage Storage { get; } = new();
    public LendingPolicy Policy { get; } = new();

    public User Admin { get; }
    public User Officer1 { get; }
    public User Officer2 { get; }
    public User Officer3 { get; }
    public User Customer { get; }
    public User OtherCustomer { get; }
    public LoanProduct CarLoan { get; }

    public TestWorld()
    {
        Admin = AddUser("Sara Admin", "35202-0000001-1", "admin@test.pk", UserRole.Administrator);
        Officer1 = AddUser("Officer One", "35202-0000002-2", "o1@test.pk", UserRole.LoanOfficer);
        Officer2 = AddUser("Officer Two", "35202-0000003-3", "o2@test.pk", UserRole.LoanOfficer);
        Officer3 = AddUser("Officer Three", "35202-0000004-4", "o3@test.pk", UserRole.LoanOfficer);
        Customer = AddUser("Ali Customer", "35202-1111111-1", "ali@test.pk", UserRole.Customer);
        OtherCustomer = AddUser("Other Customer", "35202-2222222-2", "other@test.pk", UserRole.Customer);

        foreach (var tenor in Enum.GetValues<KiborTenor>())
            Db.KiborRates.Add(new KiborRate(tenor, 10.75m, 11.00m, DateOnly.FromDateTime(Now), "Test", null));

        CarLoan = new LoanProduct("Auto Finance", "Car", LoanCategory.Car, KiborTenor.OneYear, 3.50m, 300_000m, 7_500_000m, 12, 60, 1.0m);
        Db.Products.Add(CarLoan);
    }

    public User AddUser(string name, string cnic, string email, UserRole role)
    {
        var u = new User(name, cnic, email, "+923001234567", Hasher.Hash("Passw0rd!"), role);
        Db.Users.Add(u);
        return u;
    }

    public InMemoryUnitOfWork Uow => new(Db);
    public KiborService Kibor => new(new InMemoryKiborRateRepository(Db), Uow, Clock);

    public LoanApplicationService Applications => new(new InMemoryLoanApplicationRepository(Db), new InMemoryLoanProductRepository(Db),
        new InMemoryUserRepository(Db), new InMemoryDocumentRepository(Db), Kibor, Policy, CurrentUser, Uow, Clock);

    public DocumentService Documents => new(new InMemoryDocumentRepository(Db), new InMemoryLoanApplicationRepository(Db), Storage, CurrentUser, Uow, Clock);

    public PaymentService Payments => new(new InMemoryLoanApplicationRepository(Db), new InMemoryPaymentRepository(Db), new InMemoryDocumentRepository(Db),
        new InMemoryUserRepository(Db), CurrentUser, Uow, Clock);

    public AuthService Auth => new(new InMemoryUserRepository(Db), new InMemoryRefreshTokenRepository(Db), Hasher, new FakeTokenService(Clock), Uow, Clock);

    public static readonly byte[] PdfBytes = "%PDF-1.4\nsample"u8.ToArray();

    public async Task<Guid> UploadAsync(User owner, DocumentType type, string name = "doc.pdf")
    {
        CurrentUser.As(owner);
        var dto = await Documents.UploadAsync(new DocumentUpload(PdfBytes, name, type));
        return dto.Id;
    }

    /// <summary>Submits an eligible PKR 2,000,000 / 48-month car loan for <see cref="Customer"/>.</summary>
    public async Task<LoanApplicationDetailDto> SubmitCarLoanAsync(decimal amount = 2_000_000m, int tenure = 48, decimal salary = 300_000m)
    {
        var cnic = await UploadAsync(Customer, DocumentType.IdentityCard, "cnic.pdf");
        var slip = await UploadAsync(Customer, DocumentType.SalarySlip, "slip.pdf");
        CurrentUser.As(Customer);
        return await Applications.SubmitAsync(new SubmitApplicationRequest(CarLoan.Id, amount, tenure, "Family car", salary, 0m, 0m, new[] { cnic, slip }));
    }

    public async Task<LoanApplicationDetailDto> SubmitAndAssignAsync()
    {
        var app = await SubmitCarLoanAsync();
        CurrentUser.As(Admin);
        return await Applications.AssignOfficersAsync(app.Summary.Id, new AssignOfficersRequest(Officer1.Id, Officer2.Id));
    }

    public async Task<LoanApplicationDetailDto> ApprovedLoanAsync()
    {
        var app = await SubmitAndAssignAsync();
        CurrentUser.As(Officer1);
        await Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Approve, null));
        CurrentUser.As(Officer2);
        return await Applications.RecordDecisionAsync(app.Summary.Id, new OfficerDecisionRequest(OfficerDecision.Approve, "OK"));
    }
}
