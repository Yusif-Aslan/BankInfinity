// src/BankInfinity.Application/Features/Transactions/Queries/GetTransactionHistory/GetTransactionHistoryQueryHandler.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.Transactions.Dtos;
using BankInfinity.Domain.Enums;

namespace BankInfinity.Application.Features.Transactions.Queries.GetTransactionHistory;

public sealed class GetTransactionHistoryQueryHandler(
    IAccountRepository accountRepository,
    ITransactionRepository transactionRepository,
    ICardRepository cardRepository,
    ICurrentUserService currentUser)
    : IQueryHandler<GetTransactionHistoryQuery, CursorPagedResult<TransactionDto>>
{
    public async Task<Result<CursorPagedResult<TransactionDto>>> Handle(
        GetTransactionHistoryQuery request,
        CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } callerId)
        {
            return Result.Failure<CursorPagedResult<TransactionDto>>(
                Error.Unauthorized(ErrorCodes.Common.Unauthorized, "Authentication is required."));
        }

        var isOwned = await accountRepository
            .IsOwnedByAsync(request.AccountId, callerId, cancellationToken)
            .ConfigureAwait(false);

        if (!isOwned && !currentUser.IsInRole(UserRole.Admin))
        {
            return Result.Failure<CursorPagedResult<TransactionDto>>(
                Error.Forbidden(ErrorCodes.Account.NotOwned, "You do not own this account."));
        }

        var cursorPosition = request.Cursor.Decode();

        var (items, hasMore) = await transactionRepository
            .GetHistoryPageAsync(request.AccountId, cursorPosition, request.Cursor.NormalizedLimit, cancellationToken)
            .ConfigureAwait(false);

        var cardIds = items.Where(t => t.CardId is not null).Select(t => t.CardId!.Value).Distinct().ToList();

        var last4ByCardId = cardIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await cardRepository.GetLast4ByIdsAsync(cardIds, cancellationToken).ConfigureAwait(false);

        var dtos = items
            .Select(t => TransactionDto.FromEntity(
                t,
                t.CardId is { } cardId ? last4ByCardId.GetValueOrDefault(cardId) : null))
            .ToList();

        string? nextCursor = null;

        if (hasMore && items.Count > 0)
        {
            var last = items[^1];
            nextCursor = new CursorPosition(last.CreatedAtUtc, last.Id).Encode();
        }

        return Result.Success(new CursorPagedResult<TransactionDto>(dtos, nextCursor, hasMore));
    }
}
