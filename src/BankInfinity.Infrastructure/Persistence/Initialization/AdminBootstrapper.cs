// src/BankInfinity.Infrastructure/Persistence/Initialization/AdminBootstrapper.cs
using BankInfinity.Application.Common.Constants;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Domain.Entities;
using BankInfinity.Domain.Enums;
using BankInfinity.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankInfinity.Infrastructure.Persistence.Initialization;

/// <summary>
/// Gives a fresh environment someone who can sign in and approve KYC. Runs on every start and
/// only ever creates; an existing user with the configured email is left exactly as it is.
/// </summary>
public sealed class AdminBootstrapper(
    BankInfinityDbContext dbContext,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IDateTimeProvider clock,
    IOptions<BootstrapOptions> options,
    ILogger<AdminBootstrapper> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.IsAdminConfigured)
            return;

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        await DatabaseInitializationLock.AcquireAsync(dbContext, cancellationToken).ConfigureAwait(false);

        var existing = await userRepository.GetByEmailAsync(settings.AdminEmail, cancellationToken).ConfigureAwait(false);

        if (existing is not null)
        {
            if (existing.Role != UserRole.Admin)
            {
                logger.LogWarning(
                    "The configured bootstrap administrator email belongs to user {UserId}, who is not an administrator; the user was left unchanged",
                    existing.Id);
            }

            return;
        }

        var administrator = User.CreateAdministrator(
            settings.AdminFullName,
            EmailAddress.Create(settings.AdminEmail),
            passwordHasher.Hash(settings.AdminPassword),
            TermsOfService.CurrentVersion,
            clock.UtcNow);

        await userRepository.AddAsync(administrator, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        logger.LogInformation("Bootstrap administrator {UserId} created", administrator.Id);
    }
}
