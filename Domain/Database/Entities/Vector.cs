namespace PromoQ.Domain.Database.Entities;

public class Vector
{
    public int VectorId { get; set; }
    public string VectorName { get; set; } = string.Empty;
    public int? ValueType { get; set; }
    public bool Depricated { get; set; }
    public string? Description { get; set; }
    public bool IsKeyed { get; set; }
}