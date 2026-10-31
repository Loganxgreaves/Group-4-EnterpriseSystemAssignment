using SmartMeter.Server.Security;
using Xunit;

namespace SmartMeter.Server.Tests.Security;

public class ApiKeyAuthenticatorTests
{
    private readonly ApiKeyHasher _hasher = new();

    private MeterCredential Credential(string meterId, string key)
    {
        var salt = ApiKeyHasher.CreateSalt();
        return new MeterCredential
        {
            MeterId = meterId,
            Salt = salt,
            KeyHash = _hasher.Hash(key, salt),
        };
    }

    private ApiKeyAuthenticator AuthenticatorFor(params MeterCredential[] credentials) =>
        new(_hasher, credentials);

    [Fact]
    public void AcceptsTheKeyTheMeterWasSetUpWith()
    {
        var authenticator = AuthenticatorFor(Credential("MTR-0001", "demo-key-0001"));

        Assert.True(authenticator.Authenticate("MTR-0001", "demo-key-0001"));
    }

    [Fact]
    public void RefusesTheWrongKey()
    {
        var authenticator = AuthenticatorFor(Credential("MTR-0001", "demo-key-0001"));

        Assert.False(authenticator.Authenticate("MTR-0001", "demo-key-0002"));
    }

    [Fact]
    public void RefusesAnUnknownMeter()
    {
        var authenticator = AuthenticatorFor(Credential("MTR-0001", "demo-key-0001"));

        Assert.False(authenticator.Authenticate("MTR-0002", "demo-key-0001"));
    }

    [Fact]
    public void RefusesAnotherMetersKey()
    {
        var authenticator = AuthenticatorFor(
            Credential("MTR-0001", "demo-key-0001"),
            Credential("MTR-0002", "demo-key-0002"));

        Assert.False(authenticator.Authenticate("MTR-0001", "demo-key-0002"));
    }

    [Fact]
    public void RefusesTheMeterIdInTheWrongCase()
    {
        var authenticator = AuthenticatorFor(Credential("MTR-0001", "demo-key-0001"));

        Assert.False(authenticator.Authenticate("mtr-0001", "demo-key-0001"));
    }

    [Theory]
    [InlineData(null, "demo-key-0001")]
    [InlineData("", "demo-key-0001")]
    [InlineData("   ", "demo-key-0001")]
    [InlineData("MTR-0001", null)]
    [InlineData("MTR-0001", "")]
    [InlineData("MTR-0001", "   ")]
    public void RefusesMissingCredentials(string? meterId, string? key)
    {
        var authenticator = AuthenticatorFor(Credential("MTR-0001", "demo-key-0001"));

        Assert.False(authenticator.Authenticate(meterId, key));
    }

    [Fact]
    public void RefusesEverythingWhenNoMetersAreConfigured()
    {
        var authenticator = AuthenticatorFor();

        Assert.False(authenticator.Authenticate("MTR-0001", "demo-key-0001"));
    }

    [Fact]
    public void TwoMetersWithTheSameKeyGetDifferentHashes()
    {
        var first = Credential("MTR-0001", "same-key");
        var second = Credential("MTR-0002", "same-key");

        Assert.NotEqual(first.Salt, second.Salt);
        Assert.NotEqual(first.KeyHash, second.KeyHash);
    }
}
