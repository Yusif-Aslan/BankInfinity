// tests/BankInfinity.Application.UnitTests/Features/Cards/FreezeCardCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Commands.FreezeCard;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class FreezeCardCommandHandlerTests
{
    private const string Ip = "203.0.113.5";

    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICardAuditEventRepository _auditRepository = Substitute.For<ICardAuditEventRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public FreezeCardCommandHandlerTests() => _clock.UtcNow.Returns(CardTestData.Now);

    private FreezeCardCommandHandler CreateHandler() => new(_cardRepository, _auditRepository, _currentUser, _clock);

    private Card ArrangeOwnCard()
    {
        var holder = CardTestData.Holder();
        var card = CardTestData.IssueCard(holder);

        _currentUser.UserId.Returns(holder.Id);
        _cardRepository.GetForUpdateAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);

        return card;
    }

    [Fact]
    public async Task Handle_OwnerFreezesActiveCard_Succeeds()
    {
        var card = ArrangeOwnCard();

        var result = await CreateHandler().Handle(new FreezeCardCommand(card.Id, Ip), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        card.Status.Should().Be(CardStatus.Frozen);
        _cardRepository.Received(1).Update(card);
        await _auditRepository.Received(1).AddAsync(
            Arg.Is<CardAuditEvent>(e =>
                e.CardId == card.Id && e.UserId == card.UserId && e.Action == CardAuditAction.Frozen
                && e.IpAddress == Ip && e.OccurredAtUtc == CardTestData.Now),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AlreadyFrozen_ReturnsInvalidState()
    {
        var card = ArrangeOwnCard();
        card.Freeze();

        var result = await CreateHandler().Handle(new FreezeCardCommand(card.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Card.InvalidState);
        await _auditRepository.DidNotReceive().AddAsync(Arg.Any<CardAuditEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SomeoneElsesCard_ReturnsForbidden()
    {
        var card = ArrangeOwnCard();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(new FreezeCardCommand(card.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotOwned);
        card.Status.Should().Be(CardStatus.Active);
    }

    [Fact]
    public async Task Handle_UnknownCard_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(new FreezeCardCommand(Guid.NewGuid(), Ip), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotFound);
    }
}
