namespace PromoQ.Domain.Database.Entities;

public class Promotion
{
    public int PromotionId { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime DateCreated { get; set; }
    public DateTime DateUpdated { get; set; }
    public int Status { get; set; }
    public string? RuleSet { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TypeId { get; set; }
    public string? TermsAndConditions { get; set; }
    public string? Description { get; set; }
    public decimal? Amount { get; set; }
}