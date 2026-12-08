// tests/BankInfinity.Application.UnitTests/Features/Cards/UnfreezeCardCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Commands.UnfreezeCard;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class UnfreezeCardCommandHandlerTests
{
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private UnfreezeCardCommandHandler CreateHandler() => new(_cardRepository, _currentUser);

    private Card ArrangeOwnCard()
    {
        var holder = CardTestData.Holder();
        var card = CardTestData.IssueCard(holder);

        _currentUser.UserId.Returns(holder.Id);
        _cardRepository.GetByIdAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);

        return card;
    }

    [Fact]
    public async Task Handle_OwnerUnfreezesFrozenCard_Succeeds()
    {
        var card = ArrangeOwnCard();
        card.Freeze();

        var result = await CreateHandler().Handle(new UnfreezeCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        card.Status.Should().Be(CardStatus.Active);
        _cardRepository.Received(1).Update(card);
    }

    [Fact]
    public async Task Handle_TerminatedCard_ReturnsInvalidState()
    {
        var card = ArrangeOwnCard();
        card.Terminate(CardTestData.Now);

        var result = await CreateHandler().Handle(new UnfreezeCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.InvalidState);
        card.Status.Should().Be(CardStatus.Terminated);
    }

    [Fact]
    public async Task Handle_SomeoneElsesCard_ReturnsForbidden()
    {
        var card = ArrangeOwnCard();
        card.Freeze();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(new UnfreezeCardCommand(card.Id), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotOwned);
        card.Status.Should().Be(CardStatus.Frozen);
    }
}
