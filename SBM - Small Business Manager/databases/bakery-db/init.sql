-- =============================================================================
-- Bakery Database - Full bakery management schema
-- =============================================================================
-- This database is dedicated exclusively to bakery business data.
-- It is isolated from other business types for security and scalability.

CREATE EXTENSION IF NOT EXISTS "uuid-ossp";

-- =============================================================================
-- Table: bakeries
-- =============================================================================
-- Represents a single bakery business registered on the platform.
CREATE TABLE IF NOT EXISTS bakeries (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    owner_user_id   UUID NOT NULL,           -- references users.id in the auth DB
    name            VARCHAR(255) NOT NULL,
    slug            VARCHAR(100) NOT NULL UNIQUE, -- URL-friendly name
    business_type_slug VARCHAR(50) NOT NULL DEFAULT 'bakery',
    description     TEXT,
    logo_url        TEXT,
    cover_image_url TEXT,
    phone           VARCHAR(30),
    email           VARCHAR(255),
    address_street  VARCHAR(255),
    address_city    VARCHAR(100),
    address_zip     VARCHAR(20),
    address_country VARCHAR(100) DEFAULT 'Portugal',
    latitude        DECIMAL(10, 8),
    longitude       DECIMAL(11, 8),
    currency        CHAR(3) NOT NULL DEFAULT 'EUR',
    timezone        VARCHAR(50) NOT NULL DEFAULT 'Europe/Lisbon',
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    deletion_scheduled_at TIMESTAMPTZ,
    billing_plan     VARCHAR(20) NOT NULL DEFAULT 'monthly',
    billing_due_date TIMESTAMPTZ,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS ix_bakeries_deletion_scheduled_at ON bakeries (deletion_scheduled_at);

CREATE TABLE IF NOT EXISTS bakery_billing_payments (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    paid_at TIMESTAMPTZ NOT NULL,
    amount NUMERIC(10, 2) NOT NULL CHECK (amount > 0),
    reference VARCHAR(255),
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
CREATE INDEX IF NOT EXISTS idx_bakery_billing_payments_bakery_paid_at ON bakery_billing_payments(bakery_id, paid_at);

-- =============================================================================
-- Table: bakery_settings
-- =============================================================================
-- Configurable settings for each bakery (one row per bakery).
CREATE TABLE IF NOT EXISTS bakery_settings (
    bakery_id                   UUID PRIMARY KEY REFERENCES bakeries(id) ON DELETE CASCADE,
    -- Working hours (JSON: { "monday": {"open": "07:00", "close": "19:00"}, ... })
    working_hours               JSONB NOT NULL DEFAULT '{}',
    -- Appointment slot duration in minutes (e.g., 30)
    appointment_slot_minutes    INTEGER NOT NULL DEFAULT 30,
    -- Max number of concurrent appointments per slot
    max_concurrent_appointments INTEGER NOT NULL DEFAULT 1,
    -- How far in advance (days) customers can book
    booking_window_days         INTEGER NOT NULL DEFAULT 30,
    -- Minimum advance notice (hours) required to make a booking
    min_notice_hours            INTEGER NOT NULL DEFAULT 1,
    -- Whether online bookings are enabled
    online_booking_enabled      BOOLEAN NOT NULL DEFAULT TRUE,
    -- Custom cancellation policy text
    cancellation_policy         TEXT,
    ntfy_topic_protected VARCHAR(1000),
    updated_at                  TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE TABLE IF NOT EXISTS platform_notification_settings (
    id INTEGER PRIMARY KEY CHECK (id = 1),
    ntfy_server_url VARCHAR(500) NOT NULL DEFAULT 'https://ntfy.sh',
    billing_reminder_topic_protected TEXT,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);


CREATE TABLE IF NOT EXISTS account_tiers (
    owner_user_id UUID PRIMARY KEY,
    tier VARCHAR(50) NOT NULL DEFAULT 'basic',
    updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    CHECK (length(tier) > 0)
);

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

CREATE TABLE IF NOT EXISTS ai_setup_daily_usage (
    user_id UUID NOT NULL,
    usage_date DATE NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    PRIMARY KEY (user_id, usage_date)
);

-- =============================================================================
-- Table: staff_members
-- =============================================================================
-- Employees of a bakery. Maps to a user in the auth database.
CREATE TABLE IF NOT EXISTS staff_members (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    user_id         UUID NOT NULL,           -- references users.id in the auth DB
    display_name    VARCHAR(100) NOT NULL,
    role            VARCHAR(50) NOT NULL DEFAULT 'baker', -- baker, cashier, manager
    bio             TEXT,
    avatar_url      TEXT,
    email           VARCHAR(255),
    phone           VARCHAR(50),
    salary          DECIMAL(10, 2),
    terminated_at   DATE,
    ntfy_topic_protected VARCHAR(1000),
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    hired_at        DATE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (bakery_id, user_id)
);
ALTER TABLE staff_members ADD COLUMN IF NOT EXISTS email VARCHAR(255), ADD COLUMN IF NOT EXISTS phone VARCHAR(50), ADD COLUMN IF NOT EXISTS ntfy_topic_protected VARCHAR(1000);

-- =============================================================================
-- Table: product_categories
-- =============================================================================
-- Product groupings (e.g., Bread, Pastries, Cakes, Drinks).
CREATE TABLE IF NOT EXISTS product_categories (
    id          UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id   UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    name        VARCHAR(100) NOT NULL,
    description TEXT,
    sort_order  INTEGER NOT NULL DEFAULT 0,
    icon        VARCHAR(50),
    is_active   BOOLEAN NOT NULL DEFAULT TRUE
);

-- =============================================================================
-- Table: products
-- =============================================================================
-- Products available in the bakery (both for ordering and display).
CREATE TABLE IF NOT EXISTS products (
    id                  UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id           UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    category_id         UUID REFERENCES product_categories(id) ON DELETE SET NULL,
    name                VARCHAR(255) NOT NULL,
    description         TEXT,
    price               DECIMAL(10, 2) NOT NULL,
    cost_price          DECIMAL(10, 2),         -- for margin calculation
    image_url           TEXT,
    sku                 VARCHAR(50),
    unit                VARCHAR(20) DEFAULT 'unit',  -- unit, kg, slice
    is_available        BOOLEAN NOT NULL DEFAULT TRUE,
    is_featured         BOOLEAN NOT NULL DEFAULT FALSE,
    -- Nutritional information (stored as JSON for flexibility)
    nutrition_info      JSONB,
    -- Allergen flags
    contains_gluten     BOOLEAN DEFAULT FALSE,
    contains_lactose    BOOLEAN DEFAULT FALSE,
    contains_eggs       BOOLEAN DEFAULT FALSE,
    contains_nuts       BOOLEAN DEFAULT FALSE,
    is_vegan            BOOLEAN DEFAULT FALSE,
    -- Shelf-life and legacy discount columns retained for existing database compatibility.
    shelf_life_days     INTEGER,
    is_day_old_discounted BOOLEAN NOT NULL DEFAULT FALSE,
    discount_percent    DECIMAL(5, 2) NOT NULL DEFAULT 0,
    sort_order          INTEGER NOT NULL DEFAULT 0,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_products_bakery    ON products (bakery_id);
CREATE INDEX IF NOT EXISTS idx_products_category  ON products (category_id);
CREATE INDEX IF NOT EXISTS idx_products_available ON products (bakery_id, is_available);

-- =============================================================================
-- Table: customers
-- =============================================================================
-- Customers of a specific bakery. A platform user may be a customer at many bakeries.
CREATE TABLE IF NOT EXISTS customers (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    user_id         UUID,                   -- optional: if the customer has a platform account
    full_name       VARCHAR(255) NOT NULL,
    email           VARCHAR(255),
    phone           VARCHAR(30),
    notes           TEXT,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    UNIQUE (bakery_id, email)
);

CREATE INDEX IF NOT EXISTS idx_customers_bakery ON customers (bakery_id);
CREATE INDEX IF NOT EXISTS idx_customers_user   ON customers (user_id);

-- =============================================================================
-- Table: loyalty_accounts
-- =============================================================================
-- Loyalty points ledger for customers.
CREATE TABLE IF NOT EXISTS loyalty_accounts (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    customer_id     UUID NOT NULL UNIQUE REFERENCES customers(id) ON DELETE CASCADE,
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    points_balance  INTEGER NOT NULL DEFAULT 0,
    total_earned    INTEGER NOT NULL DEFAULT 0,
    total_redeemed  INTEGER NOT NULL DEFAULT 0,
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- =============================================================================
-- Table: services
-- =============================================================================
-- Bookable services offered by the bakery (e.g., custom cake orders, bread classes).
CREATE TABLE IF NOT EXISTS services (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    name            VARCHAR(255) NOT NULL,
    description     TEXT,
    price           DECIMAL(10, 2),
    duration_minutes INTEGER NOT NULL DEFAULT 60,
    is_online       BOOLEAN NOT NULL DEFAULT TRUE,
    color           VARCHAR(7) DEFAULT '#4A90D9',  -- calendar color hex
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- =============================================================================
-- Table: appointments
-- =============================================================================
-- Customer bookings for bakery services.
CREATE TABLE IF NOT EXISTS appointments (
    id                  UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id           UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    service_id          UUID NOT NULL REFERENCES services(id),
    customer_id         UUID NOT NULL REFERENCES customers(id),
    staff_member_id     UUID REFERENCES staff_members(id),
    scheduled_at        TIMESTAMPTZ NOT NULL,
    ends_at             TIMESTAMPTZ NOT NULL,
    status              VARCHAR(30) NOT NULL DEFAULT 'pending',
    -- pending, confirmed, in_progress, completed, cancelled, no_show
    notes               TEXT,               -- internal notes by staff
    customer_notes      TEXT,               -- notes left by the customer
    cancellation_reason TEXT,
    reminder_sent       BOOLEAN NOT NULL DEFAULT FALSE,
    notification_staff_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
    notify_owner        BOOLEAN NOT NULL DEFAULT FALSE,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_appointments_bakery      ON appointments (bakery_id);
CREATE INDEX IF NOT EXISTS idx_appointments_customer    ON appointments (customer_id);
CREATE INDEX IF NOT EXISTS idx_appointments_scheduled   ON appointments (bakery_id, scheduled_at);
CREATE INDEX IF NOT EXISTS idx_appointments_status      ON appointments (bakery_id, status);

-- =============================================================================
-- Table: orders
-- =============================================================================
-- Pre-orders for bakery products.
CREATE TABLE IF NOT EXISTS orders (
    id                  UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id           UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    customer_id         UUID NOT NULL REFERENCES customers(id),
    order_number        SERIAL,             -- human-readable sequential order number
    status              VARCHAR(30) NOT NULL DEFAULT 'pending',
    -- pending, confirmed, preparing, ready, delivered, cancelled
    subtotal            DECIMAL(10, 2) NOT NULL DEFAULT 0,
    discount_amount     DECIMAL(10, 2) NOT NULL DEFAULT 0,
    tax_amount          DECIMAL(10, 2) NOT NULL DEFAULT 0,
    total_amount        DECIMAL(10, 2) NOT NULL DEFAULT 0,
    payment_method      VARCHAR(30),        -- cash, card, transfer, mbway
    payment_status      VARCHAR(20) NOT NULL DEFAULT 'unpaid',
    pickup_at           TIMESTAMPTZ,        -- scheduled pickup time
    delivery_address    TEXT,
    delivery_type       VARCHAR(20) DEFAULT 'pickup',  -- pickup, delivery
    notes               TEXT,
    created_at          TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at          TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_orders_bakery   ON orders (bakery_id);
CREATE INDEX IF NOT EXISTS idx_orders_customer ON orders (customer_id);
CREATE INDEX IF NOT EXISTS idx_orders_status   ON orders (bakery_id, status);

-- =============================================================================
-- Table: order_items
-- =============================================================================
-- Line items for each order.
CREATE TABLE IF NOT EXISTS order_items (
    id          UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    order_id    UUID NOT NULL REFERENCES orders(id) ON DELETE CASCADE,
    product_id  UUID REFERENCES products(id) ON DELETE SET NULL,
    quantity    DECIMAL(10, 3) NOT NULL,
    unit_price  DECIMAL(10, 2) NOT NULL,
    total_price DECIMAL(10, 2) NOT NULL,
    notes       TEXT       -- special instructions for this item
);

CREATE TABLE IF NOT EXISTS custom_orders (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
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

CREATE INDEX IF NOT EXISTS idx_order_items_order ON order_items (order_id);

-- =============================================================================
-- Table: inventory
-- =============================================================================
-- Track raw material stock levels.
CREATE TABLE IF NOT EXISTS inventory (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    name            VARCHAR(255) NOT NULL,
    description     TEXT,
    unit            VARCHAR(20) NOT NULL,   -- kg, litre, unit
    quantity        DECIMAL(10, 3) NOT NULL DEFAULT 0,
    min_quantity    DECIMAL(10, 3) DEFAULT 0,   -- triggers low-stock alert
    cost_per_unit   DECIMAL(10, 4),
    shelf_life_days INTEGER,
    is_active       BOOLEAN NOT NULL DEFAULT TRUE,
    supplier_name   VARCHAR(255),
    supplier_contact VARCHAR(255),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_inventory_bakery ON inventory (bakery_id);

-- =============================================================================
-- Table: inventory_movements
-- =============================================================================
-- Audit log for all stock changes (in/out).
CREATE TABLE IF NOT EXISTS inventory_movements (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE CASCADE,
    staff_user_id   UUID,                   -- who recorded this movement
    movement_type   VARCHAR(20) NOT NULL,   -- purchase, usage, adjustment, waste
    quantity        DECIMAL(10, 3) NOT NULL, -- positive = in, negative = out
    unit_cost       DECIMAL(10, 4),
    reference       TEXT,                   -- e.g., order ID, supplier invoice
    notes           TEXT,
    notification_staff_ids JSONB NOT NULL DEFAULT '[]'::jsonb,
    notify_owner    BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

-- =============================================================================
-- Table: production_plans
-- =============================================================================
-- Daily or weekly baking production schedule.
CREATE TABLE IF NOT EXISTS recipe_ingredients (
    id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
    product_id UUID NOT NULL REFERENCES products(id) ON DELETE CASCADE,
    inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
    quantity_per_unit DECIMAL(10, 3) NOT NULL CHECK (quantity_per_unit > 0),
    CONSTRAINT uq_recipe_ingredients_product_inventory UNIQUE (product_id, inventory_item_id)
);

CREATE TABLE IF NOT EXISTS production_plans (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    product_id      UUID NOT NULL REFERENCES products(id),
    planned_for     DATE NOT NULL,
    planned_start_time TIME,
    fermentation_duration_minutes INTEGER,
    shift           VARCHAR(20) DEFAULT 'morning',  -- morning, afternoon, evening
    planned_qty     DECIMAL(10, 3) NOT NULL,
    produced_qty    DECIMAL(10, 3),
    status          VARCHAR(20) NOT NULL DEFAULT 'planned',
    -- planned, in_progress, done, cancelled
    notes           TEXT,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_prod_plans_bakery ON production_plans (bakery_id, planned_for);

CREATE TABLE IF NOT EXISTS production_plan_deductions (
    production_plan_id UUID NOT NULL REFERENCES production_plans(id) ON DELETE CASCADE,
    inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
    quantity DECIMAL(10, 3) NOT NULL CHECK (quantity > 0),
    PRIMARY KEY (production_plan_id, inventory_item_id)
);

-- =============================================================================
-- Table: waste_records
-- =============================================================================
-- Shrinkage, expired inventory, and unsold day-old waste tracking.
CREATE TABLE IF NOT EXISTS waste_records (
    id                    UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id             UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    product_id            UUID REFERENCES products(id) ON DELETE SET NULL,
    inventory_item_id     UUID REFERENCES inventory(id) ON DELETE SET NULL,
    quantity              DECIMAL(10, 3) NOT NULL,
    unit                  VARCHAR(20) DEFAULT 'unit',
    estimated_loss_amount DECIMAL(10, 2) NOT NULL DEFAULT 0,
    reason                VARCHAR(30) NOT NULL DEFAULT 'expired', -- expired, damaged, day_old_unsold, overproduction
    recorded_date         DATE NOT NULL DEFAULT CURRENT_DATE,
    notes                 TEXT
);

CREATE INDEX IF NOT EXISTS idx_waste_records_bakery ON waste_records (bakery_id, recorded_date);

-- =============================================================================
-- Table: financial_transactions
-- =============================================================================
-- General ledger for income and expenses.
CREATE TABLE IF NOT EXISTS financial_transactions (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    order_id        UUID REFERENCES orders(id) ON DELETE SET NULL,
    type            VARCHAR(20) NOT NULL,   -- income, expense
    category        VARCHAR(50),            -- sales, payroll, rent, supplies, etc.
    amount          DECIMAL(10, 2) NOT NULL,
    description     TEXT,
    transaction_date DATE NOT NULL DEFAULT CURRENT_DATE,
    payment_method  VARCHAR(30),
    reference       TEXT,                   -- receipt number, invoice
    created_by      UUID,                   -- staff user ID
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_fin_txn_bakery ON financial_transactions (bakery_id, transaction_date);

-- =============================================================================
-- Table: notifications
-- =============================================================================
-- In-app notifications for bakery staff.
CREATE TABLE IF NOT EXISTS notifications (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    user_id         UUID NOT NULL,           -- recipient (auth DB)
    title           VARCHAR(255) NOT NULL,
    body            TEXT,
    type            VARCHAR(50),            -- appointment, order, inventory, system
    reference_id    UUID,                   -- related entity ID
    is_read         BOOLEAN NOT NULL DEFAULT FALSE,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_notifications_user ON notifications (user_id, is_read);

-- =============================================================================
-- Table: notification_logs
-- =============================================================================
CREATE TABLE IF NOT EXISTS notification_logs (
    id              UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    bakery_id       UUID NOT NULL REFERENCES bakeries(id) ON DELETE CASCADE,
    recipient VARCHAR(50) NOT NULL,
    message_body    TEXT NOT NULL,
    type            VARCHAR(50) DEFAULT 'expiration_alert',
    status          VARCHAR(30) DEFAULT 'sent',
    alert_key       TEXT,
    sent_at         TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_notification_logs_bakery ON notification_logs (bakery_id, sent_at);
CREATE UNIQUE INDEX IF NOT EXISTS idx_notification_logs_alert_key
    ON notification_logs (bakery_id, alert_key) WHERE alert_key IS NOT NULL;

-- =============================================================================
-- Seed data: Demo bakery for development and testing
-- =============================================================================
-- DEMO_BAKERY_ID = 00000000-0000-0000-0000-000000000001
-- This matches the DEMO_BAKERY_ID constant in BakeryApp.tsx

-- Insert the demo bakery (uses a fixed UUID so the frontend hardcoded ID works)
INSERT INTO bakeries (id, owner_user_id, name, slug, description, phone, email,
                      address_street, address_city, address_zip, currency, timezone, is_active)
VALUES (
    '00000000-0000-0000-0000-000000000001',
    '00000000-0000-0000-0000-000000000000',  -- placeholder owner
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

-- Supplier purchasing ledger. Purchase lines preserve each supplier's quoted unit cost.
CREATE TABLE IF NOT EXISTS suppliers (
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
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
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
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
    id UUID PRIMARY KEY DEFAULT uuid_generate_v4(),
    purchase_order_id UUID NOT NULL REFERENCES purchase_orders(id) ON DELETE CASCADE,
    inventory_item_id UUID NOT NULL REFERENCES inventory(id) ON DELETE RESTRICT,
    ordered_quantity NUMERIC(10, 3) NOT NULL CHECK (ordered_quantity > 0),
    received_quantity NUMERIC(10, 3) NOT NULL DEFAULT 0 CHECK (received_quantity >= 0 AND received_quantity <= ordered_quantity),
    unit_cost NUMERIC(10, 4) NOT NULL CHECK (unit_cost >= 0),
    CONSTRAINT uq_purchase_order_lines_order_item UNIQUE (purchase_order_id, inventory_item_id)
);

-- Default settings for the demo bakery
INSERT INTO bakery_settings (bakery_id, working_hours, appointment_slot_minutes,
                             max_concurrent_appointments, booking_window_days,
                             min_notice_hours, online_booking_enabled)
VALUES (
    '00000000-0000-0000-0000-000000000001',
    '{"monday":{"open":"07:00","close":"19:00"},"tuesday":{"open":"07:00","close":"19:00"},"wednesday":{"open":"07:00","close":"19:00"},"thursday":{"open":"07:00","close":"19:00"},"friday":{"open":"07:00","close":"20:00"},"saturday":{"open":"08:00","close":"17:00"},"sunday":{"closed":true}}',
    30, 2, 30, 2, TRUE
)
ON CONFLICT (bakery_id) DO NOTHING;

-- Independent demo workspace for pastry and confectionery businesses.
INSERT INTO bakeries (id, owner_user_id, name, slug, description, address_city, currency, timezone, is_active)
VALUES (
    '00000000-0000-0000-0000-000000000002',
    '00000000-0000-0000-0000-000000000000',
    'Pastelaria & Confeitaria Demo',
    'pastelaria-confeitaria-demo',
    'Espaço demonstrativo de confeitaria, bolos personalizados e sobremesas.',
    'Lisboa',
    'EUR',
    'Europe/Lisbon',
    TRUE
)
ON CONFLICT (id) DO NOTHING;

INSERT INTO bakery_settings (bakery_id)
VALUES ('00000000-0000-0000-0000-000000000002')
ON CONFLICT (bakery_id) DO NOTHING;

-- Product categories
INSERT INTO product_categories (id, bakery_id, name, description, sort_order, icon)
VALUES
    ('10000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001', 'Pães', 'Pães artesanais frescos', 1, '🍞'),
    ('10000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 'Pastelaria', 'Croissants, pastéis e doces', 2, '🥐'),
    ('10000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 'Bolos', 'Bolos personalizados e de aniversário', 3, '🎂'),
    ('10000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001', 'Bebidas', 'Café, chás e sumos naturais', 4, '☕')
ON CONFLICT (id) DO NOTHING;

INSERT INTO product_categories (id, bakery_id, name, description, sort_order, icon)
VALUES
    ('10000000-0000-0000-0000-000000000005', '00000000-0000-0000-0000-000000000002', 'Bolos Decorados', 'Bolos personalizados para festas e eventos', 1, '🎂'),
    ('10000000-0000-0000-0000-000000000006', '00000000-0000-0000-0000-000000000002', 'Sobremesas', 'Sobremesas e confeitaria fina', 2, '🍰')
ON CONFLICT (id) DO NOTHING;

-- Products
INSERT INTO products (id, bakery_id, category_id, name, description, price, cost_price,
                      sku, unit, is_available, is_featured, contains_gluten, contains_eggs, sort_order)
VALUES
    ('20000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000001',
     'Pão de Centeio Artesanal', 'Pão denso com massa azeda, crosta crocante. Cozido em forno a lenha.',
     3.50, 1.20, 'PAO-001', 'unit', TRUE, TRUE, TRUE, FALSE, 1),

    ('20000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000001',
     'Baguete Francesa', 'Baguete clássica com miolo macio e casca dourada.',
     1.80, 0.60, 'PAO-002', 'unit', TRUE, FALSE, TRUE, FALSE, 2),

    ('20000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000002',
     'Croissant de Amêndoa', 'Croissant amanteigado recheado com creme de amêndoa.',
     2.20, 0.80, 'PAST-001', 'unit', TRUE, TRUE, TRUE, TRUE, 1),

    ('20000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000002',
     'Pastel de Nata', 'Pastel de nata tradicional com canela. Receita secreta da casa.',
     1.50, 0.45, 'PAST-002', 'unit', TRUE, TRUE, TRUE, TRUE, 2),

    ('20000000-0000-0000-0000-000000000005', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000003',
     'Bolo de Chocolate', 'Bolo húmido de chocolate belga com ganache. Para encomenda.',
     18.00, 7.00, 'BOLO-001', 'unit', TRUE, FALSE, TRUE, TRUE, 1),

    ('20000000-0000-0000-0000-000000000006', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000003',
     'Bolo de Aniversário Personalizado', 'Bolo para ocasiões especiais, personalizável. Mín 48h de antecedência.',
     35.00, 12.00, 'BOLO-002', 'unit', TRUE, TRUE, TRUE, TRUE, 2),

    ('20000000-0000-0000-0000-000000000007', '00000000-0000-0000-0000-000000000001',
     '10000000-0000-0000-0000-000000000004',
     'Café Expresso', 'Café torrado na casa, intenso e aromático.',
     1.00, 0.25, 'BEB-001', 'unit', TRUE, FALSE, FALSE, FALSE, 1)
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

-- Inventory items (matérias-primas)
INSERT INTO inventory (id, bakery_id, name, description, unit, quantity, min_quantity, cost_per_unit, supplier_name)
VALUES
    ('30000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     'Farinha de Trigo T65', 'Farinha para pão branco e baguetes', 'kg', 45.000, 10.000, 0.8500, 'Moagem Rolão'),
    ('30000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     'Farinha de Centeio', 'Farinha escura para pão de centeio', 'kg', 8.500, 10.000, 1.2000, 'Moagem Rolão'),
    ('30000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     'Manteiga Francesa', 'Manteiga 82% gordura para pastelaria', 'kg', 12.000, 5.000, 6.5000, 'Distribuidor Lactimel'),
    ('30000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001',
     'Ovos Biológicos', 'Ovos M de galinha do campo', 'unit', 120, 30, 0.3500, 'Quinta do Vale'),
    ('30000000-0000-0000-0000-000000000005', '00000000-0000-0000-0000-000000000001',
     'Chocolate Belga 70%', 'Cobertura de chocolate para bolos', 'kg', 3.200, 2.000, 12.0000, 'Callebaut Portugal'),
    ('30000000-0000-0000-0000-000000000006', '00000000-0000-0000-0000-000000000001',
     'Açúcar Branco', 'Açúcar granulado para confeitaria', 'kg', 25.000, 8.000, 0.9000, 'Refinações de Açúcar'),
    ('30000000-0000-0000-0000-000000000007', '00000000-0000-0000-0000-000000000001',
     'Levedura Fresca', 'Fermento de padeiro para massas levedadas', 'kg', 1.500, 0.500, 4.5000, 'Fermipan')
ON CONFLICT (id) DO NOTHING;

INSERT INTO inventory (id, bakery_id, name, description, unit, quantity, min_quantity, cost_per_unit)
VALUES
    ('30000000-0000-0000-0000-000000000008', '00000000-0000-0000-0000-000000000002', 'Farinha de trigo', 'Farinha para massas e bases', 'kg', 20, 5, 1.10),
    ('30000000-0000-0000-0000-000000000009', '00000000-0000-0000-0000-000000000002', 'Ovos', 'Ovos frescos para confeção', 'unit', 120, 24, 0.25),
    ('30000000-0000-0000-0000-000000000010', '00000000-0000-0000-0000-000000000002', 'Chocolate', 'Chocolate para recheios e cobertura', 'kg', 8, 2, 8.50),
    ('30000000-0000-0000-0000-000000000011', '00000000-0000-0000-0000-000000000002', 'Queijo creme', 'Base para cheesecake e cremes', 'kg', 6, 2, 7.20)
ON CONFLICT (id) DO NOTHING;



-- Bookable services (for appointments)
INSERT INTO services (id, bakery_id, name, description, price, duration_minutes, is_online, color, is_active)
VALUES
    ('40000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     'Degustação de Bolos', 'Sessão de prova para escolha de bolo de casamento ou evento.', 25.00, 60, TRUE, '#f59e0b', TRUE),
    ('40000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     'Consulta de Bolo Personalizado', 'Reunião para definir design, sabor e decoração de bolo especial.', 0.00, 30, TRUE, '#3b82f6', TRUE),
    ('40000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     'Workshop de Pastelaria', 'Aprenda a fazer croissants e pastéis de nata com os nossos padeiros.', 45.00, 120, TRUE, '#22c55e', TRUE),
    ('40000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001',
     'Entrega de Encomenda', 'Levantamento de encomenda personalizada agendada.', 0.00, 15, TRUE, '#8b5cf6', TRUE)
ON CONFLICT (id) DO NOTHING;

-- Demo customers
INSERT INTO customers (id, bakery_id, full_name, email, phone, is_active)
VALUES
    ('50000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     'Maria Fernandes', 'maria.fernandes@email.pt', '+351 913 456 789', TRUE),
    ('50000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     'João Costa', 'joao.costa@email.pt', '+351 962 111 222', TRUE),
    ('50000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     'Ana Rodrigues', 'ana.rodrigues@gmail.com', '+351 936 777 888', TRUE),
    ('50000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001',
     'Carlos Pereira', NULL, '+351 914 000 111', TRUE)
ON CONFLICT (id) DO NOTHING;

-- Loyalty accounts for demo customers
INSERT INTO loyalty_accounts (id, customer_id, bakery_id, points_balance, total_earned, total_redeemed)
VALUES
    ('60000000-0000-0000-0000-000000000001', '50000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001', 150, 320, 170),
    ('60000000-0000-0000-0000-000000000002', '50000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001', 80, 80, 0),
    ('60000000-0000-0000-0000-000000000003', '50000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001', 230, 250, 20),
    ('60000000-0000-0000-0000-000000000004', '50000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001', 45, 45, 0)
ON CONFLICT (id) DO NOTHING;

-- Demo orders
INSERT INTO orders (id, bakery_id, customer_id, order_number, status, subtotal, total_amount,
                    payment_method, payment_status, pickup_at, delivery_type, notes)
VALUES
    ('70000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     '50000000-0000-0000-0000-000000000001',
     1001, 'confirmed', 24.50, 24.50, 'mbway', 'paid',
     NOW() + INTERVAL '1 day 10 hours', 'pickup',
     'Sem glúten se possível'),
    ('70000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     '50000000-0000-0000-0000-000000000002',
     1002, 'preparing', 120.00, 120.00, 'transfer', 'paid',
     NOW() + INTERVAL '3 days', 'pickup',
     'Bolo de casamento - colocar plaqueta "Maria & João"'),
    ('70000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     '50000000-0000-0000-0000-000000000003',
     1003, 'pending', 8.80, 8.80, NULL, 'unpaid',
     NOW() + INTERVAL '4 hours', 'pickup',
     NULL)
ON CONFLICT (id) DO NOTHING;

-- Order items
INSERT INTO order_items (id, order_id, product_id, quantity, unit_price, total_price)
VALUES
    ('80000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000005', 1, 18.00, 18.00),
    ('80000000-0000-0000-0000-000000000002', '70000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000003', 3, 2.20, 6.60),
    ('80000000-0000-0000-0000-000000000003', '70000000-0000-0000-0000-000000000002',
     '20000000-0000-0000-0000-000000000006', 1, 120.00, 120.00),
    ('80000000-0000-0000-0000-000000000004', '70000000-0000-0000-0000-000000000003',
     '20000000-0000-0000-0000-000000000004', 4, 1.50, 6.00),
    ('80000000-0000-0000-0000-000000000005', '70000000-0000-0000-0000-000000000003',
     '20000000-0000-0000-0000-000000000001', 1, 3.50, 3.50),
    ('80000000-0000-0000-0000-000000000006', '70000000-0000-0000-0000-000000000003',
     '20000000-0000-0000-0000-000000000007', 1, 1.00, 1.00)
ON CONFLICT (id) DO NOTHING;

-- Production plans for today and tomorrow
INSERT INTO production_plans (id, bakery_id, product_id, planned_for, shift, planned_qty, produced_qty, status)
VALUES
    ('90000000-0000-0000-0000-000000000001', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000001', CURRENT_DATE, 'morning', 30, 30, 'done'),
    ('90000000-0000-0000-0000-000000000002', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000002', CURRENT_DATE, 'morning', 60, 60, 'done'),
    ('90000000-0000-0000-0000-000000000003', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000003', CURRENT_DATE, 'morning', 80, NULL, 'in_progress'),
    ('90000000-0000-0000-0000-000000000004', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000004', CURRENT_DATE, 'afternoon', 100, NULL, 'planned'),
    ('90000000-0000-0000-0000-000000000005', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000001', CURRENT_DATE + 1, 'morning', 35, NULL, 'planned'),
    ('90000000-0000-0000-0000-000000000006', '00000000-0000-0000-0000-000000000001',
     '20000000-0000-0000-0000-000000000005', CURRENT_DATE + 1, 'afternoon', 2, NULL, 'planned')
ON CONFLICT (id) DO NOTHING;

-- Financial transactions (last 30 days)
INSERT INTO financial_transactions (bakery_id, order_id, type, category, amount, description, transaction_date, payment_method)
VALUES
    ('00000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000001',
     'income', 'sales', 24.50, 'Encomenda #1001 - Maria Fernandes', CURRENT_DATE, 'mbway'),
    ('00000000-0000-0000-0000-000000000001', '70000000-0000-0000-0000-000000000002',
     'income', 'sales', 120.00, 'Encomenda #1002 - Bolo Casamento', CURRENT_DATE - 1, 'transfer'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'expense', 'supplies', 280.00, 'Compra de matérias-primas - Moagem Rolão', CURRENT_DATE - 2, 'transfer'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'expense', 'payroll', 1200.00, 'Salário padeiro - Outubro', CURRENT_DATE - 3, 'transfer'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'income', 'sales', 342.80, 'Vendas ao balcão - ' || TO_CHAR(CURRENT_DATE - 1, 'DD/MM/YYYY'), CURRENT_DATE - 1, 'cash'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'income', 'sales', 298.50, 'Vendas ao balcão - ' || TO_CHAR(CURRENT_DATE - 2, 'DD/MM/YYYY'), CURRENT_DATE - 2, 'cash'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'expense', 'rent', 850.00, 'Renda do espaço - Outubro 2026', CURRENT_DATE - 5, 'transfer'),
    ('00000000-0000-0000-0000-000000000001', NULL,
     'expense', 'supplies', 95.00, 'Embalagens e sacos - GráficaPlus', CURRENT_DATE - 7, 'card');
