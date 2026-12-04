using FinTrack.Domain.Common;

namespace FinTrack.Domain.Entities;

public class InvestmentManualPrice : BaseEntity
{
    public Guid AssetId { get; set; }
    public DateOnly AsOf { get; set; }
    public decimal UnitPrice { get; set; }
}
