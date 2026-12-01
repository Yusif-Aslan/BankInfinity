// tests/BankInfinity.Application.UnitTests/Features/Auth/RefreshTokenCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Auth.Commands.RefreshToken;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using RefreshTokenEntity = BankInfinity.Domain.Entities.RefreshToken;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class RefreshTokenCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly ITokenHasher _tokenHasher = Substitute.For<ITokenHasher>();
    private readonly IJwtTokenGenerator _jwtTokenGenerator = Substitute.For<IJwtTokenGenerator>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<RefreshTokenCommandHandler> _logger = Substitute.For<ILogger<RefreshTokenCommandHandler>>();

    private static readonly DateTime UtcNow = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    public RefreshTokenCommandHandlerTests() => _dateTimeProvider.UtcNow.Returns(UtcNow);

    private RefreshTokenCommandHandler CreateHandler() =>
        new(_userRepository, _refreshTokenRepository, _tokenHasher, _jwtTokenGenerator, _unitOfWork, _dateTimeProvider, _logger);

    private static User CreateActiveUser()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail();
        user.ApproveKyc();
        return user;
    }

    [Fact]
    public async Task Handle_ValidActiveToken_RotatesAndReturnsNewTokens()
    {
        var user = CreateActiveUser();
        var existing = RefreshTokenEntity.Issue(user.Id, "hashed-old", UtcNow.AddDays(10), "127.0.0.1");

        _tokenHasher.Hash("raw-old").Returns("hashed-old");
        _refreshTokenRepository.GetByHashAsync("hashed-old", Arg.Any<CancellationToken>()).Returns(existing);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _jwtTokenGenerator.GenerateAccessToken(user).Returns(new GeneratedAccessToken("new-access", UtcNow.AddMinutes(15)));
        _jwtTokenGenerator.GenerateRefreshToken().Returns(new GeneratedRefreshToken("raw-new", "hashed-new", UtcNow.AddDays(30)));

        var command = new RefreshTokenCommand("raw-old", "127.0.0.1");
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.RefreshToken.Should().Be("raw-new");
        existing.RevokedAtUtc.Should().NotBeNull();
        existing.ReplacedByTokenHash.Should().Be("hashed-new");
        await _refreshTokenRepository.Received(1).AddAsync(Arg.Any<RefreshTokenEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownToken_ReturnsUnauthorized()
    {
        _tokenHasher.Hash(Arg.Any<string>()).Returns("hashed");
        _refreshTokenRepository.GetByHashAsync("hashed", Arg.Any<CancellationToken>()).Returns((RefreshTokenEntity?)null);

        var result = await CreateHandler().Handle(new RefreshTokenCommand("raw", null), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Handle_AlreadyRevokedToken_DetectsReuseAndRevokesEntireFamily()
    {
        var user = CreateActiveUser();
        var existing = RefreshTokenEntity.Issue(user.Id, "hashed-old", UtcNow.AddDays(10), null);
        existing.Revoke(UtcNow.AddHours(-1), null);

        _tokenHasher.Hash("raw-old").Returns("hashed-old");
        _refreshTokenRepository.GetByHashAsync("hashed-old", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await CreateHandler().Handle(new RefreshTokenCommand("raw-old", "10.0.0.1"), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
        await _refreshTokenRepository.Received(1).RevokeAllForUserAsync(user.Id, "10.0.0.1", Arg.Any<CancellationToken>());

        // The revocation must actually persist despite the failure result: RefreshTokenCommand
        // deliberately isn't ITransactionalCommand (see RefreshTokenCommand.cs), so nothing else
        // will save these changes.
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExpiredToken_ReturnsUnauthorized()
    {
        var user = CreateActiveUser();
        var existing = RefreshTokenEntity.Issue(user.Id, "hashed-old", UtcNow.AddDays(-1), null);

        _tokenHasher.Hash("raw-old").Returns("hashed-old");
        _refreshTokenRepository.GetByHashAsync("hashed-old", Arg.Any<CancellationToken>()).Returns(existing);

        var result = await CreateHandler().Handle(new RefreshTokenCommand("raw-old", null), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Unauthorized);
    }
}
