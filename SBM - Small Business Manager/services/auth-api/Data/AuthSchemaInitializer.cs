using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace SBM.AuthApi.Data;

/// <summary>
/// Applies small, idempotent compatibility repairs for databases created before
/// EF migrations were introduced. PostgreSQL init scripts only run for new volumes.
/// </summary>
public static class AuthSchemaInitializer
{
    public static async Task EnsureAdminAccountSchemaAsync(
        this AuthDbContext db,
        CancellationToken cancellationToken = default)
    {
        await db.Database.ExecuteSqlRawAsync("""
            DO $$
            BEGIN
                -- Older installations used the singular name. Preserve the rows
                -- and let the canonical mapping below use the plural name.
                IF to_regclass(current_schema() || '.user_business_accesses') IS NULL
                   AND to_regclass(current_schema() || '.user_business_access') IS NOT NULL THEN
                    ALTER TABLE user_business_access RENAME TO user_business_accesses;
                ELSIF to_regclass(current_schema() || '.user_business_accesses') IS NOT NULL
                   AND to_regclass(current_schema() || '.user_business_access') IS NOT NULL THEN
                    -- Some partial upgrades created the canonical table without
                    -- moving the old rows. Merge them idempotently before reads
                    -- switch to the canonical name. Keep the legacy table as a
                    -- recoverable copy until operators remove it separately.
                    EXECUTE 'INSERT INTO user_business_accesses (
                        id, user_id, business_type_id, role_id,
                        business_entity_id, is_active, granted_at
                    ) SELECT id, user_id, business_type_id, role_id,
                        business_entity_id, is_active, granted_at
                      FROM user_business_access
                      ON CONFLICT DO NOTHING';
                END IF;
            END $$;
            """, cancellationToken);

        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS user_business_accesses (
                id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
                user_id UUID NOT NULL REFERENCES users(id) ON DELETE CASCADE,
                business_type_id INTEGER NOT NULL REFERENCES business_types(id) ON DELETE CASCADE,
                role_id INTEGER NOT NULL REFERENCES roles(id) ON DELETE RESTRICT,
                business_entity_id UUID NULL,
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                granted_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );

            CREATE INDEX IF NOT EXISTS idx_uba_user
                ON user_business_accesses (user_id);
            CREATE INDEX IF NOT EXISTS idx_uba_type
                ON user_business_accesses (business_type_id);
            """, cancellationToken);
    }

    public static async Task HashExistingRefreshTokensAsync(
        this AuthDbContext db,
        CancellationToken cancellationToken = default)
    {
        // Upgrade legacy rows in place so existing client cookies remain valid.
        var legacyTokens = await db.RefreshTokens
            .FromSqlRaw("SELECT * FROM refresh_tokens WHERE length(token) <> 64 OR token ~ '[^0-9A-Fa-f]'")
            .ToListAsync(cancellationToken);
        foreach (var token in legacyTokens)
        {
            token.TokenHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(token.TokenHash)));
        }

        if (legacyTokens.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }
}
