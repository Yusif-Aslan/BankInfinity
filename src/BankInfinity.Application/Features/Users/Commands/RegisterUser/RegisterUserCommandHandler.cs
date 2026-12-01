// src/BankInfinity.Application/Features/Users/Commands/RegisterUser/RegisterUserCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Extensions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Users.Dtos;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Exceptions;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.Users.Commands.RegisterUser;

public sealed class RegisterUserCommandHandler(
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IPasswordHasher passwordHasher,
    IEmailVerificationTokenService verificationTokenService,
    IDateTimeProvider dateTimeProvider,
    ICorrelationIdAccessor correlationIdAccessor,
    ILogger<RegisterUserCommandHandler> logger)
    : ICommandHandler<RegisterUserCommand, RegisterUserResultDto>
{
    private static readonly TimeSpan VerificationTokenLifetime = TimeSpan.FromHours(24);

    public async Task<Result<RegisterUserResultDto>> Handle(
        RegisterUserCommand request,
        CancellationToken cancellationToken)
    {
        if (await userRepository.EmailExistsAsync(request.Email, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<RegisterUserResultDto>(
                Error.Conflict(ErrorCodes.User.EmailAlreadyUsed, "An account with this email already exists."));
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        User user;

        try
        {
            var email = EmailAddress.Create(request.Email);
            var passwordHash = passwordHasher.Hash(request.Password);
            user = User.Register(request.FullName, email, passwordHash, TermsOfService.CurrentVersion, dateTimeProvider.UtcNow);
        }
        catch (DomainException domainException)
        {
            await transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure<RegisterUserResultDto>(domainException.ToError());
        }

        await userRepository.AddAsync(user, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        var verificationToken = verificationTokenService.GenerateToken(
            user.Id,
            dateTimeProvider.UtcNow.Add(VerificationTokenLifetime));

        try
        {
            await eventPublisher.PublishAsync(new UserRegisteredEvent
            {
                CorrelationId = correlationIdAccessor.CorrelationId,
                UserId = user.Id,
                Email = user.Email.Value,
                FullName = user.FullName,
                VerificationCode = verificationToken
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException ex)
        {
            // The account is already durable — a broker outage degrades the verification
            // email, it must not fail registration itself.
            logger.LogError(ex, "User {UserId} registered but publishing UserRegisteredEvent failed", user.Id);
        }

        return Result.Success(new RegisterUserResultDto(user.Id, user.Email.Value));
    }
}
