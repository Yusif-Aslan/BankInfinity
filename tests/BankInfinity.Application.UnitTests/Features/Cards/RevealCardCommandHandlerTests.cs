// tests/BankInfinity.Application.UnitTests/Features/Cards/RevealCardCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Cards;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Cards.Commands.RevealCard;
using BankInfinity.Application.Features.Cards.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Cards;

public class RevealCardCommandHandlerTests
{
    private const string Ip = "203.0.113.5";
    private const string Password = "Password123!";

    private readonly ICardRepository _cardRepository = Substitute.For<ICardRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICardAuditEventRepository _auditRepository = Substitute.For<ICardAuditEventRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IPasswordHasher _passwordHasher = Substitute.For<IPasswordHasher>();
    private readonly ICardDataProtector _cardDataProtector = Substitute.For<ICardDataProtector>();
    private readonly ICardSecurityCodeService _securityCodeService = Substitute.For<ICardSecurityCodeService>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly CardNumber _cardNumber = CardNumber.Generate("990000");

    public RevealCardCommandHandlerTests()
    {
        _clock.UtcNow.Returns(CardTestData.Now.AddDays(1));
        _passwordHasher.Verify(Password, "hash").Returns(true);
        _cardDataProtector.Unprotect(Arg.Any<byte[]>(), Arg.Any<string>()).Returns(_cardNumber);
        _securityCodeService.DeriveSecurityCode(_cardNumber, Arg.Any<int>(), Arg.Any<int>()).Returns("042");
    }

    private RevealCardCommandHandler CreateHandler() =>
        new(_cardRepository, _userRepository, _auditRepository, _unitOfWork, _passwordHasher,
            _cardDataProtector, _securityCodeService, _currentUser, _clock);

    private (User Holder, Card Card) ArrangeOwnCard()
    {
        var holder = CardTestData.Holder();
        var card = CardTestData.IssueCard(holder);

        _currentUser.UserId.Returns(holder.Id);
        _userRepository.GetByIdAsync(holder.Id, Arg.Any<CancellationToken>()).Returns(holder);
        _cardRepository.GetByIdAsync(card.Id, Arg.Any<CancellationToken>()).Returns(card);

        return (holder, card);
    }

    private Task<Result<RevealedCardDto>> RevealAsync(Guid cardId, string password = Password) =>
        CreateHandler().Handle(new RevealCardCommand(cardId, password, Ip), TestContext.Current.CancellationToken);

    private async Task ShouldHaveRecordedAsync(Card card, CardAuditAction action)
    {
        await _auditRepository.Received(1).AddAsync(
            Arg.Is<CardAuditEvent>(e =>
                e.CardId == card.Id && e.UserId == card.UserId && e.Action == action
                && e.IpAddress == Ip && e.OccurredAtUtc == CardTestData.Now.AddDays(1)),
            Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CorrectPassword_ReturnsFullDetailsAndRecordsReveal()
    {
        var (_, card) = ArrangeOwnCard();

        var result = await RevealAsync(card.Id);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Pan.Should().Be(_cardNumber.Value);
        result.Value.Cvv.Should().Be("042");
        result.Value.ExpiryMonth.Should().Be(card.ExpiryMonth);
        result.Value.ExpiryYear.Should().Be(card.ExpiryYear);
        _securityCodeService.Received(1).DeriveSecurityCode(_cardNumber, card.ExpiryMonth, card.ExpiryYear);
        await ShouldHaveRecordedAsync(card, CardAuditAction.Revealed);
    }

    [Fact]
    public async Task Handle_FrozenCard_CanStillBeRevealed()
    {
        var (_, card) = ArrangeOwnCard();
        card.Freeze();

        var result = await RevealAsync(card.Id);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WrongPassword_ReturnsInvalidCredentialsAndRecordsDenial()
    {
        var (_, card) = ArrangeOwnCard();

        var result = await RevealAsync(card.Id, "WrongPassword1!");

        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
        _cardDataProtector.DidNotReceiveWithAnyArgs().Unprotect(default!, default!);
        await ShouldHaveRecordedAsync(card, CardAuditAction.RevealDenied);
    }

    [Fact]
    public async Task Handle_LockedOutUserWithCorrectPassword_ReturnsInvalidCredentialsAndRecordsDenial()
    {
        var (holder, card) = ArrangeOwnCard();

        for (var attempt = 0; attempt < User.MaxFailedLoginAttempts; attempt++)
            holder.RegisterFailedLogin(CardTestData.Now.AddDays(1));

        var result = await RevealAsync(card.Id);

        result.Error!.Code.Should().Be(ErrorCodes.User.InvalidCredentials);
        _passwordHasher.DidNotReceiveWithAnyArgs().Verify(default!, default!);
        await ShouldHaveRecordedAsync(card, CardAuditAction.RevealDenied);
    }

    [Fact]
    public async Task Handle_TerminatedCard_ReturnsNotUsableAndRecordsDenial()
    {
        var (_, card) = ArrangeOwnCard();
        card.Terminate(CardTestData.Now);

        var result = await RevealAsync(card.Id);

        result.Error!.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be(ErrorCodes.Card.NotUsable);
        _cardDataProtector.DidNotReceiveWithAnyArgs().Unprotect(default!, default!);
        await ShouldHaveRecordedAsync(card, CardAuditAction.RevealDenied);
    }

    [Fact]
    public async Task Handle_ExpiredCard_ReturnsNotUsable()
    {
        var (_, card) = ArrangeOwnCard();
        _clock.UtcNow.Returns(new DateTime(card.ExpiryYear, card.ExpiryMonth, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1));

        var result = await RevealAsync(card.Id);

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotUsable);
    }

    [Fact]
    public async Task Handle_SomeoneElsesCard_ReturnsNotFoundWithoutAuditRow()
    {
        var (_, card) = ArrangeOwnCard();
        _currentUser.UserId.Returns(Guid.NewGuid());

        var result = await RevealAsync(card.Id);

        result.Error!.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be(ErrorCodes.Card.NotFound);
        await _auditRepository.DidNotReceive().AddAsync(Arg.Any<CardAuditEvent>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownCard_ReturnsNotFound()
    {
        ArrangeOwnCard();

        var result = await RevealAsync(Guid.NewGuid());

        result.Error!.Code.Should().Be(ErrorCodes.Card.NotFound);
    }

    [Fact]
    public void CommandAndResult_NeverPrintSecretsInToString()
    {
        var command = new RevealCardCommand(Guid.NewGuid(), Password, Ip);
        var dto = new RevealedCardDto(_cardNumber.Value, "042", 12, 2029);

        command.ToString().Should().NotContain(Password);
        dto.ToString().Should().NotContain(_cardNumber.Value).And.NotContain("042");
    }
}
