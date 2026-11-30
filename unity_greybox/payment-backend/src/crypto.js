// Utilitas Web Crypto (standar Cloudflare Workers, tanpa dependency Node)

export function generateRandomToken(byteLength = 32) {
  const bytes = new Uint8Array(byteLength);
  crypto.getRandomValues(bytes);
  let binary = "";
  for (let i = 0; i < bytes.length; i++) {
    binary += String.fromCharCode(bytes[i]);
  }
  return btoa(binary).replace(/\+/g, "-").replace(/\//g, "_").replace(/=+$/g, "");
}

export function generateOrderId(bundleId) {
  const rand = new Uint8Array(6);
  crypto.getRandomValues(rand);
  const suffix = Array.from(rand, (b) => b.toString(16).padStart(2, "0")).join("").toUpperCase();
  const stamp = new Date().toISOString().replace(/[-:TZ.]/g, "").slice(0, 14);
  return `NCG-${bundleId.toUpperCase()}-${stamp}-${suffix}`;
}

async function digestHex(algorithm, text) {
  const data = new TextEncoder().encode(text);
  const hashBuffer = await crypto.subtle.digest(algorithm, data);
  const hashBytes = new Uint8Array(hashBuffer);
  let hex = "";
  for (let i = 0; i < hashBytes.length; i++) {
    hex += hashBytes[i].toString(16).padStart(2, "0");
  }
  return hex;
}

export function sha256Hex(text) {
  return digestHex("SHA-256", text);
}

export function sha512Hex(text) {
  return digestHex("SHA-512", text);
}

// Perbandingan constant-time untuk hash hex agar tahan terhadap timing attack
export function timingSafeEqualHex(a, b) {
  if (typeof a !== "string" || typeof b !== "string") return false;
  const normA = a.toLowerCase();
  const normB = b.toLowerCase();
  if (normA.length !== normB.length || normA.length === 0) return false;
  let diff = 0;
  for (let i = 0; i < normA.length; i++) {
    diff |= normA.charCodeAt(i) ^ normB.charCodeAt(i);
  }
  return diff === 0;
}

export function midtransBasicAuth(serverKey) {
  return "Basic " + btoa(`${serverKey}:`);
}
