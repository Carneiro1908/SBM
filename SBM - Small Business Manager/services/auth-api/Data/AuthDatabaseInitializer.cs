using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Services;

namespace SBM.AuthApi.Data;

/// <summary>Applies idempotent schema compatibility changes and initial accounts.</summary>
public static class AuthDatabaseInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
        db.Database.Migrate();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.HashExistingRefreshTokensAsync();
        await db.EnsureAdminAccountSchemaAsync();
        db.Database.ExecuteSqlRaw("""
            ALTER TABLE users
                ADD COLUMN IF NOT EXISTS deletion_scheduled_at TIMESTAMPTZ NULL,
                ADD COLUMN IF NOT EXISTS billing_plan VARCHAR(20) NOT NULL DEFAULT 'monthly',
                ADD COLUMN IF NOT EXISTS billing_start_date TIMESTAMPTZ NULL,
                ADD COLUMN IF NOT EXISTS use_authenticator BOOLEAN,
                ADD COLUMN IF NOT EXISTS is_platform_admin BOOLEAN NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS account_tier VARCHAR(50) NOT NULL DEFAULT 'basic',
                ADD COLUMN IF NOT EXISTS authenticator_secret_protected TEXT NULL,
                ADD COLUMN IF NOT EXISTS pending_authenticator_secret_protected TEXT NULL,
                ADD COLUMN IF NOT EXISTS authenticator_challenge_hash TEXT NULL,
                ADD COLUMN IF NOT EXISTS authenticator_challenge_expires_at TIMESTAMPTZ NULL;
            ALTER TABLE users ALTER COLUMN account_tier TYPE VARCHAR(50);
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
            ALTER TABLE account_tier_definitions DROP COLUMN IF EXISTS sms_limit;
            INSERT INTO account_tier_definitions
                (code, name, classification, business_limit, user_limit)
            VALUES
                ('basic', 'Basic', 'commercial', 1, 3),
                ('pro', 'Pro', 'commercial', 3, 10),
                ('business', 'Business', 'commercial', 10, 50)
            ON CONFLICT (code) DO NOTHING;
            """);
        db.Database.ExecuteSqlRaw("""
            DO $$
            BEGIN
                UPDATE users SET use_authenticator = FALSE WHERE use_authenticator IS NULL;
                ALTER TABLE users ALTER COLUMN use_authenticator SET DEFAULT FALSE;
                ALTER TABLE users ALTER COLUMN use_authenticator SET NOT NULL;
            END $$;
            """);
        db.Database.ExecuteSqlRaw("""
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM users
                    WHERE email IS NOT NULL AND btrim(email) <> ''
                    GROUP BY lower(btrim(email)) HAVING COUNT(*) > 1
                ) THEN
                    RAISE EXCEPTION 'Duplicate user emails after normalization; resolve duplicates before starting Auth API.';
                END IF;
            END $$;
            CREATE UNIQUE INDEX IF NOT EXISTS ux_users_email_normalized
                ON users (lower(btrim(email)));
            """);
        db.Database.ExecuteSqlRaw("""
            -- Preserve existing salon permissions while moving the catalog slug.
            UPDATE business_types SET slug = 'salao-beleza' WHERE slug = 'salon'
                AND NOT EXISTS (SELECT 1 FROM business_types WHERE slug = 'salao-beleza');

            INSERT INTO business_types (slug, name, icon, api_base_url, is_active) VALUES
                ('bakery', 'Padarias, Pastelarias e Restaurantes', 'bakery-icon', 'http://bpr-api:8080', TRUE),
                ('pastry', 'Pastelarias', 'cake-icon', 'http://bpr-api:8080', TRUE),
                ('mercearia', 'Mercearias', 'grocery-icon', 'http://10.50.0.250:8080', TRUE),
                ('frutaria', 'Frutarias', 'fruit-icon', 'http://10.50.0.250:8080', TRUE),
                ('pequeno-restaurante', 'Restaurante', 'restaurant-icon', 'http://bpr-api:8080', TRUE),
                ('salao-beleza', 'Salões de beleza', 'salon-icon', NULL, TRUE)
            ON CONFLICT (slug) DO UPDATE SET
                name = EXCLUDED.name,
                icon = EXCLUDED.icon,
                api_base_url = EXCLUDED.api_base_url,
                is_active = TRUE;

            UPDATE business_types SET is_active = FALSE
            WHERE slug NOT IN ('bakery', 'pastry', 'mercearia', 'frutaria', 'pequeno-restaurante', 'salao-beleza');
            """);
        var bootstrapper = scope.ServiceProvider.GetRequiredService<AccountBootstrapper>();
        await bootstrapper.EnsureInitialAccountsAsync();
        await transaction.CommitAsync();
    }
}
