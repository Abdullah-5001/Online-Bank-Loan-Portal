using LoanPortal.Application.Common;
using LoanPortal.Application.Features.Auth;
using LoanPortal.UnitTests.Fakes;

namespace LoanPortal.UnitTests.Application;

public class AuthServiceTests
{
    private static RegisterCustomerRequest ValidRegistration(string email = "new@test.pk", string cnic = "35202-9999999-9") =>
        new("New Customer", cnic, email, "+92 300 1234567", "Str0ng!Pass", "House 1, Street 2", "Lahore", "Owned", "Acme", null, null, null);

    [Fact]
    public async Task Registration_creates_an_active_customer_with_a_hashed_password()
    {
        var w = new TestWorld();
        var profile = await w.Auth.RegisterCustomerAsync(ValidRegistration("New@Test.pk"));

        Assert.Equal("Customer", profile.Role);
        Assert.Equal("new@test.pk", profile.Email);
        var stored = w.Db.Users.Single(u => u.Id == profile.Id);
        Assert.NotEqual("Str0ng!Pass", stored.PasswordHash);
    }

    [Fact]
    public async Task Registration_validates_cnic_phone_and_password_strength()
    {
        var w = new TestWorld();
        var ex = await Assert.ThrowsAsync<ValidationException>(() => w.Auth.RegisterCustomerAsync(
            ValidRegistration() with { NationalIdNumber = "123", PhoneNumber = "12345", Password = "weak" }));

        Assert.Contains("nationalIdNumber", ex.Errors.Keys);
        Assert.Contains("phoneNumber", ex.Errors.Keys);
        Assert.Contains("password", ex.Errors.Keys);
    }

    [Fact]
    public async Task Duplicate_email_or_cnic_is_a_conflict()
    {
        var w = new TestWorld();
        await Assert.ThrowsAsync<ConflictException>(() => w.Auth.RegisterCustomerAsync(ValidRegistration(email: "ALI@test.pk")));
        await Assert.ThrowsAsync<ConflictException>(() => w.Auth.RegisterCustomerAsync(ValidRegistration(cnic: "35202-1111111-1")));
    }

    [Fact]
    public async Task Five_failed_logins_lock_the_account()
    {
        var w = new TestWorld();
        for (var i = 0; i < 4; i++)
            await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "wrong"), null));

        await Assert.ThrowsAsync<AccountLockedException>(() => w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "wrong"), null));
        await Assert.ThrowsAsync<AccountLockedException>(() => w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null));

        w.Clock.Advance(TimeSpan.FromMinutes(16));
        var ok = await w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null);
        Assert.Equal("Customer", ok.User.Role);
    }

    [Fact]
    public async Task Unknown_email_and_wrong_password_return_the_same_message()
    {
        var w = new TestWorld();
        var a = await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.LoginAsync(new LoginRequest("nobody@test.pk", "x"), null));
        var b = await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "x"), null));
        Assert.Equal(a.Message, b.Message);
    }

    [Fact]
    public async Task Deactivated_users_cannot_sign_in()
    {
        var w = new TestWorld();
        w.Customer.Deactivate();
        await Assert.ThrowsAsync<ForbiddenException>(() => w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null));
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_reuse_revokes_every_session()
    {
        var w = new TestWorld();
        var login = await w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null);
        var otherDevice = await w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null);

        var rotated = await w.Auth.RefreshAsync(login.RefreshToken, null);
        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);

        // Replaying the old (rotated) token is treated as theft.
        await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.RefreshAsync(login.RefreshToken, null));
        await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.RefreshAsync(rotated.RefreshToken, null));
        await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.RefreshAsync(otherDevice.RefreshToken, null));
    }

    [Fact]
    public async Task Logout_revokes_only_the_current_device()
    {
        var w = new TestWorld();
        var a = await w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null);
        var b = await w.Auth.LoginAsync(new LoginRequest("ali@test.pk", "Passw0rd!"), null);

        await w.Auth.LogoutAsync(a.RefreshToken);
        await Assert.ThrowsAsync<AuthenticationFailedException>(() => w.Auth.RefreshAsync(a.RefreshToken, null));
        Assert.NotNull(await w.Auth.RefreshAsync(b.RefreshToken, null));
    }
}
