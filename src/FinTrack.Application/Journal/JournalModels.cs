using FluentValidation;

namespace FinTrack.Application.Journal;

public record SaveJournalRequest(string Title, string Text, Guid? GoalId, Guid? AssetId);
public record JournalResponse(Guid Id, string Title, string Text, Guid? GoalId, Guid? AssetId,
    DateTime CreatedAt, DateTime? UpdatedAt);

public class JournalValidator : AbstractValidator<SaveJournalRequest>
{
    public JournalValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Text).NotEmpty().MaximumLength(5000);
    }
}
