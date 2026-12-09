namespace SBM.FiscalEngine.Domain;

/// <summary>
/// A non-fiscal calculation preview. It has no legal or issuance status.
/// Instances can only be created through <see cref="Create"/> so line and total
/// invariants cannot be bypassed by callers or record copy expressions.
/// </summary>
public sealed class FiscalDraft
{
    private FiscalDraft(Guid businessId, string currency, IReadOnlyList<FiscalDraftLine> lines,
        decimal netTotal, decimal vatTotal, decimal grossTotal)
    {
        BusinessId = businessId;
        Currency = currency;
        Lines = lines;
        NetTotal = netTotal;
        VatTotal = vatTotal;
        GrossTotal = grossTotal;
    }

    public Guid BusinessId { get; }
    public string Currency { get; }
    public IReadOnlyList<FiscalDraftLine> Lines { get; }
    public decimal NetTotal { get; }
    public decimal VatTotal { get; }
    public decimal GrossTotal { get; }

    public static FiscalDraft Create(Guid businessId, string currency, IEnumerable<FiscalDraftLineInput> lines)
    {
        if (businessId == Guid.Empty)
            throw new ArgumentException("A business identifier is required.", nameof(businessId));
        ArgumentException.ThrowIfNullOrWhiteSpace(currency);
        var normalizedCurrency = currency.Trim().ToUpperInvariant();
        if (normalizedCurrency != "EUR")
            throw new ArgumentException("Only EUR is currently supported by this preflight calculator.", nameof(currency));

        ArgumentNullException.ThrowIfNull(lines);
        var inputs = lines.ToArray();
        if (inputs.Length == 0)
            throw new ArgumentException("A draft must contain at least one line.", nameof(lines));

        var normalized = inputs.Select(FiscalDraftLine.Create).ToArray();
        var net = Round(normalized.Sum(line => line.NetAmount));
        var vat = Round(normalized.Sum(line => line.VatAmount));
        var gross = Round(net + vat);

        return new FiscalDraft(businessId, normalizedCurrency,
            Array.AsReadOnly(normalized), net, vat, gross);
    }

    private static decimal Round(decimal amount) => decimal.Round(amount, 2, MidpointRounding.AwayFromZero);
}

/// <summary>An immutable line resulting from the preview calculation.</summary>
public sealed class FiscalDraftLine
{
    private FiscalDraftLine(string description, decimal quantity, decimal unitNetPrice,
        string taxCountryRegion, string taxCode, decimal vatRatePercent, string? exemptionReason,
        decimal netAmount, decimal vatAmount, decimal grossAmount)
    {
        Description = description;
        Quantity = quantity;
        UnitNetPrice = unitNetPrice;
        TaxCountryRegion = taxCountryRegion;
        TaxCode = taxCode;
        VatRatePercent = vatRatePercent;
        ExemptionReason = exemptionReason;
        NetAmount = netAmount;
        VatAmount = vatAmount;
        GrossAmount = grossAmount;
    }

    public string Description { get; }
    public decimal Quantity { get; }
    public decimal UnitNetPrice { get; }
    /// <summary>Two-letter syntax only; this preview does not resolve fiscal territory codes.</summary>
    public string TaxCountryRegion { get; }
    /// <summary>Caller-supplied classification; not validated against an AT code list.</summary>
    public string TaxCode { get; }
    public decimal VatRatePercent { get; }
    public string? ExemptionReason { get; }
    public decimal NetAmount { get; }
    public decimal VatAmount { get; }
    public decimal GrossAmount { get; }

    internal static FiscalDraftLine Create(FiscalDraftLineInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var description = input.Description?.Trim();
        var countryRegion = input.TaxCountryRegion?.Trim().ToUpperInvariant();
        var taxCode = input.TaxCode?.Trim();
        var exemptionReason = string.IsNullOrWhiteSpace(input.ExemptionReason)
            ? null
            : input.ExemptionReason.Trim();

        if (string.IsNullOrWhiteSpace(description) || description.Length > 200)
            throw new ArgumentException("Line description must contain 1 to 200 characters.");
        if (input.Quantity <= 0)
            throw new ArgumentException("Line quantity must be greater than zero.");
        if (input.UnitNetPrice < 0)
            throw new ArgumentException("Unit net price cannot be negative.");
        if (countryRegion is null || countryRegion.Length != 2 || countryRegion.Any(c => c is < 'A' or > 'Z'))
            throw new ArgumentException("Tax country/region must contain two ASCII letters.");
        if (string.IsNullOrWhiteSpace(taxCode) || taxCode.Length > 20)
            throw new ArgumentException("A caller-supplied tax code of 1 to 20 characters is required.");
        if (input.VatRatePercent is < 0 or > 100)
            throw new ArgumentException("VAT rate must be between 0 and 100 percent.");
        if (input.VatRatePercent == 0 && string.IsNullOrWhiteSpace(exemptionReason))
            throw new ArgumentException("A zero VAT rate requires a caller-supplied exemption/justification code.");

        var net = decimal.Round(input.Quantity * input.UnitNetPrice, 2, MidpointRounding.AwayFromZero);
        var vat = decimal.Round(net * input.VatRatePercent / 100m, 2, MidpointRounding.AwayFromZero);
        return new FiscalDraftLine(description, input.Quantity, input.UnitNetPrice,
            countryRegion, taxCode, input.VatRatePercent, exemptionReason, net, vat, net + vat);
    }
}

/// <summary>Caller-supplied tax classification; this type does not decide tax law.</summary>
public sealed record FiscalDraftLineInput(
    string Description,
    decimal Quantity,
    decimal UnitNetPrice,
    string TaxCountryRegion,
    string TaxCode,
    decimal VatRatePercent,
    string? ExemptionReason = null);
