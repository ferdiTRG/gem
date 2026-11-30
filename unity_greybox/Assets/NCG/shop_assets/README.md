# Shop Assets (toko di dalam mobil)

Semua ukuran dalam pixel native. Scale dengan nearest neighbor (matikan filter/anti-aliasing).

## Scene
- `shop_bg_empty.png` (320x216): interior toko: awning, lampu, rak 2 tingkat, counter, plat harga kosong. Pakai ini di game, lalu taruh sprite pack di posisi slot.
- `shop_bg_full_preview.png` / `preview_x3.png` / `preview_anim.gif`: contoh tampilan jadi (hanya preview).
- `shop_layout.json`: posisi tiap slot (x, y, w, h), posisi plat harga (`tag`) dan area teks harga (`text_area`).

## Slot
| Slot | Item | Harga (dari UI kamu) |
|---|---|---|
| Rak atas kiri | Starter Pack: Campus Origin | Rp 250 |
| Rak atas tengah | Expansion Pack: Lab Expansion Vol 1 | Rp 750 |
| Rak atas kanan | Ultimate Pack: Rongawi Limited Secret | Rp 2000 |
| Rak bawah kiri | Merchandise: Figure Collection (3 figur chibi di pedestal) | Rp 2000 |
| Rak bawah kanan | Craft Free Pack | 10 fragment |

## Pack (32x48)
Per pack ada 3 file di `packs/`:
- `*_idle.png`: sheet 8 frame (256x48), animasi kilau lewat. Frame 0 dan 7 polos. Mainkan ~8 fps, beri jeda antar loop.
- `*_hover.png`: outline kuning, dipakai saat kursor/tap di atas pack.
- `*_disabled.png`: abu-abu (tidak cukup uang / sudah habis).
Pack Rongawi punya efek holo pelangi + sparkle.

## Merch, props, UI
- `merch/`: 6 figur koleksi chibi (princess, witch, elf, angel, catgirl, redmage), masing-masing 24x32: `figure_<nama>.png` (statis) dan `figure_<nama>_idle.png` (4 frame, sparkle berkedip, 96x32). `merch_display_idle.png` (8 frame, 64x50) adalah etalase pedestal berisi 3 figur untuk di rak; `merch_display.png` versi statis.
- `props/`: fragment jar, piggy bank, cactus, boxes, register, sign OPEN/SHOP, poster (sudah menyatu di background, dipisah kalau mau dipakai sendiri).
- `ui/price_tag.png` (34x11, area teks 28x5 mulai offset 3,3), `badge_new`, `badge_sold`, `badge_limited`, `icon_coin`, `icon_fragment`.
- `ui/ui_buttons.png` (128x32): 4 state (normal, hover, pressed, disabled) x 2 warna (hijau = beli/buka, biru = craft). Tiap tombol 32x16, 9-slice border 4 px.

## Contoh Phaser 3
```js
// config: { pixelArt: true }
this.load.image('shopbg', 'shop_assets/shop_bg_empty.png');
this.load.spritesheet('pk_campus', 'shop_assets/packs/pack_starter_campus_origin_idle.png', {frameWidth: 32, frameHeight: 48});
this.load.image('pk_campus_hover', 'shop_assets/packs/pack_starter_campus_origin_hover.png');
this.anims.create({key:'shine_campus', frames:this.anims.generateFrameNumbers('pk_campus'), frameRate:8, repeat:-1, repeatDelay:1500});
const p = this.add.sprite(48, 40, 'pk_campus').setOrigin(0).setInteractive().play('shine_campus');
```
