// tests/BankInfinity.Application.UnitTests/Features/Accounts/CloseAccountCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Accounts.Commands.CloseAccount;
using BankInfinity.Application.UnitTests.Features.Cards;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Accounts;

public class CloseAccountCommandHandlerTests
{
    private const string Ip = "203.0.113.5";
    private static readonly DateTime Now = new(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);

    private readonly IAccountRepository _accountRepository = Substitute.For<IAccountRepository>();
    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly ICardAuditEventRepository _auditRepository = Substitute.For<ICardAuditEventRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public CloseAccountCommandHandlerTests() => _clock.UtcNow.Returns(Now);

    private CloseAccountCommandHandler CreateHandler() => new(_accountRepository, _cardRepository, _auditRepository, _currentUser, _clock);

    private void ArrangeLockedAccount(Account account) =>
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Is<IReadOnlyCollection<Guid>>(ids => ids.Single() == account.Id), Arg.Any<CancellationToken>())
            .Returns([account]);

    [Fact]
    public async Task Handle_OwnerClosesZeroBalanceAccount_Succeeds()
    {
        var ownerId = Guid.NewGuid();
        var account = Account.Open(ownerId, AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(ownerId);
        ArrangeLockedAccount(account);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        account.Status.Should().Be(AccountStatus.Closed);
    }

    [Fact]
    public async Task Handle_AccountWithCards_TerminatesEveryNonTerminatedCard()
    {
        var holder = CardTestData.Holder();
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Usd);
        var active = CardTestData.IssueCard(holder, account);
        var frozen = CardTestData.IssueCard(holder, account);
        frozen.Freeze();

        _currentUser.UserId.Returns(holder.Id);
        ArrangeLockedAccount(account);
        _cardRepository.GetNonTerminatedByAccountIdForUpdateAsync(account.Id, Arg.Any<CancellationToken>()).Returns([active, frozen]);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        Received.InOrder(() =>
        {
            _accountRepository.GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>());
            _cardRepository.GetNonTerminatedByAccountIdForUpdateAsync(account.Id, Arg.Any<CancellationToken>());
        });
        new[] { active, frozen }.Should().AllSatisfy(card =>
        {
            card.Status.Should().Be(CardStatus.Terminated);
            card.TerminatedAtUtc.Should().Be(Now);
        });
        _cardRepository.Received(1).Update(active);
        _cardRepository.Received(1).Update(frozen);

        foreach (var card in new[] { active, frozen })
        {
            await _auditRepository.Received(1).AddAsync(
                Arg.Is<CardAuditEvent>(e =>
                    e.CardId == card.Id && e.UserId == holder.Id && e.Action == CardAuditAction.Terminated
                    && e.IpAddress == Ip && e.OccurredAtUtc == Now),
                Arg.Any<CancellationToken>());
        }
    }

    [Fact]
    public async Task Handle_NonZeroBalance_ReturnsDomainMappedValidationErrorAndLeavesCardsActive()
    {
        var holder = CardTestData.Holder();
        var account = Account.Open(holder.Id, AccountType.Checking, Currency.Usd);
        account.Credit(Money.Create(10m, Currency.Usd), "seed", null, TransactionType.Deposit);
        var card = CardTestData.IssueCard(holder, account);

        _currentUser.UserId.Returns(holder.Id);
        ArrangeLockedAccount(account);
        _cardRepository.GetNonTerminatedByAccountIdForUpdateAsync(account.Id, Arg.Any<CancellationToken>()).Returns([card]);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        card.Status.Should().Be(CardStatus.Active);
        await _auditRepository.DidNotReceive().AddAsync(Arg.Any<CardAuditEvent>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NonOwnerNonAdmin_ReturnsForbidden()
    {
        var account = Account.Open(Guid.NewGuid(), AccountType.Checking, Currency.Usd);

        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsInRole(UserRole.Admin).Returns(false);
        ArrangeLockedAccount(account);

        var result = await CreateHandler().Handle(new CloseAccountCommand(account.Id, Ip), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }

    [Fact]
    public async Task Handle_UnknownAccount_ReturnsNotFound()
    {
        _currentUser.UserId.Returns(Guid.NewGuid());
        _accountRepository
            .GetForUpdateOrderedAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await CreateHandler().Handle(new CloseAccountCommand(Guid.NewGuid(), Ip), TestContext.Current.CancellationToken);

        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }
}
