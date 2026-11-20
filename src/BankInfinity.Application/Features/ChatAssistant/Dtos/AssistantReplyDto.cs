// src/BankInfinity.Application/Features/ChatAssistant/Dtos/AssistantReplyDto.cs
namespace BankInfinity.Application.Features.ChatAssistant.Dtos;

public sealed record AssistantReplyDto(string Reply, bool IsFallback, DateTime RespondedAtUtc);
