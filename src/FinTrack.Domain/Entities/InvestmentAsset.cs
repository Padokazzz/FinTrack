using FinTrack.Domain.Common;

namespace FinTrack.Domain.Entities;

public enum AssetClass
{
    Cryptocurrency = 1,
    BrazilianStock,
    InternationalStock,
    Etf,
    Bdr,
    Fii,
    Fund,
    FixedIncome,
    Treasury,
    Cdb,
    Lci,
    Lca,
    Other
}

public enum InvestmentMovementKind
{
    Purchase = 1,
    Contribution,
    Sale,
    Redemption
}

public class InvestmentAsset : BaseEntity
{
    public Guid UserId { get; set; }
    public string Name { get; set; } = "";
    public string Symbol { get; set; } = "";
    public AssetClass Class { get; set; }
    public string Currency { get; set; } = "";
    public uint Version { get; set; }
    public ICollection<InvestmentMovement> Movements { get; set; } = [];
}

public class InvestmentMovement : BaseEntity
{
    public Guid AssetId { get; set; }
    public Guid RequestId { get; set; }
    public InvestmentMovementKind Kind { get; set; }
    public DateOnly Date { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Fees { get; set; }
    public DateTime? ReversedAt { get; set; }
}
