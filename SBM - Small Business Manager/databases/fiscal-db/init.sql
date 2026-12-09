-- Dedicated fiscal-engine schema. Never place fiscal records in auth-db or bakery-db.
-- This schema is intentionally not deployed until the fiscal API, retention policy,
-- backup plan and official AT protocol adapters have passed their release gates.

CREATE TABLE IF NOT EXISTS fiscal_series (
    business_id UUID NOT NULL,
    series_id UUID NOT NULL DEFAULT gen_random_uuid(),
    series_code VARCHAR(60) NOT NULL,
    document_type VARCHAR(20) NOT NULL,
    fiscal_year VARCHAR(4) NOT NULL,
    registration_status VARCHAR(24) NOT NULL DEFAULT 'pending',
    at_validation_code VARCHAR(120),
    next_sequence BIGINT NOT NULL DEFAULT 1,
    last_document_hash VARCHAR(512),
    closed_at TIMESTAMPTZ,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_fiscal_series PRIMARY KEY (business_id, series_id),
    CONSTRAINT uq_fiscal_series_identity UNIQUE (business_id, series_code, document_type, fiscal_year),
    CONSTRAINT ck_fiscal_series_status CHECK (registration_status IN ('pending', 'active', 'suspended', 'closed')),
    CONSTRAINT ck_fiscal_series_sequence CHECK (next_sequence > 0),
    CONSTRAINT ck_fiscal_series_validation CHECK (
        (registration_status = 'active' AND at_validation_code IS NOT NULL)
        OR registration_status <> 'active'
    )
);

-- Immutable issued payload/signature. Corrections and voids are separate documents/events.
CREATE TABLE IF NOT EXISTS fiscal_documents (
    business_id UUID NOT NULL,
    document_id UUID NOT NULL,
    series_id UUID NOT NULL,
    idempotency_key VARCHAR(128) NOT NULL,
    document_type VARCHAR(20) NOT NULL,
    document_number VARCHAR(80) NOT NULL,
    issue_date DATE NOT NULL,
    atcud VARCHAR(200) NOT NULL,
    previous_document_hash VARCHAR(512),
    signature TEXT NOT NULL,
    signing_key_version INTEGER NOT NULL,
    signing_key_fingerprint VARCHAR(128) NOT NULL,
    canonicalization_version VARCHAR(40) NOT NULL,
    canonical_payload_sha256 CHAR(64) NOT NULL,
    canonical_payload TEXT NOT NULL,
    currency CHAR(3) NOT NULL CHECK (currency = 'EUR'),
    net_total NUMERIC(18, 2) NOT NULL,
    vat_total NUMERIC(18, 2) NOT NULL,
    gross_total NUMERIC(18, 2) NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_fiscal_documents PRIMARY KEY (business_id, document_id),
    CONSTRAINT uq_fiscal_document_idempotency UNIQUE (business_id, idempotency_key),
    CONSTRAINT uq_fiscal_document_number UNIQUE (business_id, series_id, document_number),
    CONSTRAINT fk_fiscal_document_series FOREIGN KEY (business_id, series_id)
        REFERENCES fiscal_series (business_id, series_id) ON DELETE RESTRICT,
    CONSTRAINT ck_fiscal_document_key_version CHECK (signing_key_version > 0),
    CONSTRAINT ck_fiscal_document_hash CHECK (canonical_payload_sha256 ~ '^[0-9a-f]{64}$'),
    CONSTRAINT ck_fiscal_document_totals CHECK (net_total >= 0 AND vat_total >= 0 AND gross_total = net_total + vat_total)
);

CREATE TABLE IF NOT EXISTS fiscal_document_events (
    event_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    business_id UUID NOT NULL,
    document_id UUID NOT NULL,
    event_type VARCHAR(40) NOT NULL,
    event_payload JSONB NOT NULL DEFAULT '{}'::jsonb,
    occurred_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    actor_id UUID,
    CONSTRAINT fk_fiscal_document_event_document FOREIGN KEY (business_id, document_id)
        REFERENCES fiscal_documents (business_id, document_id) ON DELETE RESTRICT
);

CREATE TABLE IF NOT EXISTS fiscal_communication_outbox (
    business_id UUID NOT NULL,
    document_id UUID NOT NULL,
    operation_id UUID NOT NULL DEFAULT gen_random_uuid(),
    status VARCHAR(24) NOT NULL DEFAULT 'pending',
    attempt_count INTEGER NOT NULL DEFAULT 0,
    next_attempt_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    lease_until TIMESTAMPTZ,
    at_reference VARCHAR(160),
    rejection_code VARCHAR(80),
    rejection_message VARCHAR(1000),
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CONSTRAINT pk_fiscal_communication_outbox PRIMARY KEY (business_id, document_id),
    CONSTRAINT uq_fiscal_communication_operation UNIQUE (operation_id),
    CONSTRAINT fk_fiscal_communication_document FOREIGN KEY (business_id, document_id)
        REFERENCES fiscal_documents (business_id, document_id) ON DELETE RESTRICT,
    CONSTRAINT ck_fiscal_communication_status CHECK (status IN ('pending', 'in_progress', 'accepted', 'rejected', 'unknown')),
    CONSTRAINT ck_fiscal_communication_attempt_count CHECK (attempt_count >= 0)
);

CREATE INDEX IF NOT EXISTS ix_fiscal_outbox_ready
    ON fiscal_communication_outbox (next_attempt_at, lease_until)
    WHERE status = 'pending';
CREATE INDEX IF NOT EXISTS ix_fiscal_outbox_reconciliation
    ON fiscal_communication_outbox (updated_at)
    WHERE status = 'unknown';

CREATE TABLE IF NOT EXISTS fiscal_communication_attempts (
    attempt_id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    business_id UUID NOT NULL,
    document_id UUID NOT NULL,
    operation_id UUID NOT NULL,
    attempt_number INTEGER NOT NULL,
    status VARCHAR(24) NOT NULL,
    at_reference VARCHAR(160),
    rejection_code VARCHAR(80),
    started_at TIMESTAMPTZ NOT NULL,
    completed_at TIMESTAMPTZ,
    response_digest CHAR(64),
    CONSTRAINT fk_fiscal_attempt_outbox FOREIGN KEY (business_id, document_id)
        REFERENCES fiscal_communication_outbox (business_id, document_id) ON DELETE RESTRICT,
    CONSTRAINT uq_fiscal_attempt_number UNIQUE (business_id, document_id, attempt_number),
    CONSTRAINT ck_fiscal_attempt_status CHECK (status IN ('in_progress', 'accepted', 'rejected', 'unknown')),
    CONSTRAINT ck_fiscal_attempt_number CHECK (attempt_number > 0)
);

CREATE INDEX IF NOT EXISTS ix_fiscal_documents_tenant_issue_date
    ON fiscal_documents (business_id, issue_date DESC);
CREATE INDEX IF NOT EXISTS ix_fiscal_events_tenant_document_time
    ON fiscal_document_events (business_id, document_id, occurred_at);

-- Append-only tables reject application bugs and accidental maintenance writes.
CREATE OR REPLACE FUNCTION reject_fiscal_mutation() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'Fiscal table % is append-only; operation % is forbidden', TG_TABLE_NAME, TG_OP;
END;
$$;

DROP TRIGGER IF EXISTS trg_fiscal_documents_immutable ON fiscal_documents;
CREATE TRIGGER trg_fiscal_documents_immutable
    BEFORE UPDATE OR DELETE ON fiscal_documents
    FOR EACH ROW EXECUTE FUNCTION reject_fiscal_mutation();

DROP TRIGGER IF EXISTS trg_fiscal_events_immutable ON fiscal_document_events;
CREATE TRIGGER trg_fiscal_events_immutable
    BEFORE UPDATE OR DELETE ON fiscal_document_events
    FOR EACH ROW EXECUTE FUNCTION reject_fiscal_mutation();

DROP TRIGGER IF EXISTS trg_fiscal_attempts_immutable ON fiscal_communication_attempts;
CREATE TRIGGER trg_fiscal_attempts_immutable
    BEFORE UPDATE OR DELETE ON fiscal_communication_attempts
    FOR EACH ROW EXECUTE FUNCTION reject_fiscal_mutation();
