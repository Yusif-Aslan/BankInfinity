// src/BankInfinity.Application/Features/ChatAssistant/Commands/AskAssistant/AskAssistantCommand.cs
using BankInfinity.Application.Common.Abstractions;
using BankInfinity.Application.Features.ChatAssistant.Dtos;

namespace BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;

/// <summary>No Idempotency-Key required — this endpoint moves no money.</summary>
public sealed record AskAssistantCommand(string Question, IReadOnlyList<ChatMessageDto> History)
    : ICommand<AssistantReplyDto>;
