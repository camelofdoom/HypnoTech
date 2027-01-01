using System;

namespace HypnoTech.Ecommerce.Dal.Retention;

public sealed record OrderRetentionOptions
{
    public TimeProvider Clock { get; init; } = TimeProvider.System;
    public int CancellationDays { get; init; } = 30;
    public int ShipmentMonths { get; init; } = 12;
    public int AssignmentMonths { get; init; } = 12;
    public int BatchSize { get; init; } = 100;
    // Return a UTC disposal deadline from the sale date, or null to retain.
    public Func<DateTime, DateTime?> AccountingDeadlineUtc { get; init; }
    public bool EnableWritesAfterPreview { get; init; }
    public bool RunDaily { get; init; }

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Clock);
        if (CancellationDays < 1 || ShipmentMonths < 1 || AssignmentMonths < 1 || BatchSize is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(OrderRetentionOptions));
        }
    }
}
