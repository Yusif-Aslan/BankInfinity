// src/BankInfinity.Application/Features/Auth/Commands/RequestPasswordReset/RequestPasswordResetCommandHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Exceptions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Messaging;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Messaging.IntegrationEvents;
using BankInfinity.Application.Common.Models;
using BankInfinity.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.Features.Auth.Commands.RequestPasswordReset;

public sealed class RequestPasswordResetCommandHandler(
    IUserRepository userRepository,
    IPasswordResetTokenService resetTokenService,
    IEventPublisher eventPublisher,
    IDateTimeProvider dateTimeProvider,
    ICorrelationIdAccessor correlationIdAccessor,
    ILogger<RequestPasswordResetCommandHandler> logger)
    : ICommandHandler<RequestPasswordResetCommand>
{
    private static readonly TimeSpan ResetTokenLifetime = TimeSpan.FromHours(1);

    public async Task<Result> Handle(RequestPasswordResetCommand request, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByEmailAsync(request.Email, cancellationToken).ConfigureAwait(false);

        // Unknown or closed accounts get the exact same response as real ones (no enumeration).
        if (user is null || user.Status == UserStatus.Closed)
            return Result.Success();

        var resetToken = resetTokenService.GenerateToken(
            user.Id,
            user.PasswordHash,
            dateTimeProvider.UtcNow.Add(ResetTokenLifetime));

        try
        {
            await eventPublisher.PublishAsync(new PasswordResetRequestedEvent
            {
                CorrelationId = correlationIdAccessor.CorrelationId,
                UserId = user.Id,
                Email = user.Email.Value,
                FullName = user.FullName,
                ResetToken = resetToken
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException ex)
        {
            // Still a success to the caller: surfacing a failure here would reveal the email exists.
            logger.LogError(ex, "Publishing PasswordResetRequestedEvent failed for user {UserId}", user.Id);
        }

        return Result.Success();
    }
}
