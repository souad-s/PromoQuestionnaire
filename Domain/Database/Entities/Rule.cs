using System.ComponentModel.DataAnnotations.Schema;

namespace PromoQ.Domain.Database.Entities;

public class Rule
{
    [Column(Order = 1)]
    public int OperandId { get; set; }
    [Column(Order = 2)]
    public string Value { get; set; } = string.Empty;
    [Column(Order = 3)]
    public int VectorId { get; set; }
    [Column(Order = 4)]
    public int RuleId { get; set; }
    [Column(Order = 5)]
    public string RuleSet { get; set; } = string.Empty;
    [Column(Order = 6)]
    public int? Tier { get; set; }
    [Column(Order = 7)]
    public string? Key { get; set; }
}