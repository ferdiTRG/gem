// Katalog bundle otoritatif di sisi server.
// Klien hanya mengirim bundle_id; harga (IDR) dan reward selalu ditentukan oleh server.
export const BUNDLE_CATALOG = Object.freeze({
  mini: Object.freeze({
    id: "mini",
    name: "MINI BUNDLE",
    priceIdr: 18000,
    reward: Object.freeze({
      bundle_id: "mini",
      coins: 50000,
      fragments: 100,
      bonus_pack_id: "ultimate",
      bonus_pack_count: 1,
    }),
  }),
  mega: Object.freeze({
    id: "mega",
    name: "MEGA BUNDLE",
    priceIdr: 34000,
    reward: Object.freeze({
      bundle_id: "mega",
      coins: 150000,
      fragments: 300,
      bonus_pack_id: "ultimate",
      bonus_pack_count: 3,
    }),
  }),
  ultra: Object.freeze({
    id: "ultra",
    name: "ULTRA BUNDLE",
    priceIdr: 54000,
    reward: Object.freeze({
      bundle_id: "ultra",
      coins: 400000,
      fragments: 800,
      bonus_pack_id: "ultimate",
      bonus_pack_count: 8,
    }),
  }),
});

export function getBundle(bundleId) {
  if (typeof bundleId !== "string") return null;
  const key = bundleId.trim().toLowerCase();
  return Object.prototype.hasOwnProperty.call(BUNDLE_CATALOG, key) ? BUNDLE_CATALOG[key] : null;
}
