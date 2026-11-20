// src/BankInfinity.Application/Features/Users/Queries/GetUsers/GetUsersQueryValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.Users.Queries.GetUsers;

public sealed class GetUsersQueryValidator : AbstractValidator<GetUsersQuery>
{
    public const int MaxSearchLength = 100;

    public GetUsersQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(MaxSearchLength);
    }
}
