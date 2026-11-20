// src/BankInfinity.Application/Features/ChatAssistant/Dtos/ChatMessageDto.cs
namespace BankInfinity.Application.Features.ChatAssistant.Dtos;

/// <summary>Role is "user" or "assistant".</summary>
public sealed record ChatMessageDto(string Role, string Content);
