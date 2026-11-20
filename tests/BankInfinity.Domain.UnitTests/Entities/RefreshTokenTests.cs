// tests/BankInfinity.Domain.UnitTests/Entities/RefreshTokenTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Exceptions;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class RefreshTokenTests
{
    [Fact]
    public void Issue_IsActiveBeforeExpiry()
    {
        var now = DateTime.UtcNow;
        var token = RefreshToken.Issue(Guid.NewGuid(), "hash", now.AddDays(30), "127.0.0.1");

        token.IsActive(now).Should().BeTrue();
    }

    [Fact]
    public void IsActive_AfterExpiry_ReturnsFalse()
    {
        var now = DateTime.UtcNow;
        var token = RefreshToken.Issue(Guid.NewGuid(), "hash", now.AddDays(-1), "127.0.0.1");

        token.IsActive(now).Should().BeFalse();
    }

    [Fact]
    public void Revoke_SetsRevocationFieldsAndDeactivatesToken()
    {
        var now = DateTime.UtcNow;
        var token = RefreshToken.Issue(Guid.NewGuid(), "hash", now.AddDays(30), "127.0.0.1");

        token.Revoke(now, "10.0.0.1", "new-hash");

        token.IsActive(now).Should().BeFalse();
        token.RevokedByIp.Should().Be("10.0.0.1");
        token.ReplacedByTokenHash.Should().Be("new-hash");
    }

    [Fact]
    public void Revoke_WhenAlreadyRevoked_ThrowsDomainValidationException()
    {
        var now = DateTime.UtcNow;
        var token = RefreshToken.Issue(Guid.NewGuid(), "hash", now.AddDays(30), null);
        token.Revoke(now, null);

        var act = () => token.Revoke(now, null);

        act.Should().Throw<DomainValidationException>();
    }
}
