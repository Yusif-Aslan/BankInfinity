// tests/BankInfinity.Application.UnitTests/Features/Cards/TerminateCardCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Commands.TerminateCard;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class TerminateCardCommandHandlerTests
{
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public TerminateCardCommandHandlerTests() => _clock.UtcNow.Returns(CardTestData.Now.AddDays(1));

    private TerminateCardCommandHandler CreateHandler() => new(_cardRepository, _currentUser, _clock);

    private Card ArrangeOwnCard()
    {
        var holder = CardTestData.Holder();
        var card = CardTestData.IssueCard(holder);

        _currentUser.UserId.Returns(holder.Id);
        _cardRepository.GetByIdAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);

        return card;
    }

    [Fact]
    public async Task Handle_OwnerTerminatesCard_SucceedsAndRecordsTime()
    {
        var card = ArrangeOwnCard();

        var result = await CreateHandler().Handle(new TerminateCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        card.Status.Should().Be(CardStatus.Terminated);
        card.TerminatedAtUtc.Should().Be(CardTestData.Now.AddDays(1));
        _cardRepository.Received(1).Update(card);
    }

    [Fact]
    public async Task Handle_AlreadyTerminated_ReturnsInvalidState()
    {
        var card = ArrangeOwnCard();
        card.Terminate(CardTestData.Now);

        var result = await CreateHandler().Handle(new TerminateCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.InvalidState);
        card.TerminatedAtUtc.Should().Be(CardTestData.Now);
    }

    [Fact]
    public async Task Handle_SomeoneElsesCard_ReturnsForbidden()
    {
        var card = ArrangeOwnCard();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(new TerminateCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        card.Status.Should().Be(CardStatus.Active);
    }
}
