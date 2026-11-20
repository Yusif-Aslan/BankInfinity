// tests/BankInfinity.Application.UnitTests/Features/ChatAssistant/AskAssistantCommandHandlerTests.cs
using BankInfinity.Application.Common.Interfaces.Ai;
using BankInfinity.Application.Common.Interfaces.System;
using BankInfinity.Application.Common.Models;
using BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;
using BankInfinity.Application.Features.ChatAssistant.Dtos;
using Microsoft.Extensions.Logging;

namespace BankInfinity.Application.UnitTests.Features.ChatAssistant;

public class AskAssistantCommandHandlerTests
{
    private readonly IChatAssistant _chatAssistant = Substitute.For<IChatAssistant>();
    private readonly IDateTimeProvider _dateTimeProvider = Substitute.For<IDateTimeProvider>();
    private readonly ILogger<AskAssistantCommandHandler> _logger = Substitute.For<ILogger<AskAssistantCommandHandler>>();

    public AskAssistantCommandHandlerTests() => _dateTimeProvider.UtcNow.Returns(DateTime.UtcNow);

    private AskAssistantCommandHandler CreateHandler() => new(_chatAssistant, _dateTimeProvider, _logger);

    [Fact]
    public async Task Handle_NormalResponse_ReturnsSuccessWithReply()
    {
        _chatAssistant
            .AskAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<ChatMessageDto>>(), Arg.Any<CancellationToken>())
            .Returns(new AssistantResponse("Our overdraft limit is $500 for Checking accounts.", IsFallback: false));

        var command = new AskAssistantCommand("What is the overdraft limit?", []);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        result.IsSuccess.Should().BeTrue();
        result.Value!.IsFallback.Should().BeFalse();
        result.Value.Reply.Should().Contain("overdraft");
    }

    [Fact]
    public async Task Handle_FallbackResponse_StillReturnsSuccessWithIsFallbackTrue()
    {
        _chatAssistant
            .AskAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<ChatMessageDto>>(), Arg.Any<CancellationToken>())
            .Returns(new AssistantResponse("Support is currently unavailable. Please try again shortly or contact a human agent.", IsFallback: true));

        var command = new AskAssistantCommand("What is my balance?", []);
        var result = await CreateHandler().Handle(command, TestContext.Current.CancellationToken);

        // A degraded assistant is not an API error — the user must never see a 500 for this.
        result.IsSuccess.Should().BeTrue();
        result.Value!.IsFallback.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_HistoryLongerThanTenMessages_IsCappedBeforeCallingAssistant()
    {
        var history = Enumerable.Range(0, 20)
            .Select(i => new ChatMessageDto(i % 2 == 0 ? "user" : "assistant", $"message {i}"))
            .ToList();

        _chatAssistant
            .AskAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<ChatMessageDto>>(), Arg.Any<CancellationToken>())
            .Returns(new AssistantResponse("ok", IsFallback: false));

        await CreateHandler().Handle(new AskAssistantCommand("question", history), TestContext.Current.CancellationToken);

        await _chatAssistant.Received(1).AskAsync(
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<ChatMessageDto>>(h => h.Count == 10),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_AssistantThrowsUnexpectedly_MapsToAssistantUnavailableFailure()
    {
        _chatAssistant
            .AskAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<ChatMessageDto>>(), Arg.Any<CancellationToken>())
            .Returns<Task<AssistantResponse>>(_ => throw new InvalidOperationException("misconfigured"));

        var result = await CreateHandler().Handle(new AskAssistantCommand("question", []), TestContext.Current.CancellationToken);

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be(ErrorCodes.Ai.AssistantUnavailable);
    }
}
