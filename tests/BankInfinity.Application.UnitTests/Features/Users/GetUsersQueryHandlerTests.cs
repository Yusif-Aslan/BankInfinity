// tests/BankInfinity.Application.UnitTests/Features/Users/GetUsersQueryHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Queries.GetUsers;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class GetUsersQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();

    private GetUsersQueryHandler CreateHandler() => new(_userRepository, _currentUser);

    [Fact]
    public async Task Handle_AdminCaller_ReturnsPagedUsers()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        _currentUser.IsInRole(UserRole.Admin).Returns(true);
        _userRepository.GetPagedAsync(Arg.Any<PaginationRequest>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<User>([user], 1, 20, 1));

        var result = await CreateHandler().Handle(new GetUsersQuery(new PaginationRequest(1, 20)), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Items.Should().ContainSingle();
        result.Value.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Handle_NonAdminCaller_ReturnsForbidden()
    {
        _currentUser.IsInRole(UserRole.Admin).Returns(false);

        var result = await CreateHandler().Handle(new GetUsersQuery(new PaginationRequest(1, 20)), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Forbidden);
    }
}
