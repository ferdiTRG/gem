import test from "node:test";
import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { DatabaseSync } from "node:sqlite";
import { createHandler } from "../src/index.js";
import { sha512Hex } from "../src/crypto.js";

// Adapter ringan D1-compatible di atas node:sqlite untuk testing lokal tanpa jaringan/Wrangler remote
function createLocalD1() {
  const sqlite = new DatabaseSync(":memory:");
  const schemaPath = path.resolve(import.meta.dirname, "..", "schema.sql");
  sqlite.exec(fs.readFileSync(schemaPath, "utf8"));

  return {
    _sqlite: sqlite,
    prepare(sql) {
      const stmt = sqlite.prepare(sql);
      return {
        bind(...params) {
          return {
            async first() {
              return stmt.get(...params) ?? null;
            },
            async all() {
              return { results: stmt.all(...params) };
            },
            async run() {
              const info = stmt.run(...params);
              return { success: true, meta: { changes: Number(info.changes ?? 0) } };
            },
          };
        },
      };
    },
  };
}

function makeEnv(db, overrides = {}) {
  return {
    DB: db,
    MIDTRANS_ENV: "sandbox",
    MIDTRANS_SERVER_KEY: "TEST_SANDBOX_KEY_DO_NOT_USE_IN_PROD",
    ALLOWED_ORIGINS: "https://html-classic.itch.zone,https://*.itch.zone,http://localhost:8000",
    ...overrides,
  };
}

function makeMockFetch({ midtransStatus = "pending" } = {}) {
  const calls = [];
  const fn = async (url, init = {}) => {
    calls.push({ url: String(url), method: init.method || "GET", body: init.body ? JSON.parse(init.body) : null });
    if (String(url).includes("/snap/v1/transactions")) {
      return new Response(
        JSON.stringify({
          token: "snap-tok-123",
          redirect_url: "https://app.sandbox.midtrans.com/snap/v4/redirection/snap-tok-123",
        }),
        { status: 201, headers: { "Content-Type": "application/json" } }
      );
    }
    if (String(url).includes("/status")) {
      return new Response(
        JSON.stringify({
          status_code: "200",
          transaction_status: midtransStatus,
          transaction_id: "tx-sync-001",
          payment_type: "qris",
          gross_amount: "18000.00",
        }),
        { status: 200, headers: { "Content-Type": "application/json" } }
      );
    }
    return new Response("not found", { status: 404 });
  };
  fn.calls = calls;
  return fn;
}

test("1. CORS: mengizinkan origin aktual itch.io (html-classic.itch.zone & *.itch.zone) dan menolak origin asing", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const worker = createHandler(makeMockFetch());

  const okPre = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "OPTIONS",
      headers: { Origin: "https://html-classic.itch.zone" },
    }),
    env
  );
  assert.equal(okPre.status, 204);
  assert.equal(okPre.headers.get("Access-Control-Allow-Origin"), "https://html-classic.itch.zone");

  const wildPre = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "OPTIONS",
      headers: { Origin: "https://v6p9d9t4.itch.zone" },
    }),
    env
  );
  assert.equal(wildPre.status, 204);
  assert.equal(wildPre.headers.get("Access-Control-Allow-Origin"), "https://v6p9d9t4.itch.zone");

  const badPre = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "OPTIONS",
      headers: { Origin: "https://evil-site.example" },
    }),
    env
  );
  assert.equal(badPre.status, 403);
  assert.equal(badPre.headers.get("Access-Control-Allow-Origin"), null);
});

test("2. Create Order: server menentukan harga/reward, mengabaikan manipulasi klien, dan hanya menyimpan hash token di D1", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const mockFetch = makeMockFetch();
  const worker = createHandler(mockFetch);

  const res = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Origin: "https://html-classic.itch.zone",
      },
      // Klien mencoba memanipulasi harga jadi Rp 1 & coins jadi 999999999 — harus diabaikan!
      body: JSON.stringify({ bundle_id: "mini", gross_amount: 1, coins: 999999999, player_name: "Ferdi" }),
    }),
    env
  );

  assert.equal(res.status, 201);
  const data = await res.json();
  assert.equal(data.ok, true);
  assert.equal(data.gross_amount, 18000);
  assert.ok(data.order_token && data.order_token.length >= 32);
  assert.equal(mockFetch.calls[0].body.transaction_details.gross_amount, 18000);

  // Pastikan plaintext order_token TIDAK tersimpan di D1
  const row = db._sqlite.prepare("SELECT order_token_hash, gross_amount FROM orders WHERE order_id = ?").get(data.order_id);
  assert.equal(row.gross_amount, 18000);
  assert.notEqual(row.order_token_hash, data.order_token);
  assert.equal(row.order_token_hash.length, 64); // SHA-256 hex
});

test("3. Order Token Guard: cek status & klaim ditolak tanpa token atau dengan token salah", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const worker = createHandler(makeMockFetch());

  const createRes = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ bundle_id: "mega" }),
    }),
    env
  );
  const { order_id, order_token } = await createRes.json();

  const noTok = await worker.fetch(new Request(`https://worker.test/api/orders/${order_id}/status`), env);
  assert.equal(noTok.status, 401);

  const wrongTok = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/status`, {
      headers: { "X-Order-Token": "wrong-token-xyz" },
    }),
    env
  );
  assert.equal(wrongTok.status, 403);

  const okTok = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/status?sync=0`, {
      headers: { "X-Order-Token": order_token },
    }),
    env
  );
  assert.equal(okTok.status, 200);
  const st = await okTok.json();
  assert.equal(st.status, "pending");
  assert.equal(st.claimable, false);
});

test("4. Webhook Midtrans: verifikasi signature_key SHA-512, tolak nominal palsu, dan idempotent pada pengiriman ganda/out-of-order", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const worker = createHandler(makeMockFetch());

  const createRes = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ bundle_id: "mini" }),
    }),
    env
  );
  const { order_id } = await createRes.json();

  // A. Signature salah -> 403
  const badSigRes = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        order_id,
        status_code: "200",
        gross_amount: "18000.00",
        transaction_status: "settlement",
        signature_key: "deadbeef",
      }),
    }),
    env
  );
  assert.equal(badSigRes.status, 403);

  // B. Nominal tidak cocok (walau signature cocok) -> 400
  const wrongAmtSig = await sha512Hex(`${order_id}2001000.00${env.MIDTRANS_SERVER_KEY}`);
  const badAmtRes = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        order_id,
        status_code: "200",
        gross_amount: "1000.00",
        transaction_status: "settlement",
        signature_key: wrongAmtSig,
      }),
    }),
    env
  );
  assert.equal(badAmtRes.status, 400);

  // C. Webhook settlement valid -> 200 & paid
  const validSig = await sha512Hex(`${order_id}20018000.00${env.MIDTRANS_SERVER_KEY}`);
  const webhookBody = JSON.stringify({
    order_id,
    status_code: "200",
    gross_amount: "18000.00",
    transaction_status: "settlement",
    transaction_id: "mid-tx-999",
    payment_type: "qris",
    signature_key: validSig,
  });

  const okWh1 = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: webhookBody,
    }),
    env
  );
  assert.equal(okWh1.status, 200);
  const w1 = await okWh1.json();
  assert.equal(w1.status, "paid");
  assert.equal(w1.duplicate, false);

  // D. Pengiriman duplikat -> tetap 200 & duplicate: true (idempotent)
  const okWh2 = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: webhookBody,
    }),
    env
  );
  assert.equal(okWh2.status, 200);
  const w2 = await okWh2.json();
  assert.equal(w2.duplicate, true);
  assert.equal(w2.status, "paid");

  // E. Webhook telat/out-of-order (expire) TIDAK boleh menurunkan status 'paid'
  const expireSig = await sha512Hex(`${order_id}20218000.00${env.MIDTRANS_SERVER_KEY}`);
  const lateExpire = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        order_id,
        status_code: "202",
        gross_amount: "18000.00",
        transaction_status: "expire",
        transaction_id: "mid-tx-late",
        signature_key: expireSig,
      }),
    }),
    env
  );
  assert.equal(lateExpire.status, 200);
  const w3 = await lateExpire.json();
  assert.equal(w3.status, "paid");
});

test("5. Claim Reward: ditolak saat pending (409), berhasil saat paid, dan aman di-retry (mengembalikan reward sama persis)", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const worker = createHandler(makeMockFetch({ midtransStatus: "pending" }));

  const createRes = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ bundle_id: "ultra" }),
    }),
    env
  );
  const { order_id, order_token } = await createRes.json();

  // Klaim sebelum bayar -> 409 ORDER_NOT_PAID
  const earlyClaim = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/claim`, {
      method: "POST",
      headers: { "X-Order-Token": order_token },
    }),
    env
  );
  assert.equal(earlyClaim.status, 409);

  // Simulasikan Midtrans webhook settlement
  const sig = await sha512Hex(`${order_id}20054000.00${env.MIDTRANS_SERVER_KEY}`);
  await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        order_id,
        status_code: "200",
        gross_amount: "54000.00",
        transaction_status: "settlement",
        transaction_id: "mid-tx-ultra-1",
        signature_key: sig,
      }),
    }),
    env
  );

  // Klaim pertama -> already_claimed: false
  const c1Res = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/claim`, {
      method: "POST",
      headers: { "X-Order-Token": order_token },
    }),
    env
  );
  assert.equal(c1Res.status, 200);
  const c1 = await c1Res.json();
  assert.equal(c1.already_claimed, false);
  assert.deepEqual(c1.reward, {
    bundle_id: "ultra",
    coins: 400000,
    fragments: 800,
    bonus_pack_id: "ultimate",
    bonus_pack_count: 8,
  });

  // Retry klaim (seolah-olah response pertama hilang di jaringan) -> tetap 200 dengan reward identik + already_claimed: true
  const c2Res = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/claim`, {
      method: "POST",
      headers: { "X-Order-Token": order_token },
    }),
    env
  );
  assert.equal(c2Res.status, 200);
  const c2 = await c2Res.json();
  assert.equal(c2.already_claimed, true);
  assert.deepEqual(c2.reward, c1.reward);
});

test("6. Webhook Recovery: jika webhook_events sudah tercatat tetapi UPDATE orders sempat gagal, retry tetap memperbarui status order menjadi paid", async () => {
  const db = createLocalD1();
  const env = makeEnv(db);
  const worker = createHandler(makeMockFetch());

  const createRes = await worker.fetch(
    new Request("https://worker.test/api/orders", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ bundle_id: "mini" }),
    }),
    env
  );
  const { order_id, order_token } = await createRes.json();

  const txId = "mid-tx-partial-fail-1";
  const eventKey = `${order_id}:settlement:200:${txId}`;
  // Simulasikan kondisi gagal parsial: event sudah tercatat di webhook_events, tapi orders masih 'pending'
  db._sqlite
    .prepare(
      "INSERT INTO webhook_events (event_key, order_id, transaction_status, status_code, gross_amount) VALUES (?, ?, ?, ?, ?)"
    )
    .run(eventKey, order_id, "settlement", "200", "18000.00");

  const beforeRow = db._sqlite.prepare("SELECT status FROM orders WHERE order_id = ?").get(order_id);
  assert.equal(beforeRow.status, "pending");

  // Midtrans mengirim retry webhook yang sama
  const sig = await sha512Hex(`${order_id}20018000.00${env.MIDTRANS_SERVER_KEY}`);
  const retryRes = await worker.fetch(
    new Request("https://worker.test/api/webhooks/midtrans", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        order_id,
        status_code: "200",
        gross_amount: "18000.00",
        transaction_status: "settlement",
        transaction_id: txId,
        payment_type: "qris",
        signature_key: sig,
      }),
    }),
    env
  );
  assert.equal(retryRes.status, 200);
  const retryData = await retryRes.json();
  assert.equal(retryData.status, "paid");
  assert.equal(retryData.recovered, true);

  // Pastikan order di D1 benar-benar sudah 'paid' dan sekarang bisa diklaim
  const afterRow = db._sqlite.prepare("SELECT status FROM orders WHERE order_id = ?").get(order_id);
  assert.equal(afterRow.status, "paid");

  const claimRes = await worker.fetch(
    new Request(`https://worker.test/api/orders/${order_id}/claim`, {
      method: "POST",
      headers: { "X-Order-Token": order_token },
    }),
    env
  );
  assert.equal(claimRes.status, 200);
  const claim = await claimRes.json();
  assert.equal(claim.ok, true);
  assert.equal(claim.reward.coins, 50000);
});
