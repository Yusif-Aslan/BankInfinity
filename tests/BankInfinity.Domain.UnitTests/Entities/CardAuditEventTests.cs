// tests/BankInfinity.Domain.UnitTests/Entities/CardAuditEventTests.cs
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.Exceptions;
using FluentAssertions;

namespace BankInfinity.Domain.UnitTests.Entities;

public class CardAuditEventTests
{
    private static readonly DateTime OccurredAt = new(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Record_KeepsEveryField()
    {
        var cardId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var auditEvent = CardAuditEvent.Record(cardId, userId, CardAuditAction.RevealDenied, "203.0.113.7", OccurredAt);

        auditEvent.Id.Should().NotBeEmpty();
        auditEvent.CardId.Should().Be(cardId);
        auditEvent.UserId.Should().Be(userId);
        auditEvent.Action.Should().Be(CardAuditAction.RevealDenied);
        auditEvent.IpAddress.Should().Be("203.0.113.7");
        auditEvent.OccurredAtUtc.Should().Be(OccurredAt);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Record_WithoutAddress_StoresNull(string? ipAddress)
    {
        var auditEvent = CardAuditEvent.Record(Guid.NewGuid(), Guid.NewGuid(), CardAuditAction.Issued, ipAddress, OccurredAt);

        auditEvent.IpAddress.Should().BeNull();
    }

    [Fact]
    public void Record_WithoutCardOrUser_Throws()
    {
        var noCard = () => CardAuditEvent.Record(Guid.Empty, Guid.NewGuid(), CardAuditAction.Frozen, null, OccurredAt);
        var noUser = () => CardAuditEvent.Record(Guid.NewGuid(), Guid.Empty, CardAuditAction.Frozen, null, OccurredAt);

        noCard.Should().Throw<DomainValidationException>();
        noUser.Should().Throw<DomainValidationException>();
    }
}
