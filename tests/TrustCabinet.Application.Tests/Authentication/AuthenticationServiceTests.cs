using Microsoft.Extensions.Logging.Abstractions;
using TrustCabinet.Application.Abstractions;
using TrustCabinet.Application.Authentication;
using TrustCabinet.Application.Tests.Fakes;
using TrustCabinet.Domain.Access;
using TrustCabinet.Domain.Audit;
using TrustCabinet.Domain.Enums;

namespace TrustCabinet.Application.Tests.Authentication;

public sealed class AuthenticationServiceTests
{
    private readonly FakeAccounts _users = new();
    private readonly FakeUnitOfWork _unitOfWork = new();
    private readonly FakeRefreshTokenStore _refreshTokens = new();
    private readonly FakeGoogleTokenVerifier _google = new();
    private readonly FakeAuditService _audit = new();

    private AuthenticationService Service() => new(
        _users, _unitOfWork, new FakePasswordHasher(), new FakeTokenIssuer(), _refreshTokens, _google, _audit,
        NullLogger<AuthenticationService>.Instance);

    [Fact]
    public async Task Sign_in_issues_a_token_pair_and_reads_the_account_without_a_transaction()
    {
        var user = _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin);

        var result = await Service().SignInAsync(" admin@trustcabinet.local ", "secret");

        Assert.True(result.Succeeded);
        Assert.Equal([Capability.AdminUsers], result.Capabilities);
        Assert.Equal(user.Id, _refreshTokens.Live[result.RefreshToken!]);
        Assert.Equal([AuditActions.SignedIn], _audit.Actions);
        // The account and then its capabilities, each on its own.
        Assert.Equal([TransactionMode.None, TransactionMode.None], _unitOfWork.Modes);
    }

    [Fact]
    public async Task A_wrong_password_is_refused_like_an_unknown_email()
    {
        _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin);

        var wrongPassword = await Service().SignInAsync("admin@trustcabinet.local", "nope");
        var unknownEmail = await Service().SignInAsync("ai@trustcabinet.local", "secret");

        Assert.Equal(SignInOutcome.InvalidCredentials, wrongPassword.Outcome);
        Assert.Equal(SignInOutcome.InvalidCredentials, unknownEmail.Outcome);
        Assert.Empty(_refreshTokens.Live);
    }

    [Theory]
    [InlineData(129)]
    [InlineData(1_000_000)]
    public async Task A_password_longer_than_any_that_can_be_set_is_refused_without_hashing(int length)
    {
        // Even when it is right: no password this long can be set any more, and hashing one would let a
        // single request buy seconds of PBKDF2. Answered as a wrong password, so it reveals nothing.
        var password = new string('a', length);
        _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin, passwordHash: "hash:" + password);
        var hasher = new FakePasswordHasher();
        var service = new AuthenticationService(
            _users, _unitOfWork, hasher, new FakeTokenIssuer(), _refreshTokens, _google, _audit,
            NullLogger<AuthenticationService>.Instance);

        var result = await service.SignInAsync("admin@trustcabinet.local", password);

        Assert.Equal(SignInOutcome.InvalidCredentials, result.Outcome);
        Assert.Equal(0, hasher.Verified);
        Assert.Empty(_refreshTokens.Live);
    }

    [Fact]
    public async Task A_password_of_exactly_the_maximum_length_still_signs_in()
    {
        var password = new string('a', PasswordRules.MaximumLength);
        _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin, passwordHash: "hash:" + password);

        Assert.True((await Service().SignInAsync("admin@trustcabinet.local", password)).Succeeded);
    }

    [Fact]
    public async Task A_password_of_only_spaces_is_refused_like_a_wrong_one()
    {
        _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin, passwordHash: "hash:            ");

        var result = await Service().SignInAsync("admin@trustcabinet.local", "            ");

        Assert.Equal(SignInOutcome.InvalidCredentials, result.Outcome);
    }

    [Fact]
    public async Task A_storage_failure_during_refresh_reaches_the_caller_and_leaves_the_token_usable()
    {
        var user = _users.Add("admin@trustcabinet.local", BuiltInRoles.Admin);
        var signIn = await Service().SignInAsync(user.Email, "secret");
        _users.Fail = new PersistenceUnavailableException();

        await Assert.ThrowsAsync<PersistenceUnavailableException>(() => Service().RefreshAsync(signIn.RefreshToken!));

        Assert.Contains(signIn.RefreshToken!, _refreshTokens.Live.Keys);
    }

    [Fact]
    public async Task The_first_google_sign_in_links_the_account_with_that_email()
    {
        var user = _users.Add("chutoa@gmail.com", BuiltInRoles.Member, passwordHash: null);
        _google.Identity = new GoogleIdentity("google-subject", "chutoa@gmail.com");

        var result = await Service().SignInWithGoogleAsync("id-token");

        Assert.True(result.Succeeded);
        Assert.Equal("google-subject", user.GoogleSubjectId);
        Assert.Equal([AuditActions.UserGoogleLinked, AuditActions.SignedIn], _audit.Actions);
    }
}
