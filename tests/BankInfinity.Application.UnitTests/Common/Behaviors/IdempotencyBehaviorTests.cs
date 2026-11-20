// tests/BankInfinity.Application.UnitTests/Common/Behaviors/IdempotencyBehaviorTests.cs
using System.Text.Json;
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Common.Behaviors;
using BankInfinity.Application.Common.Interfaces.Identity;
using BankInfinity.Application.Common.Interfaces.Persistence;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Common.Behaviors;

public class IdempotencyBehaviorTests
{
    // Must be public: NSubstitute/Castle DynamicProxy generates a proxy for
    // ILogger<IdempotencyBehavior<TCommand, Result>> in a separate dynamic assembly, which
    // closes over this type and needs it visible outside the test assembly ("internal" alone
    // isn't enough without an InternalsVisibleTo entry for the dynamic proxy assembly).
    public sealed record PlainCommand;

    public sealed record IdempotentCommand(string IdempotencyKey) : IIdempotentCommand;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly IIdempotencyKeyStore _store = Substitute.For<IIdempotencyKeyStore>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<IdempotencyBehavior<IdempotentCommand, Result>> _logger =
        Substitute.For<ILogger<IdempotencyBehavior<IdempotentCommand, Result>>>();

    private IdempotencyBehavior<IdempotentCommand, Result> CreateBehavior() =>
        new(_store, _currentUser, _dateTimeProvider, _logger);

    [Fact]
    public async Task Handle_NonIdempotentCommand_PassesThroughUntouched()
    {
        var behavior = new IdempotencyBehavior<PlainCommand, Result>(
            _store, _currentUser, _dateTimeProvider, Substitute.For<ILogger<IdempotencyBehavior<PlainCommand, Result>>>());

        var result = await behavior.Handle(new PlainCommand(), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        await _store.DidNotReceiveWithAnyArgs().TryClaimAsync(default!, default, default!, default!, default, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_MissingKey_ReturnsValidationFailure()
    {
        var behavior = CreateBehavior();

        var result = await behavior.Handle(new IdempotentCommand(""), () => Task.FromResult(Result.Success()), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Idempotency.KeyMissing);
    }

    [Fact]
    public async Task Handle_ClaimedStatus_RunsHandlerAndCompletesClaim()
    {
        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.Claimed, null));

        var behavior = CreateBehavior();
        var handlerCalled = false;

        var result = await behavior.Handle(
            new IdempotentCommand("key-1"),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success());
            },
            TestContext.Current.CancellationToken);

        handlerCalled.Should().BeTrue();
        result.IsSuccess.Should().BeTrue();
        await _store.Received(1).CompleteAsync("key-1", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AlreadyCompleted_ReplaysCachedResponseWithoutCallingHandler()
    {
        var cachedPayload = JsonSerializer.Serialize(Result.Success(), SerializerOptions);

        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.AlreadyCompleted, cachedPayload));

        var behavior = CreateBehavior();
        var handlerCalled = false;

        var result = await behavior.Handle(
            new IdempotentCommand("key-1"),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success());
            },
            TestContext.Current.CancellationToken);

        handlerCalled.Should().BeFalse();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_InFlight_ReturnsConflictWithoutCallingHandler()
    {
        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.InFlight, null));

        var behavior = CreateBehavior();
        var handlerCalled = false;

        var result = await behavior.Handle(
            new IdempotentCommand("key-1"),
            () =>
            {
                handlerCalled = true;
                return Task.FromResult(Result.Success());
            },
            TestContext.Current.CancellationToken);

        handlerCalled.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Idempotency.RequestInFlight);
    }

    [Fact]
    public async Task Handle_PayloadMismatch_ReturnsConflictWithoutCallingHandler()
    {
        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.PayloadMismatch, null));

        var behavior = CreateBehavior();

        var result = await behavior.Handle(
            new IdempotentCommand("key-1"),
            () => Task.FromResult(Result.Success()),
            TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Idempotency.PayloadMismatch);
    }

    [Fact]
    public async Task Handle_HandlerReturnsFailure_ReleasesClaimAndDoesNotCache()
    {
        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.Claimed, null));

        var behavior = CreateBehavior();
        var failure = Result.Failure(Error.Failure("test.failed", "boom"));

        var result = await behavior.Handle(new IdempotentCommand("key-1"), () => Task.FromResult(failure), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        await _store.Received(1).ReleaseAsync("key-1", Arg.Any<CancellationToken>());
        await _store.DidNotReceiveWithAnyArgs().CompleteAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Handle_HandlerThrows_ReleasesClaimAndRethrows()
    {
        _store.TryClaimAsync(Arg.Any<string>(), Arg.Any<Guid?>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyClaim(IdempotencyClaimStatus.Claimed, null));

        var behavior = CreateBehavior();

        Func<Task> act = async () => await behavior.Handle(
            new IdempotentCommand("key-1"),
            () => throw new InvalidOperationException("boom"),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
        await _store.Received(1).ReleaseAsync("key-1", Arg.Any<CancellationToken>());
    }
}
