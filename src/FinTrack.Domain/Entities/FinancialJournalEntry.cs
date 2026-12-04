using FinTrack.Domain.Common;

namespace FinTrack.Domain.Entities;

public class FinancialJournalEntry : BaseEntity
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public Guid? GoalId { get; set; }
    public Guid? AssetId { get; set; }
}
