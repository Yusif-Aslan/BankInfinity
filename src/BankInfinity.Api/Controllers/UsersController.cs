// src/BankInfinity.Api/Controllers/UsersController.cs
using BankInfinity.Api.Contracts.Users;
using BankInfinity.Api.Extensions;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Commands.ApproveKyc;
using BankInfinity.Application.Features.Users.Commands.RegisterUser;
using BankInfinity.Application.Features.Users.Commands.VerifyEmail;
using BankInfinity.Application.Features.Users.Queries.GetUserById;
using BankInfinity.Application.Features.Users.Queries.GetUsers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BankInfinity.Api.Controllers;

[ApiController]
[Route("api/users")]
public sealed class UsersController(ISender sender) : ControllerBase
{
    [HttpPost("register")]
    [EnableRateLimiting(RateLimitPolicies.Register)]
    [AllowAnonymous]
    public async Task<IActionResult> Register([FromBody] RegisterUserRequest request, CancellationToken cancellationToken)
    {
        var command = new RegisterUserCommand(request.FullName, request.Email, request.Password, request.AcceptTerms);
        var result = await sender.Send(command, cancellationToken).ConfigureAwait(false);

        return result.ToActionResult();
    }

    [HttpPost("verify-email")]
    [EnableRateLimiting(RateLimitPolicies.EmailVerification)]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new VerifyEmailCommand(request.Token), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpPost("{userId:guid}/approve-kyc")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ApproveKyc(Guid userId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new ApproveKycCommand(userId), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpGet("{userId:guid}")]
    [Authorize]
    public async Task<IActionResult> GetById(Guid userId, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new GetUserByIdQuery(userId), cancellationToken).ConfigureAwait(false);
        return result.ToActionResult();
    }

    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int page,
        [FromQuery] int pageSize,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var result = await sender
            .Send(new GetUsersQuery(new PaginationRequest(page, pageSize), search), cancellationToken)
            .ConfigureAwait(false);

        return result.ToActionResult();
    }
}
