using Microsoft.EntityFrameworkCore;

namespace SBM.BprApi.Data;

/// <summary>Applies idempotent schema compatibility changes and configured seed data.</summary>
public static class BakeryDatabaseInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<BakeryDbContext>();
        // EnsureCreated only creates the EF schema when the database has no tables.
        // It does not reconcile an existing schema; init.sql and the compatibility
        // statements below are responsible for existing deployments.
        db.Database.EnsureCreated();
        await using var transaction = await db.Database.BeginTransactionAsync();

        // init.sql only runs when PostgreSQL creates a new data volume.
        db.Database.ExecuteSqlRaw("""
                        ALTER TABLE bakery_settings
                DROP COLUMN IF EXISTS sms_provider,
                DROP COLUMN IF EXISTS sms_account_sid,
                DROP COLUMN IF EXISTS sms_auth_token,
                DROP COLUMN IF EXISTS sms_from_number,
                DROP COLUMN IF EXISTS sms_recipient_phone;
            DROP TABLE IF EXISTS sms_logs;
            DROP TABLE IF EXISTS twilio_accounts;
            ALTER TABLE bakery_settings ADD COLUMN IF NOT EXISTS ntfy_topic_protected VARCHAR(1000);
            ALTER TABLE bakery_settings DROP COLUMN IF EXISTS pushover_user_key_protected;
            ALTER TABLE staff_members
                ADD COLUMN IF NOT EXISTS email VARCHAR(255),
                ADD COLUMN IF NOT EXISTS phone VARCHAR(50),
                ADD COLUMN IF NOT EXISTS salary DECIMAL(10, 2),
                ADD COLUMN IF NOT EXISTS terminated_at DATE,
                ADD COLUMN IF NOT EXISTS ntfy_topic_protected VARCHAR(1000);
            ALTER TABLE staff_members DROP COLUMN IF EXISTS pushover_user_key_protected;
            ALTER TABLE appointments
                ADD COLUMN IF NOT EXISTS notification_staff_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
                ADD COLUMN IF NOT EXISTS notify_owner BOOLEAN NOT NULL DEFAULT FALSE;
            ALTER TABLE production_plans
                ADD COLUMN IF NOT EXISTS notification_staff_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
                ADD COLUMN IF NOT EXISTS notify_owner BOOLEAN NOT NULL DEFAULT FALSE;
            CREATE TABLE IF NOT EXISTS platform_notification_settings (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                ntfy_server_url VARCHAR(500) NOT NULL DEFAULT 'https://ntfy.sh',
                billing_reminder_topic_protected TEXT,
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            ALTER TABLE platform_notification_settings ADD COLUMN IF NOT EXISTS ntfy_server_url VARCHAR(500) NOT NULL DEFAULT 'https://ntfy.sh';
            ALTER TABLE platform_notification_settings ADD COLUMN IF NOT EXISTS billing_reminder_topic_protected TEXT;
            ALTER TABLE platform_notification_settings DROP COLUMN IF EXISTS pushover_application_token_protected;
            ALTER TABLE platform_notification_settings DROP COLUMN IF EXISTS billing_reminder_user_key_protected;
            ALTER TABLE bakeries ADD COLUMN IF NOT EXISTS business_type_slug VARCHAR(50) NOT NULL DEFAULT 'bakery';
            ALTER TABLE bakeries ADD COLUMN IF NOT EXISTS billing_plan VARCHAR(20) NOT NULL DEFAULT 'monthly';
            ALTER TABLE bakeries ADD COLUMN IF NOT EXISTS billing_due_date TIMESTAMPTZ;
            UPDATE bakeries SET billing_due_date = (created_at::date + 7)::timestamp AT TIME ZONE 'UTC' WHERE billing_due_date IS NULL;
            CREATE TABLE IF NOT EXISTS bakery_billing_payments (
                id UUID PRIMARY KEY,
                bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
                paid_at TIMESTAMPTZ NOT NULL,
                amount NUMERIC(10, 2) NOT NULL CHECK (amount > 0),
                reference VARCHAR(255),
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            CREATE INDEX IF NOT EXISTS idx_bakery_billing_payments_bakery_paid_at ON bakery_billing_payments(bakery_id, paid_at);
            CREATE TABLE IF NOT EXISTS ai_setup_daily_usage (
                user_id UUID NOT NULL,
                usage_date DATE NOT NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                PRIMARY KEY (user_id, usage_date)
            );
            ALTER TABLE products
                ADD COLUMN IF NOT EXISTS shelf_life_days INTEGER,
                ADD COLUMN IF NOT EXISTS is_day_old_discounted BOOLEAN NOT NULL DEFAULT FALSE,
                ADD COLUMN IF NOT EXISTS discount_percent DECIMAL(5, 2) NOT NULL DEFAULT 0;
            ALTER TABLE order_items ALTER COLUMN product_id DROP NOT NULL;
            ALTER TABLE order_items DROP CONSTRAINT IF EXISTS order_items_product_id_fkey;
            ALTER TABLE order_items ADD CONSTRAINT order_items_product_id_fkey
                FOREIGN KEY (product_id) REFERENCES products(id) ON DELETE SET NULL;
            ALTER TABLE production_plans
                ADD COLUMN IF NOT EXISTS planned_start_time TIME,
                ADD COLUMN IF NOT EXISTS fermentation_duration_minutes INTEGER;
            CREATE TABLE IF NOT EXISTS recipe_ingredients (
                id UUID PRIMARY KEY,
                product_id UUID NOT NULL REFERENCES products(id) ON DELETE CASCADE,
                inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
                quantity_per_unit DECIMAL(10, 3) NOT NULL CHECK (quantity_per_unit > 0),
                CONSTRAINT uq_recipe_ingredients_product_inventory UNIQUE (product_id, inventory_item_id)
            );
            CREATE TABLE IF NOT EXISTS custom_orders (
                id UUID PRIMARY KEY,
                bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
                customer_id UUID NOT NULL REFERENCES customers(id) ON DELETE RESTRICT,
                size VARCHAR(80) NOT NULL,
                portion_count INTEGER NOT NULL CHECK (portion_count BETWEEN 1 AND 500),
                flavor VARCHAR(160) NOT NULL,
                filling VARCHAR(160),
                decoration VARCHAR(2000) NOT NULL,
                reference_image_data_url TEXT,
                pickup_at TIMESTAMPTZ NOT NULL,
                deposit_amount NUMERIC(10, 2) NOT NULL CHECK (deposit_amount >= 0),
                deposit_paid NUMERIC(10, 2) NOT NULL DEFAULT 0 CHECK (deposit_paid >= 0 AND deposit_paid <= deposit_amount),
                status VARCHAR(30) NOT NULL DEFAULT 'awaiting_approval',
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            CREATE INDEX IF NOT EXISTS ix_custom_orders_bakery_pickup ON custom_orders(bakery_id, pickup_at);
            CREATE TABLE IF NOT EXISTS suppliers (
                id UUID PRIMARY KEY,
                bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
                name VARCHAR(160) NOT NULL,
                email VARCHAR(254),
                phone VARCHAR(50),
                address VARCHAR(500),
                notes VARCHAR(1000),
                is_active BOOLEAN NOT NULL DEFAULT TRUE,
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            CREATE INDEX IF NOT EXISTS ix_suppliers_bakery_name ON suppliers(bakery_id, name);
            CREATE TABLE IF NOT EXISTS purchase_orders (
                id UUID PRIMARY KEY,
                bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
                supplier_id UUID NOT NULL REFERENCES suppliers(id) ON DELETE RESTRICT,
                status VARCHAR(30) NOT NULL DEFAULT 'draft',
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
                ordered_at TIMESTAMPTZ,
                expected_at TIMESTAMPTZ,
                last_received_at TIMESTAMPTZ,
                notes VARCHAR(1000)
            );
            CREATE INDEX IF NOT EXISTS ix_purchase_orders_bakery_created ON purchase_orders(bakery_id, created_at);
            CREATE TABLE IF NOT EXISTS purchase_order_lines (
                id UUID PRIMARY KEY,
                purchase_order_id UUID NOT NULL REFERENCES purchase_orders(id) ON DELETE CASCADE,
                inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
                ordered_quantity NUMERIC(10, 3) NOT NULL CHECK (ordered_quantity > 0),
                received_quantity NUMERIC(10, 3) NOT NULL DEFAULT 0 CHECK (received_quantity >= 0 AND received_quantity <= ordered_quantity),
                unit_cost NUMERIC(10, 4) NOT NULL CHECK (unit_cost >= 0),
                CONSTRAINT uq_purchase_order_lines_order_item UNIQUE (purchase_order_id, inventory_item_id)
            );
            CREATE TABLE IF NOT EXISTS production_plan_deductions (
                production_plan_id UUID NOT NULL REFERENCES production_plans(id) ON DELETE CASCADE,
                inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
                quantity DECIMAL(10, 3) NOT NULL CHECK (quantity > 0),
                PRIMARY KEY (production_plan_id, inventory_item_id)
            );
            ALTER TABLE inventory ADD COLUMN IF NOT EXISTS is_active BOOLEAN NOT NULL DEFAULT TRUE;
            ALTER TABLE inventory ADD COLUMN IF NOT EXISTS shelf_life_days INTEGER;
            ALTER TABLE inventory ADD COLUMN IF NOT EXISTS created_at TIMESTAMPTZ NOT NULL DEFAULT NOW();
            ALTER TABLE products ALTER COLUMN shelf_life_days DROP NOT NULL;
            ALTER TABLE bakeries ADD COLUMN IF NOT EXISTS deletion_scheduled_at TIMESTAMPTZ;
            CREATE INDEX IF NOT EXISTS ix_bakeries_deletion_scheduled_at ON bakeries (deletion_scheduled_at);
            ALTER TABLE loyalty_accounts ADD COLUMN IF NOT EXISTS bakery_id UUID;
            UPDATE loyalty_accounts AS loyalty
            SET bakery_id = customer.bakery_id
            FROM customers AS customer
            WHERE loyalty.customer_id = customer.id
              AND loyalty.bakery_id IS DISTINCT FROM customer.bakery_id;
            ALTER TABLE loyalty_accounts ALTER COLUMN bakery_id SET NOT NULL;
            DO $$ BEGIN
                IF NOT EXISTS (
                    SELECT 1
                    FROM pg_constraint AS fk
                    WHERE fk.conrelid = 'loyalty_accounts'::regclass
                      AND fk.confrelid = 'bakeries'::regclass
                      AND fk.contype = 'f'
                      AND (
                          SELECT attribute.attnum
                          FROM pg_attribute AS attribute
                          WHERE attribute.attrelid = 'loyalty_accounts'::regclass
                            AND attribute.attname = 'bakery_id'
                      ) = ANY (fk.conkey)
                ) THEN
                    ALTER TABLE loyalty_accounts
                        ADD CONSTRAINT fk_loyalty_accounts_bakery
                        FOREIGN KEY (bakery_id) REFERENCES bakeries(id) ON DELETE CASCADE;
                END IF;
            END $$;
            DO $$ BEGIN
                IF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema()
                      AND table_name = 'inventory_movements'
                      AND column_name = 'inventory_id'
                ) AND NOT EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema()
                      AND table_name = 'inventory_movements'
                      AND column_name = 'inventory_item_id'
                ) THEN
                    ALTER TABLE inventory_movements RENAME COLUMN inventory_id TO inventory_item_id;
                ELSIF EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema()
                      AND table_name = 'inventory_movements'
                      AND column_name = 'inventory_id'
                ) AND EXISTS (
                    SELECT 1 FROM information_schema.columns
                    WHERE table_schema = current_schema()
                      AND table_name = 'inventory_movements'
                      AND column_name = 'inventory_item_id'
                ) THEN
                    IF EXISTS (
                        SELECT 1 FROM inventory_movements
                        WHERE inventory_id IS NOT NULL
                          AND inventory_item_id IS NOT NULL
                          AND inventory_id IS DISTINCT FROM inventory_item_id
                    ) THEN
                        RAISE EXCEPTION 'Conflicting inventory movement item IDs; reconcile inventory_id and inventory_item_id before starting BPR API.';
                    END IF;
                    UPDATE inventory_movements
                    SET inventory_item_id = inventory_id
                    WHERE inventory_item_id IS NULL AND inventory_id IS NOT NULL;
                END IF;
            END $$;
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS notification_logs (
                id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
                bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
                recipient VARCHAR(30) NOT NULL,
                message_body TEXT NOT NULL,
                type VARCHAR(50) DEFAULT 'expiration_alert',
                status VARCHAR(30) DEFAULT 'sent',
                alert_key TEXT,
                sent_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            ALTER TABLE notification_logs ALTER COLUMN recipient TYPE VARCHAR(50);
            """);
        db.Database.ExecuteSqlRaw("""
            ALTER TABLE notification_logs ADD COLUMN IF NOT EXISTS alert_key TEXT;
            CREATE UNIQUE INDEX IF NOT EXISTS idx_notification_logs_alert_key
                ON notification_logs (bakery_id, alert_key) WHERE alert_key IS NOT NULL;
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE INDEX IF NOT EXISTS idx_notification_logs_bakery ON notification_logs (bakery_id, sent_at);
            """);
        db.Database.ExecuteSqlRaw("""
            CREATE TABLE IF NOT EXISTS account_tiers (
                owner_user_id UUID PRIMARY KEY,
                tier VARCHAR(50) NOT NULL DEFAULT 'basic',
                updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            ALTER TABLE account_tiers DROP CONSTRAINT IF EXISTS account_tiers_tier_check;
            ALTER TABLE account_tiers ALTER COLUMN tier TYPE VARCHAR(50);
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
                (code, name, classification, business_limit, user_limit, updated_at)
            VALUES
                ('basic', 'Basic', 'commercial', 1, 3, NOW()),
                ('pro', 'Pro', 'commercial', 3, 10, NOW()),
                ('business', 'Business', 'commercial', 10, 50, NOW())
            ON CONFLICT (code) DO NOTHING;
            """);

        if (configuration.GetValue("Bootstrap:Test:Enabled", true))
        {
            var testUserIdValue = configuration["Bootstrap:Test:UserId"];
            var testBusinessIdValue = configuration["Bootstrap:Test:BusinessEntityId"];
            var testBusinessTypeSlug = configuration["Bootstrap:Test:BusinessTypeSlug"] ?? "bakery";
            if (!Guid.TryParse(testUserIdValue, out var configuredTestUserId) ||
                !Guid.TryParse(testBusinessIdValue, out var configuredTestBusinessId))
                throw new InvalidOperationException("Bootstrap test account and business IDs must be valid GUIDs.");

            await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO bakeries (
                id, owner_user_id, name, slug, business_type_slug, address_country, currency, timezone, is_active
            )
            VALUES (
                {configuredTestBusinessId}, {configuredTestUserId},
                'SBM Test Bakery', 'sbm-test-bakery', {testBusinessTypeSlug}, 'Portugal', 'EUR', 'Europe/Lisbon', TRUE
            )
            ON CONFLICT DO NOTHING;
            """);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE bakeries
            SET owner_user_id = {configuredTestUserId}
            WHERE id = {configuredTestBusinessId}
              AND owner_user_id = '00000000-0000-0000-0000-000000000000';
            """);
            var configuredBakery = await db.Bakeries.AsNoTracking()
            .SingleOrDefaultAsync(bakery => bakery.Id == configuredTestBusinessId);
            if (configuredBakery is null)
            throw new InvalidOperationException(
                "The configured test bakery ID conflicts with an existing bakery slug. Choose an unused Bootstrap:Test:BusinessEntityId.");
            if (configuredBakery.OwnerUserId != configuredTestUserId)
            throw new InvalidOperationException(
                "The configured test bakery ID belongs to another account. Choose the correct Bootstrap:Test:BusinessEntityId or reconcile its owner before startup.");

            await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO bakery_settings (bakery_id)
            VALUES ({configuredTestBusinessId})
            ON CONFLICT (bakery_id) DO NOTHING;
            """);
        }

        if (environment.IsDevelopment())
        {
            db.Database.ExecuteSqlRaw("""
                INSERT INTO bakeries (id, owner_user_id, name, slug, description, phone, email,
                                      address_street, address_city, address_zip, currency, timezone, is_active)
                VALUES (
                    '00000000-0000-0000-0000-000000000001',
                    '00000000-0000-0000-0000-000000000003',
                    'Sample Bakery',
                    'sample-bakery',
                    'A melhor padaria artesanal da cidade, com pães e bolos feitos com amor.',
                    '+351 912 345 678',
                    'owner@example.invalid',
                    'Rua das Padarias, 42',
                    'Lisboa',
                    '1000-001',
                    'EUR',
                    'Europe/Lisbon',
                    TRUE
                )
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO bakeries (id, owner_user_id, name, slug, description, phone, email,
                                      address_street, address_city, address_zip, currency, timezone, is_active)
                VALUES (
                    '00000000-0000-0000-0000-000000000002',
                    '00000000-0000-0000-0000-000000000003',
                    'Pastelaria & Confeitaria Demo',
                    'pastelaria-confeitaria-demo',
                    'Espaço demonstrativo de confeitaria, bolos personalizados e sobremesas.',
                    NULL,
                    NULL,
                    NULL,
                    'Lisboa',
                    NULL,
                    'EUR',
                    'Europe/Lisbon',
                    TRUE
                )
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO bakery_settings (bakery_id)
                VALUES ('00000000-0000-0000-0000-000000000002')
                ON CONFLICT (bakery_id) DO NOTHING;

                INSERT INTO product_categories (id, bakery_id, name, description, sort_order, icon)
                VALUES
                    ('10000000-0000-0000-0000-000000000005', '00000000-0000-0000-0000-000000000002', 'Bolos Decorados', 'Bolos personalizados para festas e eventos', 1, '🎂'),
                    ('10000000-0000-0000-0000-000000000006', '00000000-0000-0000-0000-000000000002', 'Sobremesas', 'Sobremesas e confeitaria fina', 2, '🍰')
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO products (id, bakery_id, category_id, name, description, price, cost_price,
                                      sku, unit, is_available, contains_gluten, contains_eggs, contains_lactose)
                VALUES
                    ('20000000-0000-0000-0000-000000000008', '00000000-0000-0000-0000-000000000002',
                     '10000000-0000-0000-0000-000000000005', 'Bolo de Aniversário Personalizado',
                     'Bolo por encomenda com opção de tema, recheio e decoração.', 45.00, NULL,
                     'CONF-BOLO-001', 'unit', TRUE, TRUE, TRUE, TRUE),
                    ('20000000-0000-0000-0000-000000000009', '00000000-0000-0000-0000-000000000002',
                     '10000000-0000-0000-0000-000000000006', 'Cheesecake de Frutos Vermelhos',
                     'Cheesecake artesanal com cobertura de frutos vermelhos.', 4.50, NULL,
                     'CONF-SOB-001', 'unit', TRUE, TRUE, TRUE, TRUE)
                ON CONFLICT (id) DO NOTHING;

                INSERT INTO inventory (id, bakery_id, name, description, unit, quantity, min_quantity, cost_per_unit)
                VALUES
                    ('30000000-0000-0000-0000-000000000008', '00000000-0000-0000-0000-000000000002', 'Farinha de trigo', 'Farinha para massas e bases', 'kg', 20, 5, 1.10),
                    ('30000000-0000-0000-0000-000000000009', '00000000-0000-0000-0000-000000000002', 'Ovos', 'Ovos frescos para confeção', 'unit', 120, 24, 0.25),
                    ('30000000-0000-0000-0000-000000000010', '00000000-0000-0000-0000-000000000002', 'Chocolate', 'Chocolate para recheios e cobertura', 'kg', 8, 2, 8.50),
                    ('30000000-0000-0000-0000-000000000011', '00000000-0000-0000-0000-000000000002', 'Queijo creme', 'Base para cheesecake e cremes', 'kg', 6, 2, 7.20)
                ON CONFLICT (id) DO NOTHING;


                """);

            if (!Guid.TryParse(configuration["Bootstrap:Test:UserId"], out var testUserId))
                throw new InvalidOperationException("Bootstrap test account user ID must be a valid GUID.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE bakeries
                SET owner_user_id = {testUserId}
                WHERE owner_user_id = '00000000-0000-0000-0000-000000000000'
                  AND id IN (
                      '00000000-0000-0000-0000-000000000001',
                      '00000000-0000-0000-0000-000000000002'
                  );
                """);
        }
        await transaction.CommitAsync();
    }
}
