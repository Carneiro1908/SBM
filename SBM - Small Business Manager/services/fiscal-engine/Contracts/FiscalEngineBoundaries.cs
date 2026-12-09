namespace SBM.FiscalEngine.Contracts;

using SBM.FiscalEngine.Domain;

/// <summary>
/// The issuance transaction must atomically save the immutable signed document,
/// advance its series chain and enqueue its communication. Implementations must
/// enforce the idempotency key and tenant/series constraints in durable storage.
/// </summary>
public interface IFiscalDocumentStore
{
    Task<CommitIssuedDocumentResult> CommitIssuedDocumentAndEnqueueAsync(
        string idempotencyKey,
        FiscalDocumentSnapshot document,
        CancellationToken cancellationToken);

    Task<FiscalDocumentSnapshot?> GetDocumentAsync(
        Guid businessId,
        Guid documentId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FiscalCommunicationAttempt>> GetCommunicationHistoryAsync(
        Guid businessId,
        Guid documentId,
        CancellationToken cancellationToken);
}

public interface IFiscalDocumentSigner
{
    Task<FiscalDocumentSignature> SignAsync(
        FiscalDocumentSignatureInput input,
        CancellationToken cancellationToken);
}

/// <summary>
/// Verifies a signature against the producer key version and fiscal canonicalization
/// rules and must confirm that currency and totals in the canonical payload match
/// the supplied snapshot. A production implementation must pass the current
/// official AT validator.
/// </summary>
public interface IFiscalDocumentSignatureVerifier
{
    Task<bool> VerifyAsync(
        FiscalDocumentSignatureInput input,
        FiscalDocumentSignature signature,
        CancellationToken cancellationToken);
}

/// <summary>
/// AT adapter boundary. A timeout after request transmission must return
/// <see cref="AtOperationOutcome.Unknown"/>, never a rejection or safe-to-retry result.
/// </summary>
public interface IAtFiscalGateway
{
    Task<AtOperationResult> CommunicateDocumentAsync(
        AtDocumentCommunication communication,
        CancellationToken cancellationToken);

    Task<AtOperationResult> RegisterSeriesAsync(
        AtSeriesRegistration registration,
        CancellationToken cancellationToken);

    Task<AtOperationResult> QueryDocumentAsync(
        AtDocumentQuery query,
        CancellationToken cancellationToken);
}

public sealed record CommitIssuedDocumentResult(
    FiscalDocumentSnapshot Document,
    bool WasIdempotentReplay);

public sealed record FiscalDocumentSnapshot(
    Guid DocumentId,
    Guid BusinessId,
    Guid SeriesId,
    string DocumentType,
    string DocumentNumber,
    DateOnly IssueDate,
    string Atcud,
    string PreviousDocumentHash,
    string Signature,
    int SigningKeyVersion,
    string SigningKeyFingerprint,
    string CanonicalPayloadSha256,
    string CanonicalizationVersion,
    string Currency,
    decimal NetTotal,
    decimal VatTotal,
    decimal GrossTotal,
    string CanonicalPayload,
    FiscalDocumentStatus Status);

/// <summary>
/// Data the verifier must bind to the canonical payload. Implementations must
/// reject payloads whose signed totals or currency differ from these values.
/// </summary>
public sealed record FiscalDocumentSignatureInput(
    Guid BusinessId,
    Guid SeriesId,
    string DocumentType,
    string DocumentNumber,
    DateOnly IssueDate,
    string PreviousDocumentHash,
    string CanonicalPayload,
    string CanonicalizationVersion,
    string Currency,
    decimal NetTotal,
    decimal VatTotal,
    decimal GrossTotal)
{
    public static FiscalDocumentSignatureInput FromSnapshot(FiscalDocumentSnapshot document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new FiscalDocumentSignatureInput(
            document.BusinessId, document.SeriesId, document.DocumentType, document.DocumentNumber,
            document.IssueDate, document.PreviousDocumentHash, document.CanonicalPayload,
            document.CanonicalizationVersion, document.Currency, document.NetTotal,
            document.VatTotal, document.GrossTotal);
    }
}

public sealed record FiscalDocumentSignature(
    string Signature,
    int KeyVersion,
    string PublicKeyFingerprint);

public sealed record AtDocumentCommunication(
    Guid BusinessId,
    Guid DocumentId,
    string OperationId,
    string CanonicalPayload);

public sealed record AtDocumentQuery(Guid BusinessId, Guid DocumentId, string DocumentNumber);

public sealed record AtSeriesRegistration(
    Guid BusinessId,
    Guid SeriesId,
    string SeriesCode,
    string DocumentType,
    string FiscalYear);

public sealed record AtOperationResult(
    AtOperationOutcome Outcome,
    string? AtReference,
    string? RejectionCode,
    string? RejectionMessage,
    string? ProtocolVersion,
    DateTimeOffset ObservedAtUtc);

public sealed record FiscalCommunicationAttempt(
    Guid AttemptId,
    Guid BusinessId,
    Guid DocumentId,
    string OperationId,
    int AttemptNumber,
    FiscalCommunicationStatus Status,
    string? AtReference,
    string? RejectionCode,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc);
