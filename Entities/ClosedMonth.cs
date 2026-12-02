using Microsoft.EntityFrameworkCore;

namespace PairExpensesAPI.Entities;

[PrimaryKey(nameof(PairRole), nameof(Month))]
public class ClosedMonth
{
    public required string PairRole { get; set; }
    public required string Month { get; set; }
    public required string ReportJson { get; set; }
    public string? EntriesJson { get; set; }
    public DateTime ClosedAtUtc { get; set; }
}
