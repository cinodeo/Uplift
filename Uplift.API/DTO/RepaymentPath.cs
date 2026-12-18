using System.ComponentModel.DataAnnotations;

namespace Uplift.API.DTOs;

public record RepaymentPath(bool Manual, Guid[] Order, Guid[] Review, Guid[] Urgent);

public sealed class PriorityRequest : IValidatableObject
{
    public required bool ExpectedManual { get; init; }
    [Required]
    public required Guid[] ExpectedOrder { get; init; }
    [Required]
    public required Guid[] Order { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext context)
    {
        foreach (var ids in new[] { ExpectedOrder, Order })
            if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
                yield return new("Use distinct nonempty debt IDs.");
        if (Order.Length > 0 && !Order.ToHashSet().SetEquals(ExpectedOrder))
            yield return new("Include every ranked debt once or send an empty order to reset.");
    }
}
