// src/BankInfinity.Application/Features/Users/Commands/RegisterUser/RegisterUserCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Constants;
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

namespace BankInfinity.Application.Features.Users.Commands.RegisterUser;

public sealed class RegisterUserCommandHandler(
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IEventPublisher eventPublisher,
    IPasswordHasher passwordHasher,
    IDateTimeProvider dateTimeProvider,
    ICorrelationIdAccessor correlationIdAccessor)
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

        await eventPublisher.PublishAsync(new UserRegisteredEvent
        {
            CorrelationId = correlationIdAccessor.CorrelationId,
            UserId = user.Id,
            Email = user.Email.Value,
            FullName = user.FullName,
            ExpiresAtUtc = dateTimeProvider.UtcNow.Add(VerificationTokenLifetime)
        }, cancellationToken).ConfigureAwait(false);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new RegisterUserResultDto(user.Id, user.Email.Value));
    }
}
