using System.ComponentModel.DataAnnotations;

namespace PairExpensesAPI.Entities;

public sealed class PairSetting
{
    [Key]
    public required string PairRole { get; set; }
    public int UserId { get; set; }
    public int Percentage { get; set; }
}
