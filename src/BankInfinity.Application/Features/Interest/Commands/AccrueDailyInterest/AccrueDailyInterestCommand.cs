// src/BankInfinity.Application/Features/Interest/Commands/AccrueDailyInterest/AccrueDailyInterestCommand.cs
using BankInfinity.Application.Common.Abstractions;

namespace BankInfinity.Application.Features.Interest.Commands.AccrueDailyInterest;

/// <summary>
/// Invoked by <c>DailyInterestAccrualJob</c> (Quartz) once a day, never by a client — no
/// Idempotency-Key, and deliberately not <see cref="ITransactionalCommand"/>: due accounts are
/// processed in keyset pages of 100, each page in its own transaction that locks its rows in
/// ascending Id order (the same rule as transfers), so a failing page rolls back alone and
/// completed pages stay committed. Failed pages are retried once at the end of the run; ids that
/// still fail are left for the next day's run. <c>LastInterestAccrualUtc</c> keeps any account
/// from being credited twice on the same date.
/// </summary>
public sealed record AccrueDailyInterestCommand : ICommand;
