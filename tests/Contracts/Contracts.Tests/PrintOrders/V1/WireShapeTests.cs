using System.Text.Json;
using BuildingBlocks.Infrastructure.Serialization;
using Contracts.PrintOrders.V1;

namespace Contracts.Tests.PrintOrders.V1;

/// <summary>
/// Pins the JSON of each V1 event as produced by the shared wire options. Within V1 a snapshot may only
/// gain properties; any other diff is a breaking change and needs V2 (ADR 0016).
/// </summary>
public sealed class WireShapeTests
{
    private static readonly JsonSerializerOptions _indented = new(IntegrationJson.Options) { WriteIndented = true };

    [Fact]
    public void PrintOrderSubmitted_serializes_to_the_pinned_shape() => AssertWire(PrintOrderSubmitted.MessageType, CanonicalEvents.Submitted);

    [Fact]
    public void PrintOrderAccepted_serializes_to_the_pinned_shape() => AssertWire(PrintOrderAccepted.MessageType, CanonicalEvents.Accepted);

    [Fact]
    public void PrintOrderRejected_serializes_to_the_pinned_shape() => AssertWire(PrintOrderRejected.MessageType, CanonicalEvents.Rejected);

    [Fact]
    public void PrintJobStatusChanged_serializes_to_the_pinned_shape() => AssertWire(PrintJobStatusChanged.MessageType, CanonicalEvents.JobStatusChanged);

    [Fact]
    public void PrintOrderCompleted_serializes_to_the_pinned_shape() => AssertWire(PrintOrderCompleted.MessageType, CanonicalEvents.Completed);

    [Fact]
    public void PrintOrderCancelRequested_serializes_to_the_pinned_shape() => AssertWire(PrintOrderCancelRequested.MessageType, CanonicalEvents.CancelRequested);

    [Fact]
    public void PrintOrderSubmitted_round_trips() => AssertRoundTrip(CanonicalEvents.Submitted);

    [Fact]
    public void PrintOrderAccepted_round_trips() => AssertRoundTrip(CanonicalEvents.Accepted);

    [Fact]
    public void PrintOrderRejected_round_trips() => AssertRoundTrip(CanonicalEvents.Rejected);

    [Fact]
    public void PrintJobStatusChanged_round_trips() => AssertRoundTrip(CanonicalEvents.JobStatusChanged);

    [Fact]
    public void PrintOrderCompleted_round_trips() => AssertRoundTrip(CanonicalEvents.Completed);

    [Fact]
    public void PrintOrderCancelRequested_round_trips() => AssertRoundTrip(CanonicalEvents.CancelRequested);

    [Fact]
    public void Null_optional_fields_are_written_as_null()
    {
        var update = CanonicalEvents.JobStatusChanged with { ProgressPercent = null, PrinterDisplayName = null };

        var json = JsonSerializer.SerializeToElement(update, IntegrationJson.Options);

        Assert.Equal(JsonValueKind.Null, json.GetProperty("progressPercent").ValueKind);
        Assert.Equal(JsonValueKind.Null, json.GetProperty("printerDisplayName").ValueKind);
    }

    [Fact]
    public void Readers_ignore_unknown_fields()
    {
        var json = """
            {
              "eventId": "019afe00-0000-7000-8000-000000000006",
              "occurredAt": "2026-12-08T12:00:00+00:00",
              "orderRef": "019afe00-0000-7000-8000-00000000a001",
              "reason": "Customer cancelled before printing started.",
              "addedInALaterMinorRevision": { "any": [1, 2, 3] }
            }
            """;

        var cancel = JsonSerializer.Deserialize<PrintOrderCancelRequested>(json, IntegrationJson.Options);

        Assert.Equal(CanonicalEvents.CancelRequested, cancel);
    }

    [Fact]
    public void Readers_keep_unknown_values_of_string_coded_fields()
    {
        var json = JsonSerializer.Serialize(CanonicalEvents.Rejected, IntegrationJson.Options)
            .Replace(PrintOrderRejectionReasons.FileHashMismatch, "SomeFutureReason", StringComparison.Ordinal);

        var rejected = JsonSerializer.Deserialize<PrintOrderRejected>(json, IntegrationJson.Options);

        Assert.Equal("SomeFutureReason", rejected!.ReasonCode);
    }

    [Fact]
    public void A_missing_required_field_fails_to_deserialize()
    {
        var json = """
            {
              "eventId": "019afe00-0000-7000-8000-000000000006",
              "occurredAt": "2026-12-08T12:00:00+00:00",
              "reason": "No orderRef."
            }
            """;

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<PrintOrderCancelRequested>(json, IntegrationJson.Options));
    }

    private static void AssertWire<TEvent>(string messageType, TEvent message) =>
        WireSnapshot.Matches(messageType, JsonSerializer.Serialize(message, _indented));

    private static void AssertRoundTrip<TEvent>(TEvent message)
    {
        var json = JsonSerializer.Serialize(message, IntegrationJson.Options);

        var copy = JsonSerializer.Deserialize<TEvent>(json, IntegrationJson.Options);

        Assert.Equal(json, JsonSerializer.Serialize(copy, IntegrationJson.Options));
    }
}
