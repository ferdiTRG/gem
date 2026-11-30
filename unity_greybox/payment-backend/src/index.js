import { getBundle } from "./catalog.js";
import { buildCorsHeaders, handlePreflight } from "./cors.js";
import {
  generateOrderId,
  generateRandomToken,
  midtransBasicAuth,
  sha256Hex,
  sha512Hex,
  timingSafeEqualHex,
} from "./crypto.js";

function jsonResponse(request, env, status, body, includeCors = true) {
  const headers = {
    "Content-Type": "application/json; charset=utf-8",
    "Cache-Control": "no-store",
    ...(includeCors ? buildCorsHeaders(request, env) : {}),
  };
  return new Response(JSON.stringify(body), { status, headers });
}

function getMidtransUrls(env) {
  const isProd = String(env?.MIDTRANS_ENV || "sandbox").toLowerCase() === "production";
  return {
    snapCreate: isProd
      ? "https://app.midtrans.com/snap/v1/transactions"
      : "https://app.sandbox.midtrans.com/snap/v1/transactions",
    statusBase: isProd
      ? "https://api.midtrans.com/v2"
      : "https://api.sandbox.midtrans.com/v2",
  };
}

function extractOrderToken(request) {
  const direct = request.headers.get("X-Order-Token");
  if (direct && direct.trim()) return direct.trim();
  const auth = request.headers.get("Authorization");
  if (auth && auth.startsWith("Bearer ")) {
    const t = auth.slice(7).trim();
    if (t) return t;
  }
  return "";
}

function mapMidtransStatus(transactionStatus, fraudStatus) {
  const ts = String(transactionStatus || "").toLowerCase();
  const fs = String(fraudStatus || "").toLowerCase();
  if (ts === "settlement") return "paid";
  if (ts === "capture") return fs === "challenge" ? "pending" : "paid";
  if (ts === "expire") return "expired";
  if (ts === "cancel") return "cancelled";
  if (ts === "deny" || ts === "failure") return "failed";
  return "pending";
}

// Transisi status monotonik: order yang sudah 'paid' tidak boleh turun kembali ke pending/expired/failed.
function nextStatusMonotonic(currentStatus, incomingStatus) {
  if (currentStatus === "paid") return "paid";
  return incomingStatus;
}

async function verifyOrderAccess(env, orderId, rawToken) {
  if (!rawToken) return { ok: false, status: 401, error: "ORDER_TOKEN_REQUIRED" };
  const order = await env.DB.prepare("SELECT * FROM orders WHERE order_id = ?").bind(orderId).first();
  if (!order) return { ok: false, status: 404, error: "ORDER_NOT_FOUND" };

  const tokenHash = await sha256Hex(rawToken);
  if (!timingSafeEqualHex(tokenHash, order.order_token_hash)) {
    return { ok: false, status: 403, error: "INVALID_ORDER_TOKEN" };
  }
  return { ok: true, order };
}

async function syncPendingOrderWithMidtrans(env, order, fetchImpl) {
  if (!env.MIDTRANS_SERVER_KEY || order.status !== "pending") return order;
  const urls = getMidtransUrls(env);
  try {
    const res = await fetchImpl(`${urls.statusBase}/${encodeURIComponent(order.order_id)}/status`, {
      method: "GET",
      headers: {
        Accept: "application/json",
        Authorization: midtransBasicAuth(env.MIDTRANS_SERVER_KEY),
      },
    });
    if (!res.ok) return order;
    const data = await res.json();
    if (!data || !data.transaction_status) return order;

    // Pastikan gross_amount dari Midtrans cocok dengan nilai order di D1
    if (data.gross_amount !== undefined && Math.round(Number(data.gross_amount)) !== Number(order.gross_amount)) {
      return order;
    }

    const mapped = mapMidtransStatus(data.transaction_status, data.fraud_status);
    const finalStatus = nextStatusMonotonic(order.status, mapped);
    const nowIso = new Date().toISOString();
    const paidAt = finalStatus === "paid" ? (order.paid_at || nowIso) : order.paid_at;

    await env.DB.prepare(
      `UPDATE orders
       SET status = ?,
           midtrans_transaction_status = ?,
           midtrans_transaction_id = COALESCE(?, midtrans_transaction_id),
           midtrans_payment_type = COALESCE(?, midtrans_payment_type),
           paid_at = ?,
           updated_at = ?
       WHERE order_id = ?`
    )
      .bind(
        finalStatus,
        String(data.transaction_status),
        data.transaction_id ? String(data.transaction_id) : null,
        data.payment_type ? String(data.payment_type) : null,
        paidAt,
        nowIso,
        order.order_id
      )
      .run();

    return {
      ...order,
      status: finalStatus,
      midtrans_transaction_status: String(data.transaction_status),
      midtrans_transaction_id: data.transaction_id ? String(data.transaction_id) : order.midtrans_transaction_id,
      midtrans_payment_type: data.payment_type ? String(data.payment_type) : order.midtrans_payment_type,
      paid_at: paidAt,
      updated_at: nowIso,
    };
  } catch {
    return order;
  }
}

async function handleCreateOrder(request, env, fetchImpl) {
  if (!env.MIDTRANS_SERVER_KEY) {
    return jsonResponse(request, env, 500, { ok: false, error: "SERVER_MISCONFIGURED_MISSING_MIDTRANS_KEY" });
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse(request, env, 400, { ok: false, error: "INVALID_JSON" });
  }

  const bundle = getBundle(body?.bundle_id);
  if (!bundle) {
    return jsonResponse(request, env, 400, { ok: false, error: "UNKNOWN_BUNDLE_ID" });
  }

  const rawPlayer = typeof body?.player_name === "string" ? body.player_name.trim() : "";
  const playerLabel = rawPlayer.replace(/[^A-Za-z0-9_\- ]/g, "").slice(0, 24) || "Guest";

  const orderId = generateOrderId(bundle.id);
  const orderToken = generateRandomToken(32);
  const orderTokenHash = await sha256Hex(orderToken);

  const snapPayload = {
    transaction_details: {
      order_id: orderId,
      gross_amount: bundle.priceIdr,
    },
    item_details: [
      {
        id: bundle.id,
        price: bundle.priceIdr,
        quantity: 1,
        name: bundle.name,
      },
    ],
    customer_details: {
      first_name: playerLabel,
    },
  };

  const urls = getMidtransUrls(env);
  let snapRes;
  try {
    snapRes = await fetchImpl(urls.snapCreate, {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
        Authorization: midtransBasicAuth(env.MIDTRANS_SERVER_KEY),
      },
      body: JSON.stringify(snapPayload),
    });
  } catch {
    return jsonResponse(request, env, 502, { ok: false, error: "MIDTRANS_UPSTREAM_UNREACHABLE" });
  }

  const snapData = await snapRes.json().catch(() => null);
  if (!snapRes.ok || !snapData?.redirect_url) {
    return jsonResponse(request, env, 502, {
      ok: false,
      error: "MIDTRANS_CREATE_FAILED",
      upstream_status: snapRes.status,
    });
  }

  const nowIso = new Date().toISOString();
  await env.DB.prepare(
    `INSERT INTO orders (
       order_id, bundle_id, gross_amount, reward_json, player_label,
       order_token_hash, snap_token, redirect_url, status,
       midtrans_transaction_status, created_at, updated_at
     ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, 'pending', 'pending', ?, ?)`
  )
    .bind(
      orderId,
      bundle.id,
      bundle.priceIdr,
      JSON.stringify(bundle.reward),
      playerLabel,
      orderTokenHash,
      snapData.token || null,
      snapData.redirect_url,
      nowIso,
      nowIso
    )
    .run();

  return jsonResponse(request, env, 201, {
    ok: true,
    order_id: orderId,
    order_token: orderToken,
    bundle_id: bundle.id,
    gross_amount: bundle.priceIdr,
    snap_token: snapData.token || null,
    redirect_url: snapData.redirect_url,
    status: "pending",
  });
}

async function handleCheckStatus(request, env, orderId, fetchImpl) {
  const token = extractOrderToken(request);
  const auth = await verifyOrderAccess(env, orderId, token);
  if (!auth.ok) {
    return jsonResponse(request, env, auth.status, { ok: false, error: auth.error });
  }

  const url = new URL(request.url);
  const shouldSync = url.searchParams.get("sync") !== "0";
  let order = auth.order;
  if (shouldSync && order.status === "pending") {
    order = await syncPendingOrderWithMidtrans(env, order, fetchImpl);
  }

  return jsonResponse(request, env, 200, {
    ok: true,
    order_id: order.order_id,
    bundle_id: order.bundle_id,
    gross_amount: order.gross_amount,
    status: order.status,
    transaction_status: order.midtrans_transaction_status,
    payment_type: order.midtrans_payment_type || null,
    claimed: Boolean(order.claimed),
    claimable: order.status === "paid",
  });
}

async function handleClaimReward(request, env, orderId, fetchImpl) {
  const token = extractOrderToken(request);
  const auth = await verifyOrderAccess(env, orderId, token);
  if (!auth.ok) {
    return jsonResponse(request, env, auth.status, { ok: false, error: auth.error });
  }

  let order = auth.order;
  if (order.status === "pending") {
    order = await syncPendingOrderWithMidtrans(env, order, fetchImpl);
  }

  if (order.status !== "paid") {
    return jsonResponse(request, env, 409, {
      ok: false,
      error: "ORDER_NOT_PAID",
      status: order.status,
      transaction_status: order.midtrans_transaction_status,
    });
  }

  const reward = JSON.parse(order.reward_json);

  // Aman untuk di-retry: jika klaim pertama berhasil tapi response hilang di jaringan,
  // retry berikutnya mengembalikan reward yang sama persis dengan already_claimed: true.
  // Unity wajib menerapkan reward maksimal 1x per order_id.
  if (order.claimed) {
    return jsonResponse(request, env, 200, {
      ok: true,
      order_id: order.order_id,
      already_claimed: true,
      claimed_at: order.claimed_at,
      reward,
    });
  }

  const nowIso = new Date().toISOString();
  const updateRes = await env.DB.prepare(
    `UPDATE orders
     SET claimed = 1, claimed_at = ?, updated_at = ?
     WHERE order_id = ? AND status = 'paid' AND claimed = 0`
  )
    .bind(nowIso, nowIso, order.order_id)
    .run();

  const changed = Number(updateRes?.meta?.changes ?? 0);
  return jsonResponse(request, env, 200, {
    ok: true,
    order_id: order.order_id,
    already_claimed: changed === 0,
    claimed_at: nowIso,
    reward,
  });
}

async function handleMidtransWebhook(request, env) {
  const signatureSecret = env.MIDTRANS_SIGNATURE_KEY || env.MIDTRANS_SERVER_KEY;
  if (!signatureSecret) {
    return jsonResponse(request, env, 500, { ok: false, error: "SERVER_MISCONFIGURED" }, false);
  }

  let body;
  try {
    body = await request.json();
  } catch {
    return jsonResponse(request, env, 400, { ok: false, error: "INVALID_JSON" }, false);
  }

  const orderId = typeof body?.order_id === "string" ? body.order_id : "";
  const statusCode = body?.status_code !== undefined ? String(body.status_code) : "";
  // Gunakan string gross_amount persis dari payload Midtrans (mis. "18000.00") untuk SHA-512!
  const grossAmountRaw = body?.gross_amount !== undefined ? String(body.gross_amount) : "";
  const receivedSig = typeof body?.signature_key === "string" ? body.signature_key : "";
  const txStatus = typeof body?.transaction_status === "string" ? body.transaction_status : "";
  const fraudStatus = typeof body?.fraud_status === "string" ? body.fraud_status : "";

  if (!orderId || !statusCode || !grossAmountRaw || !receivedSig || !txStatus) {
    return jsonResponse(request, env, 400, { ok: false, error: "MISSING_REQUIRED_FIELDS" }, false);
  }

  const expectedSig = await sha512Hex(`${orderId}${statusCode}${grossAmountRaw}${signatureSecret}`);
  if (!timingSafeEqualHex(expectedSig, receivedSig)) {
    return jsonResponse(request, env, 403, { ok: false, error: "INVALID_SIGNATURE" }, false);
  }

  const order = await env.DB.prepare("SELECT * FROM orders WHERE order_id = ?").bind(orderId).first();
  if (!order) {
    return jsonResponse(request, env, 404, { ok: false, error: "ORDER_NOT_FOUND" }, false);
  }

  // Validasi nominal agar tidak ada manipulasi jumlah pembayaran
  if (Math.round(Number(grossAmountRaw)) !== Number(order.gross_amount)) {
    return jsonResponse(request, env, 400, { ok: false, error: "GROSS_AMOUNT_MISMATCH" }, false);
  }

  // Idempotensi & ketahanan terhadap kegagalan parsial:
  // 1) Jalankan UPDATE orders lebih dulu (atau atomik bersama INSERT webhook_events).
  // 2) Jika sebelumnya event sempat tercatat di webhook_events tetapi UPDATE orders gagal,
  //    retry webhook TETAP memperbarui status orders sampai sesuai (tidak pernah nyangkut di pending).
  const txId = body?.transaction_id ? String(body.transaction_id) : "none";
  const eventKey = `${orderId}:${txStatus.toLowerCase()}:${statusCode}:${txId}`;
  const nowIso = new Date().toISOString();

  const incomingStatus = mapMidtransStatus(txStatus, fraudStatus);
  const finalStatus = nextStatusMonotonic(order.status, incomingStatus);
  const paidAt = finalStatus === "paid" ? (order.paid_at || nowIso) : order.paid_at;

  const existingEvent = await env.DB.prepare(
    "SELECT event_key FROM webhook_events WHERE event_key = ?"
  )
    .bind(eventKey)
    .first();

  const orderAlreadyUpdated =
    order.status === finalStatus &&
    (order.status === "paid" || order.midtrans_transaction_status === txStatus);

  if (existingEvent && orderAlreadyUpdated) {
    return jsonResponse(request, env, 200, {
      ok: true,
      order_id: orderId,
      status: order.status,
      duplicate: true,
    }, false);
  }

  // Perbarui order terlebih dahulu; jika gagal, error dikembalikan (500) agar Midtrans melakukan retry.
  // Hanya catat webhook_events (INSERT OR IGNORE) setelah atau bersama UPDATE orders yang berhasil.
  await env.DB.prepare(
    `UPDATE orders
     SET status = ?,
         midtrans_transaction_status = CASE WHEN status = 'paid' THEN midtrans_transaction_status ELSE ? END,
         midtrans_transaction_id = COALESCE(?, midtrans_transaction_id),
         midtrans_payment_type = COALESCE(?, midtrans_payment_type),
         paid_at = ?,
         updated_at = ?
     WHERE order_id = ?`
  )
    .bind(
      finalStatus,
      txStatus,
      body?.transaction_id ? String(body.transaction_id) : null,
      body?.payment_type ? String(body.payment_type) : null,
      paidAt,
      nowIso,
      orderId
    )
    .run();

  await env.DB.prepare(
    `INSERT OR IGNORE INTO webhook_events (event_key, order_id, transaction_status, status_code, gross_amount, received_at)
     VALUES (?, ?, ?, ?, ?, ?)`
  )
    .bind(eventKey, orderId, txStatus, statusCode, grossAmountRaw, nowIso)
    .run();

  return jsonResponse(request, env, 200, {
    ok: true,
    order_id: orderId,
    status: finalStatus,
    duplicate: Boolean(existingEvent),
    recovered: Boolean(existingEvent && !orderAlreadyUpdated),
  }, false);
}

export function createHandler(fetchImpl = fetch) {
  return {
    async fetch(request, env) {
      const url = new URL(request.url);
      const path = url.pathname.replace(/\/+$/, "") || "/";
      const method = request.method.toUpperCase();

      if (method === "OPTIONS") {
        return handlePreflight(request, env);
      }

      if (method === "GET" && path === "/health") {
        return jsonResponse(request, env, 200, {
          ok: true,
          service: "ncg-payment-backend",
          midtrans_env: env?.MIDTRANS_ENV || "sandbox",
        });
      }

      if (method === "POST" && path === "/api/orders") {
        return handleCreateOrder(request, env, fetchImpl);
      }

      if (method === "POST" && path === "/api/webhooks/midtrans") {
        return handleMidtransWebhook(request, env);
      }

      const statusMatch = path.match(/^\/api\/orders\/([^/]+)\/status$/);
      if (method === "GET" && statusMatch) {
        return handleCheckStatus(request, env, decodeURIComponent(statusMatch[1]), fetchImpl);
      }

      const claimMatch = path.match(/^\/api\/orders\/([^/]+)\/claim$/);
      if (method === "POST" && claimMatch) {
        return handleClaimReward(request, env, decodeURIComponent(claimMatch[1]), fetchImpl);
      }

      return jsonResponse(request, env, 404, { ok: false, error: "NOT_FOUND" });
    },
  };
}

export default createHandler();
