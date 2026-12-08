// tests/BankInfinity.Application.UnitTests/Features/Cards/IssueCardCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Commands.IssueCard;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class IssueCardCommandHandlerTests
{
    private const string Ip = "203.0.113.5";

    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICardAuditEventRepository _auditRepository = Substitute.For<ICardAuditEventRepository>();
    private readonly ICardNumberGenerator _cardNumberGenerator = Substitute.For<ICardNumberGenerator>();
    private readonly ICardDataProtector _cardDataProtector = Substitute.For<ICardDataProtector>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public IssueCardCommandHandlerTests()
    {
        _clock.UtcNow.Returns(CardTestData.Now);
        _cardNumberGenerator.Generate().Returns(_ => CardNumber.Generate("990000"));
        _cardDataProtector.Protect(Arg.Any<CardNumber>()).Returns(call => CardTestData.Pan(call.Arg<CardNumber>().Last4));
    }

    private IssueCardCommandHandler CreateHandler() =>
        new(_accountRepository, _userRepository, _cardRepository, _auditRepository, _cardNumberGenerator, _cardDataProtector, _currentUser, _clock);

    private (User Holder, Account Account) ArrangeOwnAccount()
    {
        var holder = CardTestData.Holder("Zoë Łukasiewicz-Østergaard");
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Pln);

        _currentUser.UserId.Returns(holder.Id);
        _userRepository.GetByIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns(holder);
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == account.Id), Arg.Any<CancellationToken>())
            .Returns([account]);

        return (holder, account);
    }

    [Fact]
    public async Task Handle_OwnerOfActiveAccount_IssuesMaskedCard()
    {
        var (holder, account) = ArrangeOwnAccount();

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.AccountId.Should().Be(account.Id);
        result.Value.Iban.Should().Be(account.Iban.Value);
        result.Value.Last4.Should().MatchRegex("^[0-9]{4}$");
        result.Value.Status.Should().Be(CardStatus.Active);
        result.Value.CardholderName.Should().Be("ZOE LUKASIEWICZ-OSTERGAARD");
        result.Value.ExpiryMonth.Should().Be(12);
        result.Value.ExpiryYear.Should().Be(2029);

        await _cardRepository.Received(1).AddAsync(
            Arg.Is<Card>(card => card.UserId == holder.Id && card.AccountId == account.Id),
            Arg.Any<CancellationToken>());
        await _auditRepository.Received(1).AddAsync(
            Arg.Is<CardAuditEvent>(e =>
                e.CardId == result.Value.Id && e.UserId == holder.Id && e.Action == CardAuditAction.Issued
                && e.IpAddress == Ip && e.OccurredAtUtc == CardTestData.Now),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Unauthenticated_ReturnsUnauthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await CreateHandler().Handle(new IssueCardCommand(Guid.NewGuid(), Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Handle_UnknownAccount_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await CreateHandler().Handle(new IssueCardCommand(Guid.NewGuid(), Ip), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Account.NotFound);
    }

    [Fact]
    public async Task Handle_SomeoneElsesAccount_ReturnsForbidden()
    {
        var (_, account) = ArrangeOwnAccount();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(ErrorCodes.Account.NotOwned);
        await _cardRepository.DidNotReceive().AddAsync(Arg.Any<Card>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FrozenAccount_ReturnsAccountNotActiveConflict()
    {
        var (_, account) = ArrangeOwnAccount();
        account.Freeze();

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Account.NotActive);
        await _cardRepository.DidNotReceive().AddAsync(Arg.Any<Card>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AccountAlreadyHasThreeCards_ReturnsLimitReached()
    {
        var (_, account) = ArrangeOwnAccount();
        _cardRepository.CountNonTerminatedByAccountIdAsync(account.Id, Arg.Any<CancellationToken>()).Returns(3);

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Card.LimitReached);
    }

    [Fact]
    public async Task Handle_GeneratedNumberAlreadyIssued_GeneratesAnother()
    {
        var (_, account) = ArrangeOwnAccount();
        _cardRepository.ExistsByPanHashAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(true, false);

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        _cardNumberGenerator.Received(2).Generate();
    }

    [Fact]
    public async Task Handle_EveryGeneratedNumberTaken_ReturnsIssueConflict()
    {
        var (_, account) = ArrangeOwnAccount();
        _cardRepository.ExistsByPanHashAsync(Arg.Any<byte[]>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await CreateHandler().Handle(new IssueCardCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.Error!.Code.Should().Be(ErrorCodes.Card.IssueConflict);
        _cardNumberGenerator.Received(5).Generate();
        await _cardRepository.DidNotReceive().AddAsync(Arg.Any<Card>(), Arg.Any<CancellationToken>());
    }
}
