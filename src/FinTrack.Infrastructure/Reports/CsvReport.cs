namespace FinTrack.Infrastructure.Reports;

public sealed class CsvReport
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public int Month { get; init; }
    public int Year { get; init; }
    public DateTime ExpiresAt { get; init; }
    public byte[]? Content { get; set; }
    public byte[]? Signature { get; set; }
    public bool Failed { get; set; }
}
