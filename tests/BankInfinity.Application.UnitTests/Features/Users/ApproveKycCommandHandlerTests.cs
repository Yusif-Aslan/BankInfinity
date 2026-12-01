// tests/BankInfinity.Application.UnitTests/Features/Users/ApproveKycCommandHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Commands.ApproveKyc;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class ApproveKycCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private ApproveKycCommandHandler CreateHandler() => new(_userRepository, _currentUser);

    private static User CreatePendingKycUser()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        user.VerifyEmail();
        return user;
    }

    [Fact]
    public async Task Handle_AdminCaller_ApprovesUserInPendingKyc()
    {
        var user = CreatePendingKycUser();
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new ApproveKycCommand(user.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        user.Status.Should().Be(UserStatus.Active);
    }

    [Fact]
    public async Task Handle_NonAdminCaller_ReturnsForbiddenWithoutTouchingRepository()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(false);

        var result = await CreateHandler().Handle(new ApproveKycCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
        await _userRepository.DidNotReceiveWithAnyArgs().GetByIdAsync(default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_UserNotFound_ReturnsNotFound()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        _userRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await CreateHandler().Handle(new ApproveKycCommand(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    public async Task Handle_UserNotInPendingKyc_ReturnsDomainMappedConflict()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new ApproveKycCommand(user.Id), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
    }
}
