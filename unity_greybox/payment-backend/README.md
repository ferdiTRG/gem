# NCG Payment Backend (Cloudflare Workers + D1 + Midtrans Sandbox)

Backend pembayaran khusus (tanpa Express, tanpa online login/cloud save) untuk game WebGL **Ngawi Card Game (NCG)** di **itch.io**.

## Endpoint

| Method | Path | Header Wajib | Fungsi |
|---|---|---|---|
| `GET` | `/health` | - | Health check |
| `POST` | `/api/orders` | `Content-Type: application/json` | Membuat transaksi Midtrans Snap Sandbox dari `bundle_id` (`mini` / `mega` / `ultra`). Harga & reward ditentukan server. Mengembalikan `order_id`, `order_token` (1x tampil), dan `redirect_url`. |
| `GET` | `/api/orders/:orderId/status` | `X-Order-Token: <token>` | Cek status order (dan sinkronisasi ke Midtrans Status API jika masih `pending`). |
| `POST` | `/api/orders/:orderId/claim` | `X-Order-Token: <token>` | Klaim reward untuk order yang sudah `paid`. **Aman di-retry**: mengembalikan payload `reward` yang sama dengan `already_claimed: true` jika response pertama hilang. |
| `POST` | `/api/webhooks/midtrans` | - (verifikasi `signature_key` SHA-512) | Webhook resmi Midtrans (idempotent + validasi `gross_amount` + status monotonik). |

## Setup & Deploy

```bash
cd payment-backend
npm install

# 1. Buat D1 database lalu salin database_id ke wrangler.jsonc
npx wrangler d1 create ncg-payments-db

# 2. Jalankan skema SQL (lokal & remote)
npm run db:init:local
npm run db:init:remote

# 3. Simpan Midtrans Sandbox Server Key sebagai Cloudflare Secret (JANGAN di git/wrangler.jsonc!)
npx wrangler secret put MIDTRANS_SERVER_KEY

# 4. Jalankan lokal (buat .dev.vars dari .dev.vars.example)
npm run dev

# 5. Deploy ke Cloudflare Workers
npm run deploy
```

## Konfigurasi CORS untuk itch.io

Game HTML5/WebGL yang di-upload ke itch.io berjalan di dalam iframe CDN **`https://html-classic.itch.zone`** (serta `https://html.itch.zone` / `*.itch.zone`), bukan halaman `https://<username>.itch.io`. Ubah `vars.ALLOWED_ORIGINS` di `wrangler.jsonc` sesuai kebutuhan.

## Menjalankan Unit & Integration Test Lokal

```bash
npm test
```
