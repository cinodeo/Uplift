using System.ComponentModel.DataAnnotations;

namespace Uplift.API.DTOs;

public record Flower(Guid DebtId, string CreditorName, int? Sequence, DateOnly Date,
    string Species, decimal? PaidPercent, bool Settled);
public record Accessory(string Code, string Name, string Slot, int Price, bool Owned = false, bool Equipped = false);
public record Garden(long Earned, long Spent, long Available, long Pending, int PerSettlement,
    IReadOnlyList<Accessory> Items, IReadOnlyList<Flower> Flowers);

public sealed class ShopRequest
{
    [Required, RegularExpression(@"^(buy|wear|remove)\z")]
    public required string Action { get; init; }
}
