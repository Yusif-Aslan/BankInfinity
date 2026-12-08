// tests/BankInfinity.Application.UnitTests/Features/Cards/GetMyCardsQueryHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Queries.GetMyCards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class GetMyCardsQueryHandlerTests
{
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private GetMyCardsQueryHandler CreateHandler() => new(_cardRepository, _accountRepository, _currentUser);

    [Fact]
    public async Task Handle_ReturnsMaskedCardsWithTheirAccountIban()
    {
        var holder = CardTestData.Holder("Jane Doe");
        var checking = Account.Open(holder.Id, AccountType.Checking, Currency.Pln);
        var savings = Account.Open(holder.Id, AccountType.Savings, Currency.Pln);
        var first = CardTestData.IssueCard(holder, checking);
        var second = CardTestData.IssueCard(holder, savings);
        second.Freeze();

        _currentUser.UserId.Returns(holder.Id);
        _cardRepository.GetByUserIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns([first, second]);
        _accountRepository.GetByUserIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns([checking, savings]);

        var result = await CreateHandler().Handle(new GetMyCardsQuery(), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value![0].Should().BeEquivalentTo(new
        {
            first.Id,
            AccountId = checking.Id,
            Iban = checking.Iban.Value,
            first.Last4,
            first.ExpiryMonth,
            first.ExpiryYear,
            Status = CardStatus.Active,
            CardholderName = "JANE DOE"
        });
        result.Value[1].Iban.Should().Be(savings.Iban.Value);
        result.Value[1].Status.Should().Be(CardStatus.Frozen);
    }

    [Fact]
    public async Task Handle_Unauthenticated_ReturnsUnauthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await CreateHandler().Handle(new GetMyCardsQuery(), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }
}
