-- =============================================================================
-- Auth Database - Users, Roles, and Business Access
-- =============================================================================
-- This database is shared across all business types.
-- It controls who can log in and which business apps they have access to.

-- Enable the uuid extension for generating unique identifiers
CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- =============================================================================
-- Table: roles
-- =============================================================================
-- Defines the possible roles a user can have within a business.
-- "owner"    => full access to that business app
-- "employee" => limited access (e.g., can manage appointments but not settings)
CREATE TABLE IF NOT EXISTS roles (
    id          SERIAL PRIMARY KEY,
    name        VARCHAR(50) NOT NULL UNIQUE,
    description TEXT
);

INSERT INTO roles (name, description) VALUES
    ('admin',    'Platform administrator with access to all business types'),
    ('owner',    'Business owner with full access to their business app'),
    ('employee', 'Employee with day-to-day operational access')
ON CONFLICT (name) DO NOTHING;

-- =============================================================================
-- Table: users
-- =============================================================================
-- Stores platform-level user accounts.
-- Passwords are stored as bcrypt hashes; never in plain text.
CREATE TABLE IF NOT EXISTS users (
    id                  UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    email               VARCHAR(255) NOT NULL UNIQUE,
    password_hash       TEXT NOT NULL,
    full_name           VARCHAR(255) NOT NULL,
    phone               VARCHAR(30),
    avatar_url          TEXT,
    is_active           BOOLEAN NOT NULL DEFAULT TRUE,
    is_email_verified   BOOLEAN NOT NULL DEFAULT FALSE,
    is_platform_admin   BOOLEAN NOT NULL DEFAULT FALSE,
    account_tier        VARCHAR(50) NOT NULL DEFAULT 'basic',
    billing_plan        VARCHAR(20) NOT NULL DEFAULT 'monthly',
    billing_start_date  TIMESTAMPTZ NULL,
    use_authenticator   BOOLEAN NOT NULL DEFAULT FALSE,
    authenticator_secret_protected TEXT,
    pending_authenticator_secret_protected TEXT,
    authenticator_challenge_hash TEXT,
    authenticator_challenge_expires_at TIMESTAMPTZ,
    email_verify_token  TEXT,
    reset_token         TEXT,
    reset_token_expires TIMESTAMPTZ,
    deletion_scheduled_at TIMESTAMPTZ,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS billing_payments (
    id UUID PRIMARY KEY,
    user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    paid_at TIMESTAMPTZ NOT NULL,
    amount NUMERIC(10,2) NOT NULL,
    reference VARCHAR(255) NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS ix_billing_payments_user_id_paid_at ON billing_payments(user_id, paid_at);

CREATE TABLE IF NOT EXISTS account_tier_definitions (
    code VARCHAR(50) PRIMARY KEY,
    name VARCHAR(100) NOT NULL,
    classification VARCHAR(20) NOT NULL,
    business_limit INTEGER NOT NULL,
    user_limit INTEGER NOT NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
INSERT INTO account_tier_definitions
VALUES
    ('basic', 'Basic', 'commercial', 1, 3),
    ('pro', 'Pro', 'commercial', 3, 10),
    ('business', 'Business', 'commercial', 10, 50)
ON CONFLICT (code) DO NOTHING;

-- Index on email for fast lookups during authentication
CREATE INDEX IF NOT EXISTS idx_users_email ON users (email);
CREATE UNIQUE INDEX IF NOT EXISTS ux_users_email_normalized ON users (lower(btrim(email)));

-- =============================================================================
-- Table: refresh_tokens
-- =============================================================================
-- Stores refresh tokens for JWT-based authentication.
-- Tokens are rotated on each use (rolling refresh).
CREATE TABLE IF NOT EXISTS refresh_tokens (
    id          UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id     UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    token       TEXT NOT NULL UNIQUE,
    expires_at  TIMESTAMPTZ NOT NULL,
    revoked     BOOLEAN NOT NULL DEFAULT FALSE,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_refresh_tokens_user   ON refresh_tokens (user_id);
CREATE INDEX IF NOT EXISTS idx_refresh_tokens_token  ON refresh_tokens (token);

-- =============================================================================
-- Table: business_types
-- =============================================================================
-- Registry of all business types supported by the platform.
-- The catalog may include planned business types without an API yet.
CREATE TABLE IF NOT EXISTS business_types (
    id          SERIAL PRIMARY KEY,
    slug        VARCHAR(50) NOT NULL UNIQUE,  -- e.g. "bakery", "barbershop"
    name        VARCHAR(100) NOT NULL,         -- e.g. "Bakery", "Barbershop"
    icon        VARCHAR(100),                  -- icon name for the UI
    api_base_url TEXT,                         -- internal Docker service URL
    is_active   BOOLEAN NOT NULL DEFAULT TRUE,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

INSERT INTO business_types (slug, name, icon, api_base_url) VALUES
    ('bakery',                'Padarias, Pastelarias e Restaurantes', 'bakery-icon', 'http://bpr-api:8080'),
    ('pastry',                'Pastelarias',           'cake-icon',      'http://bpr-api:8080'),
    ('mercearia',             'Mercearias',           'grocery-icon',   'http://10.50.0.250:8080'),
    ('frutaria',              'Frutarias',            'fruit-icon',     'http://10.50.0.250:8080'),
    ('pequeno-restaurante',   'Restaurante',          'restaurant-icon','http://bpr-api:8080'),
    ('salao-beleza',          'Salões de beleza',     'salon-icon',     NULL)
ON CONFLICT (slug) DO UPDATE SET
    name = EXCLUDED.name,
    icon = EXCLUDED.icon,
    api_base_url = EXCLUDED.api_base_url,
    is_active = TRUE;

-- Retire inactive types without deleting permissions or historical references.
UPDATE business_types
SET is_active = FALSE
WHERE slug NOT IN ('bakery', 'pastry', 'mercearia', 'frutaria', 'pequeno-restaurante', 'salao-beleza');

-- =============================================================================
-- Table: user_business_access
-- =============================================================================
-- Many-to-many: which users have access to which business type, and with what role.
-- A user might own a bakery AND work as an employee in a barbershop.
CREATE TABLE IF NOT EXISTS user_business_accesses (
    id               UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    user_id          UUID    NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    business_type_id INTEGER NOT NULL REFERENCES business_types(id) ON DELETE CASCADE,
    role_id          INTEGER NOT NULL REFERENCES roles(id),
    business_entity_id UUID,   -- references the specific shop/store in the target DB
    is_active        BOOLEAN NOT NULL DEFAULT TRUE,
    granted_at       TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (user_id, business_type_id, business_entity_id)
);

CREATE INDEX IF NOT EXISTS idx_uba_user   ON user_business_accesses (user_id);
CREATE INDEX IF NOT EXISTS idx_uba_type   ON user_business_accesses (business_type_id);
