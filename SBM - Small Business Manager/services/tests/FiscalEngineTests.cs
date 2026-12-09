using SBM.FiscalEngine.Domain;
using SBM.FiscalEngine.Contracts;
using System.Collections.Generic;
using Xunit;

namespace SBM.ServiceTests;

public sealed class FiscalEngineTests
{
    [Fact]
    public void Draft_calculates_rounded_line_and_totals()
    {
        var draft = FiscalDraft.Create(Guid.NewGuid(), " eur ",
        [
            new FiscalDraftLineInput("  Pão  ", 2m, 1.005m, "pt", "caller-defined", 23m)
        ]);

        Assert.Equal("EUR", draft.Currency);
        Assert.Equal("Pão", draft.Lines[0].Description);
        Assert.Equal("PT", draft.Lines[0].TaxCountryRegion);
        Assert.Equal(2.01m, draft.NetTotal);
        Assert.Equal(0.46m, draft.VatTotal);
        Assert.Equal(2.47m, draft.GrossTotal);
    }

    [Fact]
    public void Draft_rejects_empty_business_and_lines()
    {
        Assert.Throws<ArgumentException>(() => FiscalDraft.Create(Guid.Empty, "EUR",
            [new FiscalDraftLineInput("Item", 1m, 1m, "PT", "x", 23m)]));
        Assert.Throws<ArgumentException>(() => FiscalDraft.Create(Guid.NewGuid(), "EUR", []));
    }

    [Fact]
    public void Draft_rounds_line_net_and_vat_midpoints_away_from_zero()
    {
        var draft = FiscalDraft.Create(Guid.NewGuid(), "EUR",
        [
            new FiscalDraftLineInput("Item", 1m, 1.005m, "PT", "standard", 23m),
            new FiscalDraftLineInput("Item 2", 1m, 0.10m, "PT", "reduced", 5m)
        ]);

        Assert.Equal(1.01m, draft.Lines[0].NetAmount);
        Assert.Equal(0.23m, draft.Lines[0].VatAmount);
        Assert.Equal(0.01m, draft.Lines[1].VatAmount);
        Assert.Equal(1.11m, draft.NetTotal);
        Assert.Equal(0.24m, draft.VatTotal);
        Assert.Equal(1.35m, draft.GrossTotal);
    }

    [Theory]
    [InlineData("0", "1", "23")]
    [InlineData("-1", "1", "23")]
    [InlineData("1", "-0.01", "23")]
    [InlineData("1", "1", "-0.01")]
    [InlineData("1", "1", "100.01")]
    public void Draft_rejects_invalid_quantity_price_or_vat_rate(string quantityInput, string priceInput, string rateInput)
    {
        var quantity = decimal.Parse(quantityInput, System.Globalization.CultureInfo.InvariantCulture);
        var price = decimal.Parse(priceInput, System.Globalization.CultureInfo.InvariantCulture);
        var rate = decimal.Parse(rateInput, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Throws<ArgumentException>(() => FiscalDraft.Create(Guid.NewGuid(), "EUR",
            [new FiscalDraftLineInput("Item", quantity, price, "PT", "standard", rate)]));
    }

    [Fact]
    public void Draft_accepts_zero_rate_with_justification_and_calculates_zero_vat()
    {
        var draft = FiscalDraft.Create(Guid.NewGuid(), "EUR",
            [new FiscalDraftLineInput("Item", 2m, 1.25m, "PT", "exempt", 0m, "M01")]);

        Assert.Equal(2.50m, draft.NetTotal);
        Assert.Equal(0m, draft.VatTotal);
        Assert.Equal(2.50m, draft.GrossTotal);
        Assert.Equal("M01", draft.Lines[0].ExemptionReason);
    }

    [Theory]
    [InlineData("P")]
    [InlineData("123")]
    public void Draft_rejects_invalid_country_syntax(string country)
    {
        Assert.Throws<ArgumentException>(() => FiscalDraft.Create(Guid.NewGuid(), "EUR",
            [new FiscalDraftLineInput("Item", 1m, 1m, country, "x", 23m)]));
    }

    [Fact]
    public void Draft_requires_reason_for_zero_rate()
    {
        Assert.Throws<ArgumentException>(() => FiscalDraft.Create(Guid.NewGuid(), "EUR",
            [new FiscalDraftLineInput("Item", 1m, 1m, "PT", "caller-defined", 0m)]));
    }

    [Fact]
    public void Draft_cannot_be_mutated_after_creation()
    {
        var draft = FiscalDraft.Create(Guid.NewGuid(), "EUR",
            [new FiscalDraftLineInput("Item", 1m, 1m, "PT", "caller-defined", 23m)]);

        var lines = Assert.IsAssignableFrom<IList<FiscalDraftLine>>(draft.Lines);
        Assert.True(lines.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => lines.Add(null!));
    }

    [Fact]
    public void Unknown_send_outcome_requires_reconciliation_before_resend()
    {
        var progress = FiscalCommunicationState.Start(FiscalDocumentStatus.IssuedPendingCommunication);
        var unknown = FiscalCommunicationState.ApplyResult(progress, AtOperationOutcome.Unknown);

        Assert.Equal(FiscalDocumentStatus.CommunicationOutcomeUnknown, unknown);
        Assert.Throws<InvalidOperationException>(() => FiscalCommunicationState.Start(unknown));
        Assert.Equal(FiscalDocumentStatus.CommunicationAccepted,
            FiscalCommunicationState.ApplyReconciliation(unknown, AtOperationOutcome.Accepted));
    }

    [Fact]
    public void Rejected_send_is_terminal_for_the_original_communication_attempt()
    {
        var progress = FiscalCommunicationState.Start(FiscalDocumentStatus.IssuedPendingCommunication);

        Assert.Equal(FiscalDocumentStatus.CommunicationRejected,
            FiscalCommunicationState.ApplyResult(progress, AtOperationOutcome.Rejected));
        Assert.Throws<InvalidOperationException>(() =>
            FiscalCommunicationState.ApplyReconciliation(FiscalDocumentStatus.CommunicationRejected,
                AtOperationOutcome.Accepted));
    }

    [Fact]
    public void Communication_result_requires_an_in_progress_attempt()
    {
        Assert.Throws<InvalidOperationException>(() =>
            FiscalCommunicationState.ApplyResult(
                FiscalDocumentStatus.IssuedPendingCommunication,
                AtOperationOutcome.Accepted));
    }

    [Theory]
    [InlineData("FT", "FT", true)]
    [InlineData("FT", "NC", false)]
    [InlineData("ft", "FT", false)]
    [InlineData(" ", "FT", false)]
    public void Series_accepts_only_its_exact_document_type(string documentType, string seriesType, bool expected)
    {
        Assert.Equal(expected, FiscalSeriesRules.IsDocumentTypeCompatible(documentType, seriesType));
    }

    [Fact]
    public void Signature_input_carries_the_snapshot_totals_and_currency()
    {
        var snapshot = new FiscalDocumentSnapshot(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "FT", "S/1", new DateOnly(2026, 1, 2),
            "ATCUD-1", "previous", "signature", 1, "fingerprint", new string('a', 64),
            "canonical-v1", "EUR", 10m, 2.30m, 12.30m, "{\"netTotal\":10}",
            FiscalDocumentStatus.IssuedPendingCommunication);

        var input = FiscalDocumentSignatureInput.FromSnapshot(snapshot);

        Assert.Equal(snapshot.Currency, input.Currency);
        Assert.Equal(snapshot.NetTotal, input.NetTotal);
        Assert.Equal(snapshot.VatTotal, input.VatTotal);
        Assert.Equal(snapshot.GrossTotal, input.GrossTotal);
        Assert.Equal(snapshot.CanonicalPayload, input.CanonicalPayload);
    }
}
