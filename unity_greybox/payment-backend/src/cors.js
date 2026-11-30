// CORS yang dapat dikonfigurasi lewat env.ALLOWED_ORIGINS.
// Mendukung exact origin (mis. https://html-classic.itch.zone) dan wildcard subdomain (mis. https://*.itch.zone).

const DEFAULT_ALLOWED = "https://html-classic.itch.zone,https://html.itch.zone";

function parseAllowedOrigins(envValue) {
  const raw = typeof envValue === "string" && envValue.trim().length > 0 ? envValue : DEFAULT_ALLOWED;
  return raw
    .split(",")
    .map((s) => s.trim())
    .filter(Boolean);
}

export function isOriginAllowed(origin, envAllowedOrigins) {
  if (!origin) return false;
  let parsedOrigin;
  try {
    parsedOrigin = new URL(origin);
  } catch {
    return false;
  }

  const patterns = parseAllowedOrigins(envAllowedOrigins);
  for (const pattern of patterns) {
    if (pattern === origin) return true;

    // Wildcard subdomain seperti https://*.itch.zone
    const wildMatch = pattern.match(/^(https?):\/\/\*\.(.+)$/i);
    if (wildMatch) {
      const expectedProto = `${wildMatch[1].toLowerCase()}:`;
      const baseHost = wildMatch[2].toLowerCase();
      const host = parsedOrigin.hostname.toLowerCase();
      if (
        parsedOrigin.protocol === expectedProto &&
        host.length > baseHost.length + 1 &&
        host.endsWith("." + baseHost)
      ) {
        return true;
      }
    }
  }
  return false;
}

export function buildCorsHeaders(request, env) {
  const origin = request.headers.get("Origin");
  const headers = {
    Vary: "Origin",
    "Access-Control-Allow-Methods": "GET, POST, OPTIONS",
    "Access-Control-Allow-Headers": "Content-Type, Authorization, X-Order-Token",
    "Access-Control-Max-Age": "86400",
  };
  if (origin && isOriginAllowed(origin, env?.ALLOWED_ORIGINS)) {
    headers["Access-Control-Allow-Origin"] = origin;
  }
  return headers;
}

export function handlePreflight(request, env) {
  const origin = request.headers.get("Origin");
  if (origin && !isOriginAllowed(origin, env?.ALLOWED_ORIGINS)) {
    return new Response(JSON.stringify({ ok: false, error: "CORS_ORIGIN_NOT_ALLOWED" }), {
      status: 403,
      headers: { "Content-Type": "application/json", Vary: "Origin" },
    });
  }
  return new Response(null, { status: 204, headers: buildCorsHeaders(request, env) });
}
