namespace SBM.FiscalEngine.Domain;

public enum FiscalDocumentStatus
{
    IssuedPendingCommunication,
    CommunicationInProgress,
    CommunicationAccepted,
    CommunicationRejected,
    CommunicationOutcomeUnknown,
    Corrected,
    Voided
}

public enum FiscalCommunicationStatus
{
    Pending,
    InProgress,
    Accepted,
    Rejected,
    OutcomeUnknown
}

public enum AtOperationOutcome
{
    Accepted,
    Rejected,
    Unknown
}

/// <summary>Pure transition rules for AT communication, independent of transport.</summary>
public static class FiscalCommunicationState
{
    public static FiscalDocumentStatus Start(FiscalDocumentStatus current)
        => current switch
        {
            FiscalDocumentStatus.IssuedPendingCommunication => FiscalDocumentStatus.CommunicationInProgress,
            _ => throw new InvalidOperationException($"Cannot start AT communication from state {current}.")
        };

    public static FiscalDocumentStatus ApplyResult(FiscalDocumentStatus current, AtOperationOutcome outcome)
    {
        if (current != FiscalDocumentStatus.CommunicationInProgress)
            throw new InvalidOperationException($"Cannot apply an AT response from state {current}.");

        return outcome switch
        {
            AtOperationOutcome.Accepted => FiscalDocumentStatus.CommunicationAccepted,
            AtOperationOutcome.Rejected => FiscalDocumentStatus.CommunicationRejected,
            AtOperationOutcome.Unknown => FiscalDocumentStatus.CommunicationOutcomeUnknown,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }

    /// <summary>
    /// A query can resolve an uncertain send. A new send cannot: AT must first be
    /// queried/reconciled using the original immutable document and operation ID.
    /// </summary>
    public static FiscalDocumentStatus ApplyReconciliation(
        FiscalDocumentStatus current,
        AtOperationOutcome queryOutcome)
    {
        if (current != FiscalDocumentStatus.CommunicationOutcomeUnknown)
            throw new InvalidOperationException($"Cannot reconcile a document from state {current}.");

        return queryOutcome switch
        {
            AtOperationOutcome.Accepted => FiscalDocumentStatus.CommunicationAccepted,
            AtOperationOutcome.Rejected => FiscalDocumentStatus.CommunicationRejected,
            AtOperationOutcome.Unknown => FiscalDocumentStatus.CommunicationOutcomeUnknown,
            _ => throw new ArgumentOutOfRangeException(nameof(queryOutcome))
        };
    }
}
