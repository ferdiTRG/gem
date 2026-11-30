-- Skema Cloudflare D1 (SQLite) untuk NCG Payment Backend (Midtrans Sandbox)
-- Jalankan lokal:  npx wrangler d1 execute ncg-payments-db --local --file=./schema.sql
-- Jalankan remote: npx wrangler d1 execute ncg-payments-db --remote --file=./schema.sql

CREATE TABLE IF NOT EXISTS orders (
  order_id TEXT PRIMARY KEY,
  bundle_id TEXT NOT NULL,
  gross_amount INTEGER NOT NULL CHECK (gross_amount > 0),
  reward_json TEXT NOT NULL,
  player_label TEXT NOT NULL DEFAULT 'Guest',
  order_token_hash TEXT NOT NULL,
  snap_token TEXT,
  redirect_url TEXT,
  status TEXT NOT NULL DEFAULT 'pending' CHECK (status IN ('pending', 'paid', 'failed', 'expired', 'cancelled')),
  midtrans_transaction_status TEXT NOT NULL DEFAULT 'pending',
  midtrans_transaction_id TEXT,
  midtrans_payment_type TEXT,
  claimed INTEGER NOT NULL DEFAULT 0 CHECK (claimed IN (0, 1)),
  claimed_at TEXT,
  created_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  paid_at TEXT,
  updated_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now'))
);

CREATE INDEX IF NOT EXISTS idx_orders_status ON orders(status);
CREATE INDEX IF NOT EXISTS idx_orders_created_at ON orders(created_at);

-- Tabel log webhook untuk idempotensi & audit event Midtrans
CREATE TABLE IF NOT EXISTS webhook_events (
  event_key TEXT PRIMARY KEY,
  order_id TEXT NOT NULL,
  transaction_status TEXT NOT NULL,
  status_code TEXT NOT NULL,
  gross_amount TEXT NOT NULL,
  received_at TEXT NOT NULL DEFAULT (strftime('%Y-%m-%dT%H:%M:%fZ', 'now')),
  FOREIGN KEY (order_id) REFERENCES orders(order_id)
);

CREATE INDEX IF NOT EXISTS idx_webhook_events_order_id ON webhook_events(order_id);
