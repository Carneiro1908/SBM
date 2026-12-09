namespace SBM.FiscalEngine.Domain;

/// <summary>Structural rules shared by fiscal-series issuance workflows.</summary>
public static class FiscalSeriesRules
{
    public static bool IsDocumentTypeCompatible(string documentType, string seriesDocumentType)
        => !string.IsNullOrWhiteSpace(documentType)
            && !string.IsNullOrWhiteSpace(seriesDocumentType)
            && string.Equals(documentType, seriesDocumentType, StringComparison.Ordinal);
}
