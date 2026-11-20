// src/BankInfinity.Application/Features/ChatAssistant/Commands/AskAssistant/AskAssistantCommandValidator.cs
using FluentValidation;

namespace BankInfinity.Application.Features.ChatAssistant.Commands.AskAssistant;

public sealed class AskAssistantCommandValidator : AbstractValidator<AskAssistantCommand>
{
    private const int MaxQuestionLength = 1000;
    private const int MaxHistoryMessages = 10;
    private const int MaxMessageContentLength = 2000;

    public AskAssistantCommandValidator()
    {
        RuleFor(x => x.Question)
            .NotEmpty().WithMessage("A question is required.")
            .MaximumLength(MaxQuestionLength)
            .WithMessage($"Question may not exceed {MaxQuestionLength} characters.");

        RuleFor(x => x.History)
            .NotNull()
            .Must(history => history.Count <= MaxHistoryMessages)
            .WithMessage($"History may not contain more than {MaxHistoryMessages} messages.");

        RuleForEach(x => x.History).ChildRules(message =>
        {
            message.RuleFor(m => m.Role)
                .Must(role => role is "user" or "assistant")
                .WithMessage("Message role must be 'user' or 'assistant'.");

            message.RuleFor(m => m.Content)
                .NotEmpty()
                .MaximumLength(MaxMessageContentLength);
        });
    }
}
