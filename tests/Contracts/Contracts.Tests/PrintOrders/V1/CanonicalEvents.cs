using Contracts.PrintOrders.V1;

namespace Contracts.Tests.PrintOrders.V1;

/// <summary>One fixed, fully populated instance of each V1 event. The snapshots pin how these serialize.</summary>
internal static class CanonicalEvents
{
    private static readonly DateTimeOffset _at = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly Guid _orderRef = Guid.Parse("019afe00-0000-7000-8000-00000000a001");
    private static readonly Guid _itemRef = Guid.Parse("019afe00-0000-7000-8000-00000000b001");
    private static readonly Guid _jobRef = Guid.Parse("019afe00-0000-7000-8000-00000000c001");

    public static PrintOrderSubmitted Submitted { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000001"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        CustomerSubject = "5f0c2a8e-3b1d-4c6f-9e2a-7d8b1c0e4f3a",
        PoolRef = Guid.Parse("019afe00-0000-7000-8000-00000000d001"),
        QuoteRef = Guid.Parse("019afe00-0000-7000-8000-00000000e001"),
        SubmittedAt = _at,
        Items =
        [
            new PrintOrderItem
            {
                ItemRef = _itemRef,
                ModelFile = new ModelFileRef
                {
                    DownloadUrl = new Uri("https://printx.example/api/internal/v1/print-files/019afe00-0000-7000-8000-00000000b001"),
                    Sha256 = "9f86d081884c7d659a2feaa0c55ad015a3bf4f1b2b0b822cd15d6c15b0f00a08",
                    SizeBytes = 1048576,
                    Format = ModelFileFormats.Stl,
                    FileName = "benchy.stl",
                },
                MaterialCode = "PLA",
                ColorCode = "black",
                Quantity = 2,
            },
        ],
    };

    public static PrintOrderAccepted Accepted { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000002"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        EstimatedCompletion = _at.AddDays(2),
        Jobs = [new PrintOrderAcceptedJob { JobRef = _jobRef, ItemRef = _itemRef }],
    };

    public static PrintOrderRejected Rejected { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000003"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        ReasonCode = PrintOrderRejectionReasons.FileHashMismatch,
        Message = "The model file could not be verified.",
    };

    public static PrintJobStatusChanged JobStatusChanged { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000004"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        JobRef = _jobRef,
        ItemRef = _itemRef,
        Status = PrintJobStatuses.Printing,
        ProgressPercent = 42,
        PrinterDisplayName = "Prusa MK4 #3",
        Sequence = 5,
    };

    public static PrintOrderCompleted Completed { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000005"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        CompletedAt = _at.AddDays(1),
        Outcome = PrintOrderOutcomes.PartiallyFailed,
        Items = [new PrintOrderCompletedItem { ItemRef = _itemRef, QuantityPrinted = 1, QuantityFailed = 1 }],
    };

    public static PrintOrderCancelRequested CancelRequested { get; } = new()
    {
        EventId = Guid.Parse("019afe00-0000-7000-8000-000000000006"),
        OccurredAt = _at,
        OrderRef = _orderRef,
        Reason = "Customer cancelled before printing started.",
    };

    /// <summary>Every canonical event, one per V1 event type.</summary>
    public static IReadOnlyList<IIntegrationEvent> All => [Submitted, Accepted, Rejected, JobStatusChanged, Completed, CancelRequested];
}
