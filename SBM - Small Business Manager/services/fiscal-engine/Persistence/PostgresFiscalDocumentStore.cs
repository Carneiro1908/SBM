using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SBM.FiscalEngine.Contracts;
using SBM.FiscalEngine.Domain;

namespace SBM.FiscalEngine.Persistence;

/// <summary>
/// PostgreSQL adapter for the atomic issued-document + communication-outbox write.
/// It requires the isolated fiscal-db schema in databases/fiscal-db/init.sql.
/// </summary>
public sealed class PostgresFiscalDocumentStore : IFiscalDocumentStore
{
    private readonly DbDataSource _dataSource;
    private readonly IFiscalDocumentSignatureVerifier _signatureVerifier;

    public PostgresFiscalDocumentStore(
        DbDataSource dataSource,
        IFiscalDocumentSignatureVerifier signatureVerifier)
    {
        ArgumentNullException.ThrowIfNull(dataSource);
        ArgumentNullException.ThrowIfNull(signatureVerifier);
        _dataSource = dataSource;
        _signatureVerifier = signatureVerifier;
    }

    public async Task<CommitIssuedDocumentResult> CommitIssuedDocumentAndEnqueueAsync(
        string idempotencyKey,
        FiscalDocumentSnapshot document,
        CancellationToken cancellationToken)
    {
        ValidateEnvelope(idempotencyKey, document);
        document = document with
        {
            CanonicalPayloadSha256 = document.CanonicalPayloadSha256.ToLowerInvariant(),
            PreviousDocumentHash = document.PreviousDocumentHash ?? string.Empty
        };

        await using var connection = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var previous = await ReadByIdempotencyKeyAsync(connection, transaction,
            document.BusinessId, idempotencyKey, cancellationToken);
        if (previous is not null)
        {
            if (!SameIssuedContent(previous, document))
                throw new FiscalIdempotencyConflictException();
            await transaction.CommitAsync(cancellationToken);
            return new CommitIssuedDocumentResult(previous, WasIdempotentReplay: true);
        }

        var verified = await _signatureVerifier.VerifyAsync(
            FiscalDocumentSignatureInput.FromSnapshot(document),
            new FiscalDocumentSignature(document.Signature, document.SigningKeyVersion,
                document.SigningKeyFingerprint),
            cancellationToken);
        if (!verified)
            throw new System.Security.Cryptography.CryptographicException(
                "Fiscal document signature validation failed; document was not persisted or queued.");

        var series = await LockAndReadSeriesAsync(connection, transaction,
            document.BusinessId, document.SeriesId, cancellationToken);
        if (series is null)
            throw new FiscalSeriesNotReadyException("The fiscal series does not exist for this business.");
        if (series.Value.Status != "active" || string.IsNullOrWhiteSpace(series.Value.ValidationCode))
            throw new FiscalSeriesNotReadyException("The fiscal series has no accepted AT validation code.");
        if (!FiscalSeriesRules.IsDocumentTypeCompatible(document.DocumentType, series.Value.DocumentType))
            throw new FiscalSeriesNotReadyException("The document type does not match the fiscal series.");
        if (document.IssueDate.Year.ToString("D4", CultureInfo.InvariantCulture) != series.Value.FiscalYear)
            throw new FiscalSeriesNotReadyException("The issue date does not match the fiscal year configured for the series.");

        var expectedNumber = string.Concat(series.Value.SeriesCode, "/",
            series.Value.NextSequence.ToString(CultureInfo.InvariantCulture));
        if (!string.Equals(document.DocumentNumber, expectedNumber, StringComparison.Ordinal))
            throw new FiscalSequenceConflictException("The document number is not the next number in the locked series.");
        var expectedAtcud = string.Concat(series.Value.ValidationCode, "-",
            series.Value.NextSequence.ToString(CultureInfo.InvariantCulture));
        if (!string.Equals(document.Atcud, expectedAtcud, StringComparison.Ordinal))
            throw new FiscalSequenceConflictException("The ATCUD does not match the series validation code and next sequence.");
        if (!string.Equals(document.PreviousDocumentHash, series.Value.LastDocumentHash ?? string.Empty, StringComparison.Ordinal))
            throw new FiscalSequenceConflictException("The previous document hash does not match the latest document in the series.");

        await InsertDocumentAsync(connection, transaction, idempotencyKey, document, cancellationToken);
        await InsertEventAsync(connection, transaction, document.BusinessId, document.DocumentId,
            "issued", "{}", cancellationToken);
        await InsertOutboxAsync(connection, transaction, document.BusinessId, document.DocumentId, cancellationToken);
        await AdvanceSeriesAsync(connection, transaction, document, cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return new CommitIssuedDocumentResult(document, WasIdempotentReplay: false);
    }

    public async Task<FiscalDocumentSnapshot?> GetDocumentAsync(
        Guid businessId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT document_id, business_id, series_id, document_type, document_number,
                   issue_date, atcud, previous_document_hash, signature, signing_key_version,
                   signing_key_fingerprint, canonical_payload_sha256, canonicalization_version,
                   currency, net_total, vat_total, gross_total, canonical_payload, o.status
              FROM fiscal_documents d
              JOIN fiscal_communication_outbox o USING (business_id, document_id)
             WHERE d.business_id = @business_id AND d.document_id = @document_id;
            """;
        await using var command = _dataSource.CreateCommand(sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "document_id", documentId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDocument(reader) : null;
    }

    public async Task<IReadOnlyList<FiscalCommunicationAttempt>> GetCommunicationHistoryAsync(
        Guid businessId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT attempt_id, business_id, document_id, operation_id, attempt_number,
                   status, at_reference, rejection_code, started_at, completed_at
              FROM fiscal_communication_attempts
             WHERE business_id = @business_id AND document_id = @document_id
             ORDER BY attempt_number;
            """;
        await using var command = _dataSource.CreateCommand(sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "document_id", documentId);
        var attempts = new List<FiscalCommunicationAttempt>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            attempts.Add(new FiscalCommunicationAttempt(
                reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetGuid(3).ToString("D"),
                reader.GetInt32(4), ParseCommunicationStatus(reader.GetString(5)),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.GetFieldValue<DateTimeOffset>(8),
                reader.IsDBNull(9) ? null : reader.GetFieldValue<DateTimeOffset>(9)));
        }
        return attempts.AsReadOnly();
    }

    private static void ValidateEnvelope(string idempotencyKey, FiscalDocumentSnapshot document)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        ArgumentNullException.ThrowIfNull(document);
        if (idempotencyKey.Length > 128 || idempotencyKey.Any(char.IsControl))
            throw new ArgumentException("The idempotency key must contain at most 128 printable characters.", nameof(idempotencyKey));
        if (document.BusinessId == Guid.Empty || document.DocumentId == Guid.Empty || document.SeriesId == Guid.Empty)
            throw new ArgumentException("Business, document and series identifiers are required.", nameof(document));
        if (string.IsNullOrWhiteSpace(document.DocumentType) || document.DocumentType.Length > 20 ||
            string.IsNullOrWhiteSpace(document.DocumentNumber) || document.DocumentNumber.Length > 80 ||
            string.IsNullOrWhiteSpace(document.Atcud) || document.Atcud.Length > 200)
            throw new ArgumentException("Document type, number and ATCUD are required and must fit the schema.", nameof(document));
        if (document.Status != FiscalDocumentStatus.IssuedPendingCommunication)
            throw new ArgumentException("Only a newly issued document can be committed to the communication outbox.", nameof(document));
        if (string.IsNullOrWhiteSpace(document.Signature) || document.SigningKeyVersion <= 0 ||
            string.IsNullOrWhiteSpace(document.SigningKeyFingerprint))
            throw new ArgumentException("A signed document and signing-key metadata are required.", nameof(document));
        if (document.Currency != "EUR" || document.NetTotal < 0 || document.VatTotal < 0 ||
            document.GrossTotal != document.NetTotal + document.VatTotal)
            throw new ArgumentException("Document currency or totals are invalid.", nameof(document));
        if (string.IsNullOrWhiteSpace(document.CanonicalizationVersion) || document.CanonicalizationVersion.Length > 40 ||
            string.IsNullOrWhiteSpace(document.CanonicalPayload) ||
            document.CanonicalPayloadSha256.Length != 64 ||
            !document.CanonicalPayloadSha256.All(Uri.IsHexDigit))
            throw new ArgumentException("Canonical payload version or digest is invalid.", nameof(document));

        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(document.CanonicalPayload))).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.ASCII.GetBytes(digest),
                Encoding.ASCII.GetBytes(document.CanonicalPayloadSha256.ToLowerInvariant())))
            throw new ArgumentException("Canonical payload digest does not match the immutable payload.", nameof(document));
    }

    private static async Task<FiscalDocumentSnapshot?> ReadByIdempotencyKeyAsync(
        DbConnection connection, DbTransaction transaction, Guid businessId,
        string idempotencyKey, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT document_id, business_id, series_id, document_type, document_number,
                   issue_date, atcud, previous_document_hash, signature, signing_key_version,
                   signing_key_fingerprint, canonical_payload_sha256, canonicalization_version,
                   currency, net_total, vat_total, gross_total, canonical_payload, o.status
              FROM fiscal_documents d
              JOIN fiscal_communication_outbox o USING (business_id, document_id)
             WHERE d.business_id = @business_id AND idempotency_key = @idempotency_key
             FOR UPDATE;
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "idempotency_key", idempotencyKey);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadDocument(reader) : null;
    }

    private static async Task<(string SeriesCode, string DocumentType, string FiscalYear, string Status, string? ValidationCode,
        long NextSequence, string? LastDocumentHash)?> LockAndReadSeriesAsync(
        DbConnection connection, DbTransaction transaction, Guid businessId,
        Guid seriesId, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT series_code, document_type, fiscal_year, registration_status, at_validation_code,
                   next_sequence, last_document_hash
              FROM fiscal_series
             WHERE business_id = @business_id AND series_id = @series_id
             FOR UPDATE;
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "series_id", seriesId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken)) return null;
        return (reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4), reader.GetInt64(5),
            reader.IsDBNull(6) ? null : reader.GetString(6));
    }

    private static async Task InsertDocumentAsync(DbConnection connection, DbTransaction transaction,
        string idempotencyKey, FiscalDocumentSnapshot document, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO fiscal_documents (
                business_id, document_id, series_id, idempotency_key, document_type, document_number,
                issue_date, atcud, previous_document_hash, signature, signing_key_version,
                signing_key_fingerprint, canonicalization_version, canonical_payload_sha256,
                canonical_payload, currency, net_total, vat_total, gross_total)
            VALUES (@business_id, @document_id, @series_id, @idempotency_key, @document_type,
                @document_number, @issue_date, @atcud, @previous_document_hash, @signature,
                @signing_key_version, @signing_key_fingerprint, @canonicalization_version,
                @canonical_payload_sha256, @canonical_payload, @currency, @net_total, @vat_total, @gross_total);
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "business_id", document.BusinessId);
        AddParameter(command, "document_id", document.DocumentId);
        AddParameter(command, "series_id", document.SeriesId);
        AddParameter(command, "idempotency_key", idempotencyKey);
        AddParameter(command, "document_type", document.DocumentType);
        AddParameter(command, "document_number", document.DocumentNumber);
        AddParameter(command, "issue_date", document.IssueDate);
        AddParameter(command, "atcud", document.Atcud);
        AddParameter(command, "previous_document_hash", (object?)document.PreviousDocumentHash ?? DBNull.Value);
        AddParameter(command, "signature", document.Signature);
        AddParameter(command, "signing_key_version", document.SigningKeyVersion);
        AddParameter(command, "signing_key_fingerprint", document.SigningKeyFingerprint);
        AddParameter(command, "canonicalization_version", document.CanonicalizationVersion);
        AddParameter(command, "canonical_payload_sha256", document.CanonicalPayloadSha256.ToLowerInvariant());
        AddParameter(command, "canonical_payload", document.CanonicalPayload);
        AddParameter(command, "currency", document.Currency);
        AddParameter(command, "net_total", document.NetTotal);
        AddParameter(command, "vat_total", document.VatTotal);
        AddParameter(command, "gross_total", document.GrossTotal);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertEventAsync(DbConnection connection, DbTransaction transaction,
        Guid businessId, Guid documentId, string eventType, string payload, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO fiscal_document_events (business_id, document_id, event_type, event_payload)
            VALUES (@business_id, @document_id, @event_type, @event_payload::jsonb);
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "document_id", documentId);
        AddParameter(command, "event_type", eventType);
        AddParameter(command, "event_payload", payload);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task InsertOutboxAsync(DbConnection connection, DbTransaction transaction,
        Guid businessId, Guid documentId, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO fiscal_communication_outbox (business_id, document_id)
            VALUES (@business_id, @document_id);
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "business_id", businessId);
        AddParameter(command, "document_id", documentId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task AdvanceSeriesAsync(DbConnection connection, DbTransaction transaction,
        FiscalDocumentSnapshot document, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE fiscal_series
               SET next_sequence = next_sequence + 1,
                   last_document_hash = @last_document_hash,
                   updated_at = NOW()
             WHERE business_id = @business_id AND series_id = @series_id;
            """;
        await using var command = CreateCommand(connection, transaction, sql);
        AddParameter(command, "last_document_hash", document.Signature);
        AddParameter(command, "business_id", document.BusinessId);
        AddParameter(command, "series_id", document.SeriesId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            throw new FiscalSeriesNotReadyException("Fiscal series changed during issuance.");
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        return command;
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }

    private static FiscalDocumentSnapshot ReadDocument(DbDataReader reader)
        => new(reader.GetGuid(0), reader.GetGuid(1), reader.GetGuid(2), reader.GetString(3),
            reader.GetString(4), DateOnly.FromDateTime(reader.GetDateTime(5)), reader.GetString(6),
            reader.IsDBNull(7) ? string.Empty : reader.GetString(7), reader.GetString(8), reader.GetInt32(9),
            reader.GetString(10), reader.GetString(11), reader.GetString(12), reader.GetString(13),
            reader.GetDecimal(14), reader.GetDecimal(15), reader.GetDecimal(16), reader.GetString(17),
            ParseDocumentStatus(reader.GetString(18)));

    private static bool SameIssuedContent(FiscalDocumentSnapshot existing, FiscalDocumentSnapshot requested)
        => existing with { Status = requested.Status } == requested;

    private static FiscalDocumentStatus ParseDocumentStatus(string value) => value switch
    {
        "in_progress" => FiscalDocumentStatus.CommunicationInProgress,
        "accepted" => FiscalDocumentStatus.CommunicationAccepted,
        "rejected" => FiscalDocumentStatus.CommunicationRejected,
        "unknown" => FiscalDocumentStatus.CommunicationOutcomeUnknown,
        _ => FiscalDocumentStatus.IssuedPendingCommunication
    };

    private static FiscalCommunicationStatus ParseCommunicationStatus(string value) => value switch
    {
        "in_progress" => FiscalCommunicationStatus.InProgress,
        "accepted" => FiscalCommunicationStatus.Accepted,
        "rejected" => FiscalCommunicationStatus.Rejected,
        "unknown" => FiscalCommunicationStatus.OutcomeUnknown,
        _ => FiscalCommunicationStatus.Pending
    };
}

public sealed class FiscalIdempotencyConflictException : Exception
{
    public FiscalIdempotencyConflictException() : base("Idempotency key was already used for different fiscal content.") { }
}

public sealed class FiscalSeriesNotReadyException(string message) : Exception(message) { }
public sealed class FiscalSequenceConflictException(string message) : Exception(message) { }
