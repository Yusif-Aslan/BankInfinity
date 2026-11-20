// src/BankInfinity.Application/Features/Interest/Commands/AccrueDailyInterest/AccrueDailyInterestCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;

/// <summary>
/// Invoked by <c>DailyInterestAccrualJob</c> (Quartz), never by a client — no Idempotency-Key,
/// and deliberately not <see cref="ITransactionalCommand"/>: the handler commits per batch
/// itself so a mid-run failure doesn't lose completed work.
/// </summary>
public sealed record AccrueDailyInterestCommand : ICommand;
