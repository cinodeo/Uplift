namespace Uplift.API.Models;

public class GardenItem
{
    public required string Code { get; init; }
    public required string Slot { get; init; }
    public int PricePaid { get; init; }
    public DateTime PurchasedAt { get; init; }
    public bool Equipped { get; set; }
}
