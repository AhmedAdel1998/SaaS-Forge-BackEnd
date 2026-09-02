using SaaSForge.Infrastructure.Authentication;
using Xunit;

namespace SaaSForge.Tests;

public class PasswordHasherTests
{
    private readonly PasswordHasher _hasher = new();

    [Fact]
    public void Verify_accepts_the_original_password()
    {
        var hash = _hasher.Hash("Str0ng!Passw0rd");
        Assert.True(_hasher.Verify("Str0ng!Passw0rd", hash));
    }

    [Fact]
    public void Verify_rejects_a_different_password()
    {
        var hash = _hasher.Hash("Str0ng!Passw0rd");
        Assert.False(_hasher.Verify("Str0ng!Passw0rd ", hash));
        Assert.False(_hasher.Verify("str0ng!passw0rd", hash));
    }

    [Fact]
    public void Hash_uses_a_fresh_salt_each_time()
    {
        Assert.NotEqual(_hasher.Hash("same-input"), _hasher.Hash("same-input"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-separator")]
    [InlineData("too.many.parts")]
    [InlineData("!!!not-base64!!!.also-not-base64")]
    [InlineData("c2hvcnQ=.c2hvcnQ=")] // valid base64 but wrong salt/hash lengths
    public void Verify_returns_false_for_a_malformed_stored_hash(string storedHash)
    {
        // A corrupt hash must fail the login rather than throw a 500 out of the auth endpoint.
        Assert.False(_hasher.Verify("any-password", storedHash));
    }

    [Fact]
    public void Verify_returns_false_when_the_stored_hash_is_null()
    {
        Assert.False(_hasher.Verify("any-password", null!));
    }
}
