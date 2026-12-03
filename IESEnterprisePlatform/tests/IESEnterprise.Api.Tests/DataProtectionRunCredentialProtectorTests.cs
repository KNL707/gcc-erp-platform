using IESEnterprise.Api.Ai;
using Microsoft.AspNetCore.DataProtection;

namespace IESEnterprise.Api.Tests;

/// <summary>P1-02: the stored requester credential is encrypted, tamper-evident and time-limited.</summary>
public sealed class DataProtectionRunCredentialProtectorTests
{
    private const string Token = "eyJ.fake.token-0123456789";

    private static DataProtectionRunCredentialProtector NewProtector(
        IDataProtectionProvider? provider = null, TimeSpan? lifetime = null) =>
        new(provider ?? DataProtectionProvider.Create("api-tests"), lifetime);

    [Fact]
    public void Round_trips_the_token()
    {
        var protector = NewProtector();

        Assert.Equal(Token, protector.TryUnprotect(protector.Protect(Token)));
    }

    [Fact]
    public void The_stored_value_does_not_contain_the_plaintext_token()
    {
        var stored = NewProtector().Protect(Token);

        Assert.DoesNotContain(Token, stored);
        Assert.DoesNotContain("fake", stored);
    }

    [Fact]
    public void A_tampered_value_is_rejected()
    {
        var protector = NewProtector();
        var stored = protector.Protect(Token);
        var tampered = stored[..^4] + (stored.EndsWith("AAAA") ? "BBBB" : "AAAA");

        Assert.Null(protector.TryUnprotect(tampered));
    }

    [Fact]
    public void A_value_protected_with_a_different_key_ring_is_rejected()
    {
        var stored = NewProtector(DataProtectionProvider.Create("key-ring-one")).Protect(Token);

        Assert.Null(NewProtector(DataProtectionProvider.Create("key-ring-two")).TryUnprotect(stored));
    }

    [Fact]
    public async Task An_expired_value_is_rejected()
    {
        var protector = NewProtector(lifetime: TimeSpan.FromMilliseconds(200));
        var stored = protector.Protect(Token);

        await Task.Delay(TimeSpan.FromMilliseconds(800));

        Assert.Null(protector.TryUnprotect(stored));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-protected-payload")]
    public void Empty_or_garbage_input_is_rejected(string value)
    {
        Assert.Null(NewProtector().TryUnprotect(value));
    }
}
