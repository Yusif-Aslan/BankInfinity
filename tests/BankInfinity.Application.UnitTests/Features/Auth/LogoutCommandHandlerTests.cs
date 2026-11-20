// tests/BankInfinity.Application.UnitTests/Features/Auth/LogoutCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Features.Auth.Commands.Logout;
using RefreshTokenEntity = BankInfinity.Domain.Entities.RefreshToken;

namespace BankInfinity.Application.UnitTests.Features.Auth;

public class LogoutCommandHandlerTests
{
    private readonly IRefreshTokenRepository _refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
    private readonly ITokenHasher _tokenHasher = Substitute.For<ITokenHasher>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();

    public LogoutCommandHandlerTests() => _dateTimeProvider.UtcNow.Returns(DateTime.UtcNow);

    private LogoutCommandHandler CreateHandler() => new(_refreshTokenRepository, _tokenHasher, _dateTimeProvider);

    [Fact]
    public async Task Handle_ActiveToken_RevokesItAndSucceeds()
    {
        var token = RefreshTokenEntity.Issue(Guid.NewGuid(), "hashed", DateTime.UtcNow.AddDays(10), null);
        _tokenHasher.Hash("raw").Returns("hashed");
        _refreshTokenRepository.GetByHashAsync("hashed", Arg.Any<CancellationToken>()).Returns(token);

        var result = await CreateHandler().Handle(new LogoutCommand("raw"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        token.RevokedAtUtc.Should().NotBeNull();
        _refreshTokenRepository.Received(1).Update(token);
    }

    [Fact]
    public async Task Handle_UnknownToken_IsForgivingAndStillSucceeds()
    {
        _tokenHasher.Hash(Arg.Any<string>()).Returns("hashed");
        _refreshTokenRepository.GetByHashAsync("hashed", Arg.Any<CancellationToken>()).Returns((RefreshTokenEntity?)null);

        var result = await CreateHandler().Handle(new LogoutCommand("raw"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_AlreadyRevokedToken_DoesNotRevokeAgain()
    {
        var token = RefreshTokenEntity.Issue(Guid.NewGuid(), "hashed", DateTime.UtcNow.AddDays(10), null);
        token.Revoke(DateTime.UtcNow.AddMinutes(-5), null);

        _tokenHasher.Hash("raw").Returns("hashed");
        _refreshTokenRepository.GetByHashAsync("hashed", Arg.Any<CancellationToken>()).Returns(token);

        var result = await CreateHandler().Handle(new LogoutCommand("raw"), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        _refreshTokenRepository.DidNotReceive().Update(Arg.Any<RefreshTokenEntity>());
    }
}
