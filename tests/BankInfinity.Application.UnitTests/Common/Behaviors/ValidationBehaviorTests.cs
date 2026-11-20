// tests/BankInfinity.Application.UnitTests/Common/Behaviors/ValidationBehaviorTests.cs
using BankInfinity.Application.Common.Behaviors;
using BankInfinity.Application.Common.Models;
using FluentValidation;
using MediatR;

namespace BankInfinity.Application.UnitTests.Common.Behaviors;

public class ValidationBehaviorTests
{
    private sealed record TestCommand(string Value);

    private sealed class TestCommandValidator : AbstractValidator<TestCommand>
    {
        public TestCommandValidator() => RuleFor(x => x.Value).NotEmpty();
    }

    [Fact]
    public async Task Handle_NoValidatorsRegistered_CallsNext()
    {
        var behavior = new ValidationBehavior<TestCommand, Result>([]);
        var nextCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            nextCalled = true;
            return Task.FromResult(Result.Success());
        };

        var result = await behavior.Handle(new TestCommand(""), next, TestContext.Current.CancellationToken);

        nextCalled.Should().BeTrue();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ValidRequest_CallsNext()
    {
        var behavior = new ValidationBehavior<TestCommand, Result>([new TestCommandValidator()]);
        RequestHandlerDelegate<Result> next = () => Task.FromResult(Result.Success());

        var result = await behavior.Handle(new TestCommand("ok"), next, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_InvalidRequest_NeverCallsNextAndReturnsValidationError()
    {
        var behavior = new ValidationBehavior<TestCommand, Result>([new TestCommandValidator()]);
        var nextCalled = false;
        RequestHandlerDelegate<Result> next = () =>
        {
            nextCalled = true;
            return Task.FromResult(Result.Success());
        };

        var result = await behavior.Handle(new TestCommand(""), next, TestContext.Current.CancellationToken);

        nextCalled.Should().BeFalse();
        result.IsFailure.Should().BeTrue();
        result.Error!.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Handle_InvalidRequest_WithGenericResponseType_ReturnsFailureOfCorrectType()
    {
        var behavior = new ValidationBehavior<TestCommand, Result<string>>([new TestCommandValidator()]);
        RequestHandlerDelegate<Result<string>> next = () => Task.FromResult(Result.Success("value"));

        var result = await behavior.Handle(new TestCommand(""), next, TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Should().BeOfType<Result<string>>();
    }
}
