namespace PairExpensesAPI.Entities;

public sealed class MobileSession
{
    public Guid Id { get; set; }
    public int UserId { get; set; }
    public PairXpensesAPI.User User { get; set; } = null!;
    public required string TokenHash { get; set; }
    public string? PreviousTokenHash { get; set; }
    public DateTime ExpiresUtc { get; set; }
}
