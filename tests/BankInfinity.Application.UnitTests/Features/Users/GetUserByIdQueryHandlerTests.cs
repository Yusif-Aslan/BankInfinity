// tests/BankInfinity.Application.UnitTests/Features/Users/GetUserByIdQueryHandlerTests.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Queries.GetUserById;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.ValueObjects;

namespace BankInfinity.Application.UnitTests.Features.Users;

public class GetUserByIdQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();

    private GetUserByIdQueryHandler CreateHandler() => new(_userRepository);

    [Fact]
    public async Task Handle_ExistingUser_ReturnsMappedDto()
    {
        var user = User.Register("Ada Lovelace", EmailAddress.Create("ada@example.com"), "hashed-password", TermsOfService.CurrentVersion, DateTime.UtcNow);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await CreateHandler().Handle(new GetUserByIdQuery(user.Id), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Email.Should().Be("ada@example.com");
    }

    [Fact]
    public async Task Handle_UnknownUser_ReturnsNotFound()
    {
        _userRepository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await CreateHandler().Handle(new GetUserByIdQuery(Guid.NewGuid()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.NotFound);
    }
}
