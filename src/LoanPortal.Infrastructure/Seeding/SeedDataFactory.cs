using LoanPortal.Application.Abstractions;
using LoanPortal.Domain.Entities;
using LoanPortal.Domain.Enums;
using LoanPortal.Domain.Services;

namespace LoanPortal.Infrastructure.Seeding;

public sealed record SeedData(
    IReadOnlyList<User> Users,
    IReadOnlyList<KiborRate> KiborRates,
    IReadOnlyList<LoanProduct> Products,
    IReadOnlyList<LoanApplication> Applications);

/// <summary>
/// Builds realistic demonstration data: staff, customers with varied income profiles, a 15-month
/// KIBOR history, six KIBOR-linked products and applications in every life-cycle state.
/// Every application is created through the real domain methods, so seeded data obeys the same
/// rules (DBR, dual verification, payment limits) as live data. All people and companies are fictional.
/// </summary>
public sealed class SeedDataFactory(IPasswordHasher hasher, IDocumentStorage storage, LendingPolicy policy)
{
    public const string AdminPassword = "Admin@12345";
    public const string OfficerPassword = "Officer@12345";
    public const string CustomerPassword = "Customer@12345";
    public const string KiborSource = "Illustrative seed data - publish the daily SBP KIBOR sheet from the admin console";

    private int _referenceCounter = 1000;

    public async Task<SeedData> CreateAsync(DateTime nowUtc, CancellationToken ct = default)
    {
        var adminHash = hasher.Hash(AdminPassword);
        var officerHash = hasher.Hash(OfficerPassword);
        var customerHash = hasher.Hash(CustomerPassword);

        // ---------- Staff ----------
        var admin = Staff("Sara Malik", "35202-1000001-2", "admin@harborbank.pk", "+923001112233", adminHash, UserRole.Administrator, nowUtc.AddMonths(-18));
        var bilal = Staff("Bilal Ahmed", "35202-1000002-3", "bilal.ahmed@harborbank.pk", "+923012223344", officerHash, UserRole.LoanOfficer, nowUtc.AddMonths(-17));
        var fatima = Staff("Fatima Sheikh", "35202-1000003-4", "fatima.sheikh@harborbank.pk", "+923023334455", officerHash, UserRole.LoanOfficer, nowUtc.AddMonths(-17));
        var usman = Staff("Usman Raza", "42101-1000004-5", "usman.raza@harborbank.pk", "+923034445566", officerHash, UserRole.LoanOfficer, nowUtc.AddMonths(-12));
        var ayesha = Staff("Ayesha Siddiqui", "61101-1000005-6", "ayesha.siddiqui@harborbank.pk", "+923045556677", officerHash, UserRole.LoanOfficer, nowUtc.AddMonths(-6));

        // ---------- Customers (fictional) ----------
        var amina = Customer("Amina Khan", "35202-2345678-2", "amina.khan@example.com", "+923044441122", customerHash, nowUtc.AddMonths(-16),
            "House 45, Street 12, Gulberg III", "Lahore", "Owned", null, "Khan Garments & Fabrics", "Retail & Wholesale Apparel", "LHR-2019-44871");
        var zain = Customer("Zain Ali", "35201-3456789-1", "zain.ali@example.com", "+923056667788", customerHash, nowUtc.AddMonths(-9),
            "Flat 3B, Askari 10", "Lahore", "Rented", "Indus Software House (Pvt) Ltd", null, null, null);
        var hamza = Customer("Dr. Hamza Qureshi", "42201-4567890-3", "hamza.qureshi@example.com", "+923217778899", customerHash, nowUtc.AddMonths(-3),
            "Bungalow 18, Block 5, Clifton", "Karachi", "Family", "Seaview Medical Centre", null, null, null);
        var mehwish = Customer("Mehwish Iqbal", "61101-5678901-4", "mehwish.iqbal@example.com", "+923338889900", customerHash, nowUtc.AddDays(-20),
            "House 7, Street 22, G-11/2", "Islamabad", "Rented", "Federal Model College", null, null, null);
        var omar = Customer("Omar Farooq", "33100-6789012-5", "omar.farooq@example.com", "+923009990011", customerHash, nowUtc.AddMonths(-4),
            "Plot 112, Peoples Colony No. 1", "Faisalabad", "Owned", null, "Farooq Textile Traders", "Yarn & Fabric Trading", "FSD-2015-11820");
        var rabia = Customer("Rabia Nadeem", "42301-7890123-6", "rabia.nadeem@example.com", "+923111234567", customerHash, nowUtc.AddMonths(-2),
            "Apartment 9C, Bahria Heights, DHA Phase 6", "Karachi", "Rented", "Crescent Consumer Brands", null, null, null);
        var daniyal = Customer("Daniyal Hussain", "17301-8901234-7", "daniyal.hussain@example.com", "+923129876543", customerHash, nowUtc.AddMonths(-15),
            "House 3, Lane 4, Hayatabad Phase 3", "Peshawar", "Family", "Frontier Logistics", null, null, null);
        var sadia = Customer("Sadia Rehman", "35202-9012345-8", "sadia.rehman@example.com", "+923217654321", customerHash, nowUtc.AddDays(-10),
            "House 210, Sector C, Bahria Town", "Lahore", "Owned", "Punjab Health Services", null, null, null);

        var users = new List<User> { admin, bilal, fatima, usman, ayesha, amina, zain, hamza, mehwish, omar, rabia, daniyal, sadia };

        // ---------- KIBOR history: weekdays for ~15 months, easing gradually ----------
        var kibor = BuildKiborHistory(nowUtc);

        // ---------- Products (KIBOR + spread) ----------
        var products = CreateProducts(nowUtc);
        LoanProduct P(LoanCategory c) => products.First(p => p.Category == c);
        var auto = P(LoanCategory.Car);
        var bike = P(LoanCategory.Bike);
        var home = P(LoanCategory.House);
        var property = P(LoanCategory.Property);
        var business = P(LoanCategory.BusinessAssets);
        var personal = P(LoanCategory.Monetary);

        KiborRate RateOn(KiborTenor tenor, DateTime when) =>
            kibor.Where(k => k.Tenor == tenor && k.EffectiveDate <= DateOnly.FromDateTime(when)).OrderByDescending(k => k.EffectiveDate).First();

        var apps = new List<LoanApplication>();

        // 1. Amina — business assets, approved 4 months ago, 4 installments paid.
        var a1 = await SubmitAsync(amina, business, RateOn(business.KiborTenor, nowUtc.AddMonths(-4).AddDays(-6)), 6_000_000m, 48,
            "Purchase of two industrial stitching lines for the garment unit", 0m, 650_000m, 0m, nowUtc.AddMonths(-4).AddDays(-6),
            (DocumentType.IdentityCard, "CNIC_Amina_Khan.pdf"), (DocumentType.FinancialStatement, "Bank_Statement_12M_Khan_Garments.pdf"), (DocumentType.BusinessRegistration, "SECP_Registration_Khan_Garments.pdf"));
        a1.AssignOfficers(bilal, fatima, admin, nowUtc.AddMonths(-4).AddDays(-5));
        a1.RecordDecision(bilal, OfficerDecision.Approve, "Cash flows verified against 12 months of statements. DBR comfortable.", nowUtc.AddMonths(-4).AddDays(-3));
        a1.RecordDecision(fatima, OfficerDecision.Approve, "Business registration and machinery quotation verified.", nowUtc.AddMonths(-4).AddDays(-2));
        await PayInstallmentsAsync(a1, amina, 4, nowUtc);
        apps.Add(a1);

        // 2. Zain — car, approved 2 months ago, 2 installments paid.
        var a2 = await SubmitAsync(zain, auto, RateOn(auto.KiborTenor, nowUtc.AddMonths(-2).AddDays(-8)), 3_200_000m, 60,
            "Toyota Corolla Altis 1.6 (2024)", 350_000m, 0m, 0m, nowUtc.AddMonths(-2).AddDays(-8),
            (DocumentType.IdentityCard, "CNIC_Zain_Ali.pdf"), (DocumentType.SalarySlip, "Salary_Slips_Q3_Zain_Ali.pdf"));
        a2.AssignOfficers(usman, bilal, admin, nowUtc.AddMonths(-2).AddDays(-7));
        a2.RecordDecision(usman, OfficerDecision.Approve, "Employment confirmed with HR. Salary credited consistently.", nowUtc.AddMonths(-2).AddDays(-5));
        a2.RecordDecision(bilal, OfficerDecision.Approve, "Vehicle quotation and down payment verified.", nowUtc.AddMonths(-2).AddDays(-4));
        await PayInstallmentsAsync(a2, zain, 2, nowUtc);
        apps.Add(a2);

        // 3. Dr. Hamza — home finance, under review, one officer has approved.
        var a3 = await SubmitAsync(hamza, home, RateOn(home.KiborTenor, nowUtc.AddDays(-9)), 15_000_000m, 240,
            "Purchase of a 500 sq. yd. house in DHA Phase 8", 575_000m, 0m, 0m, nowUtc.AddDays(-9),
            (DocumentType.IdentityCard, "CNIC_Hamza_Qureshi.pdf"), (DocumentType.SalarySlip, "Salary_Certificate_Seaview.pdf"), (DocumentType.PropertyDeed, "Sale_Agreement_DHA8.pdf"));
        a3.AssignOfficers(bilal, fatima, admin, nowUtc.AddDays(-8));
        a3.RecordDecision(bilal, OfficerDecision.Approve, "Income verified; property valuation within LTV limits.", nowUtc.AddDays(-2));
        apps.Add(a3);

        // 4. Mehwish — bike, new and awaiting assignment.
        apps.Add(await SubmitAsync(mehwish, bike, RateOn(bike.KiborTenor, nowUtc.AddDays(-1)), 250_000m, 24,
            "Honda CG-125 for daily commute", 180_000m, 0m, 0m, nowUtc.AddDays(-1).AddHours(-3),
            (DocumentType.IdentityCard, "CNIC_Mehwish_Iqbal.pdf"), (DocumentType.SalarySlip, "Salary_Slip_October.pdf")));

        // 5. Omar — property, revision requested.
        var a5 = await SubmitAsync(omar, property, RateOn(property.KiborTenor, nowUtc.AddDays(-15)), 12_000_000m, 120,
            "Commercial shop in Kohinoor City", 0m, 900_000m, 40_000m, nowUtc.AddDays(-15),
            (DocumentType.IdentityCard, "CNIC_Omar_Farooq.pdf"), (DocumentType.FinancialStatement, "Bank_Statement_Farooq_Traders.pdf"), (DocumentType.PropertyDeed, "Allotment_Letter_Shop_14.pdf"));
        a5.AssignOfficers(fatima, ayesha, admin, nowUtc.AddDays(-14));
        a5.RecordDecision(fatima, OfficerDecision.RequiresRevision, "The allotment letter scan is unreadable on page 2 and the seller NOC is missing. Please upload a clear copy of both.", nowUtc.AddDays(-6));
        apps.Add(a5);

        // 6. Rabia — personal finance, rejected.
        var a6 = await SubmitAsync(rabia, personal, RateOn(personal.KiborTenor, nowUtc.AddDays(-25)), 800_000m, 24,
            "Wedding expenses", 310_000m, 0m, 25_000m, nowUtc.AddDays(-25),
            (DocumentType.IdentityCard, "CNIC_Rabia_Nadeem.pdf"), (DocumentType.SalarySlip, "Salary_Slips_Crescent.pdf"));
        a6.AssignOfficers(usman, ayesha, admin, nowUtc.AddDays(-24));
        a6.RecordDecision(usman, OfficerDecision.Reject, "Employer verification failed: salary slips do not match the bank statement credits.", nowUtc.AddDays(-20));
        apps.Add(a6);

        // 7. Daniyal — bike, fully repaid and closed.
        var a7 = await SubmitAsync(daniyal, bike, RateOn(bike.KiborTenor, nowUtc.AddMonths(-14)), 150_000m, 12,
            "Motorcycle for delivery work", 120_000m, 0m, 0m, nowUtc.AddMonths(-14),
            (DocumentType.IdentityCard, "CNIC_Daniyal_Hussain.pdf"), (DocumentType.SalarySlip, "Salary_Slip_Frontier_Logistics.pdf"));
        a7.AssignOfficers(bilal, usman, admin, nowUtc.AddMonths(-14).AddDays(1));
        a7.RecordDecision(bilal, OfficerDecision.Approve, "Low exposure; income verified.", nowUtc.AddMonths(-14).AddDays(2));
        a7.RecordDecision(usman, OfficerDecision.Approve, "Approved.", nowUtc.AddMonths(-14).AddDays(3));
        await PayInstallmentsAsync(a7, daniyal, 12, nowUtc);
        apps.Add(a7);

        // 8. Sadia — car, new and awaiting assignment.
        apps.Add(await SubmitAsync(sadia, auto, RateOn(auto.KiborTenor, nowUtc.AddHours(-20)), 2_400_000m, 48,
            "Suzuki Swift GLX (2025)", 260_000m, 0m, 0m, nowUtc.AddHours(-20),
            (DocumentType.IdentityCard, "CNIC_Sadia_Rehman.pdf"), (DocumentType.FinancialStatement, "Bank_Statement_6M_Sadia.pdf")));

        // 9. Zain — personal top-up, under review with no decisions yet (existing car EMI declared as an obligation).
        var a9 = await SubmitAsync(zain, personal, RateOn(personal.KiborTenor, nowUtc.AddDays(-4)), 400_000m, 12,
            "Home appliances", 350_000m, 0m, a2.MonthlyInstallment, nowUtc.AddDays(-4),
            (DocumentType.IdentityCard, "CNIC_Zain_Ali_2.pdf"), (DocumentType.SalarySlip, "Salary_Slip_October_Zain.pdf"));
        a9.AssignOfficers(ayesha, usman, admin, nowUtc.AddDays(-3));
        apps.Add(a9);

        return new SeedData(users, kibor, products, apps);
    }

    private async Task<LoanApplication> SubmitAsync(User customer, LoanProduct product, KiborRate rate, decimal amount, int tenure, string purpose,
        decimal salary, decimal businessProfit, decimal obligations, DateTime when, params (DocumentType Type, string FileName)[] docs)
    {
        var annualRate = product.PriceWith(rate.Offer);
        var eligibility = EligibilityCalculator.Assess(new EligibilityInput(salary, businessProfit, obligations, amount, tenure, annualRate, product.MinAmount, product.MaxAmount), policy);
        var documents = new List<EncryptedDocument>();
        foreach (var (type, fileName) in docs)
        {
            documents.Add(await CreateDocumentAsync(customer, type, fileName, when.AddMinutes(-30), new[]
            {
                $"Document type: {type.Label()}",
                $"Account holder: {customer.FullName}",
                $"CNIC: {customer.NationalIdNumber}",
                $"City: {customer.City}",
                $"Uploaded for: {product.Name}"
            }));
        }
        return LoanApplication.Submit(NextReference(when.Year), customer, product, rate, amount, tenure, purpose, salary, businessProfit, obligations,
            eligibility, documents, when);
    }

    private async Task PayInstallmentsAsync(LoanApplication app, User customer, int count, DateTime nowUtc)
    {
        var schedule = app.BuildSchedule();
        var approvedOn = DateOnly.FromDateTime(app.DecidedAt!.Value);
        for (var i = 0; i < count && i < schedule.Rows.Count; i++)
        {
            var paymentDate = approvedOn.AddMonths(i + 1);
            if (paymentDate > DateOnly.FromDateTime(nowUtc)) break;
            var amount = schedule.Rows[i].Installment;
            var when = paymentDate.ToDateTime(new TimeOnly(11, 30), DateTimeKind.Utc);
            var txn = $"IBFT{paymentDate:yyyyMMdd}{(i + 1):D2}{app.ReferenceNumber[^4..]}";
            var receipt = await CreateDocumentAsync(customer, DocumentType.RepaymentReceipt, $"Receipt_{app.ReferenceNumber}_{i + 1:D2}.pdf", when,
                new[] { $"Loan reference: {app.ReferenceNumber}", $"Installment: {i + 1} of {app.TenureMonths}", $"Amount: PKR {amount:N2}", $"Transaction: {txn}", $"Paid on: {paymentDate:dd MMM yyyy}" });
            app.RecordPayment(customer, amount, paymentDate, txn, receipt, when, paymentDate);
        }
    }

    private async Task<EncryptedDocument> CreateDocumentAsync(User owner, DocumentType type, string fileName, DateTime when, IEnumerable<string> lines)
    {
        var pdf = SamplePdf.Create(type.Label(), lines);
        var stored = await storage.SaveAsync(pdf);
        var doc = new EncryptedDocument(owner.Id, type, fileName, "application/pdf", pdf.LongLength, stored.StorageKey, stored.EncryptionMetadata, stored.Sha256, when);
        doc.SetCreatedAt(when);
        return doc;
    }

    private string NextReference(int year) => $"LN-{year}-{++_referenceCounter:D6}";

    /// <summary>The six standard KIBOR-linked products (reference data, seeded in every environment).</summary>
    public static List<LoanProduct> CreateProducts(DateTime nowUtc) => new()
    {
        Product("Harbor Auto Finance", "Finance a new or used car with fixed monthly installments and insurance bundled at origination.",
            LoanCategory.Car, KiborTenor.OneYear, 3.50m, 300_000m, 7_500_000m, 12, 60, 1.00m, nowUtc.AddMonths(-18)),
        Product("Harbor Bike Finance", "Two-wheeler financing for daily commuters with a quick, document-light process.",
            LoanCategory.Bike, KiborTenor.SixMonths, 5.00m, 50_000m, 600_000m, 6, 36, 1.50m, nowUtc.AddMonths(-18)),
        Product("Harbor Home Finance", "Purchase, build or renovate your home with tenures of up to 25 years.",
            LoanCategory.House, KiborTenor.OneYear, 2.75m, 1_000_000m, 50_000_000m, 36, 300, 0.50m, nowUtc.AddMonths(-18)),
        Product("Property Plus", "Finance residential plots and commercial property on KIBOR-linked terms.",
            LoanCategory.Property, KiborTenor.OneYear, 3.25m, 1_000_000m, 35_000_000m, 24, 240, 0.75m, nowUtc.AddMonths(-18)),
        Product("Business Assets Finance", "Machinery, equipment and working-capital assets for SMEs and traders.",
            LoanCategory.BusinessAssets, KiborTenor.SixMonths, 3.00m, 500_000m, 25_000_000m, 12, 84, 1.00m, nowUtc.AddMonths(-18)),
        Product("Personal Cash Finance", "Unsecured personal financing for planned expenses such as education, weddings or medical bills.",
            LoanCategory.Monetary, KiborTenor.ThreeMonths, 6.00m, 50_000m, 3_000_000m, 6, 48, 2.00m, nowUtc.AddMonths(-18)),
    };

    /// <summary>~15 months of weekday KIBOR sheets ending on the Pakistan business date (illustrative reference data).</summary>
    public static List<KiborRate> BuildKiborHistory(DateTime nowUtc)
    {
        // Latest offer rates (percent) per tenor; history drifts ~0.9 pp higher 15 months ago.
        var latestOffer = new Dictionary<KiborTenor, decimal>
        {
            [KiborTenor.OneWeek] = 10.92m, [KiborTenor.OneMonth] = 10.98m, [KiborTenor.ThreeMonths] = 11.04m,
            [KiborTenor.SixMonths] = 11.08m, [KiborTenor.NineMonths] = 11.15m, [KiborTenor.OneYear] = 11.21m
        };
        var today = DateOnly.FromDateTime(nowUtc.AddHours(5)); // Pakistan business date (UTC+5)
        var start = today.AddMonths(-15);
        var totalDays = today.DayNumber - start.DayNumber;
        var list = new List<KiborRate>();
        for (var d = start; d <= today; d = d.AddDays(1))
        {
            if (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            var progress = (decimal)(d.DayNumber - start.DayNumber) / totalDays;  // 0 → 1
            var drift = 0.90m * (1m - progress);
            var wobble = (decimal)Math.Round(Math.Sin(d.DayNumber / 9.0) * 0.04, 2);
            foreach (var (tenor, offer) in latestOffer)
            {
                var o = Math.Round(offer + drift + (d == today ? 0m : wobble), 2);
                list.Add(new KiborRate(tenor, o - 0.25m, o, d, KiborSource, null));
            }
        }
        foreach (var k in list) k.SetCreatedAt(k.EffectiveDate.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc));
        return list;
    }

    private static User Staff(string name, string cnic, string email, string phone, string hash, UserRole role, DateTime created)
    {
        var u = new User(name, cnic, email, phone, hash, role);
        u.SetCreatedAt(created);
        return u;
    }

    private static User Customer(string name, string cnic, string email, string phone, string hash, DateTime created,
        string address, string city, string residency, string? employer, string? business, string? businessType, string? regNo)
    {
        var u = new User(name, cnic, email, phone, hash, UserRole.Customer);
        u.SetCreatedAt(created);
        u.SetCustomerProfile(address, city, residency, employer, business, businessType, regNo);
        return u;
    }

    private static LoanProduct Product(string name, string description, LoanCategory category, KiborTenor tenor, decimal spread,
        decimal min, decimal max, int minTenure, int maxTenure, decimal fee, DateTime created)
    {
        var p = new LoanProduct(name, description, category, tenor, spread, min, max, minTenure, maxTenure, fee);
        p.SetCreatedAt(created);
        return p;
    }
}
