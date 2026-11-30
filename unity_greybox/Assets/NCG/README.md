# Loading Screen + Top Up Bundle Assets

Semua ukuran pixel native. Scale pakai nearest neighbor (matikan anti-aliasing).
Detail posisi ada di `loading_assets/loading_layout.json` dan `topup_assets/topup_layout.json`.

## 1. loading_assets/ (scene 320x200)
- `layers/layer0..4_*.png`: background parallax. Layer 1-4 lebar 640 dan tileable horizontal. Kecepatan saran (px/frame): awan 0.5, kota 1, kampus 2, jalan 4.
- `van_drive.png`: van jalan, 4 frame (76x44), roda berputar. `van_smoke.png`: asap 4 frame (12x12).
- `logo.png` (192x72): logo placeholder "CAMPUS TCG" (nama game belum diketahui, ganti sesuai nama game). `logo_blank_title.png`: logo tanpa teks judul supaya bisa kamu isi sendiri.
- `bar_frame_9slice.png` (32x14, border 4) dan `bar_frame_200.png`, `bar_fill.png` (4 frame 16x8, tile dan geser), `bar_van_marker.png` (van mini penanda progres).
- `text_loading.png` (4 frame: LOADING, LOADING., ..., ...) dan `text_tap_to_start.png` (2 frame kedip).
- `card_back.png`, `card_front_rongawi.png`, `card_flip.png` (6 frame 24x34, spinner kartu berputar), `card_back_large.png` (40x56).
- `tip_panel_9slice.png` (32x24, border 6) untuk kotak tips.
- `preview_loading.gif`, `preview_loading_x3.png`, `preview_loaded_x3.png`: contoh jadi.

## 2. topup_assets/ (3 bundel)
| Bundel | Harga | Tema |
|---|---|---|
| MINI | Rp 18.000 | kantong uang + fragmen + 1 kartu |
| MEGA | Rp 34.000 | peti kayu + 2 kartu |
| ULTRA | Rp 54.000 | peti kerajaan ungu-emas bersinar + 3 kartu |

- `bundle_panel_<id>.png` (80x144): panel siap pakai, harga sudah tergambar, baris isi masih kosong (teks jumlah kamu tulis sendiri di `text_pos`). `*_sample.png` = versi dengan contoh angka.
- `hero_<id>_idle.png` (4 frame 64x64, sparkle + holo kartu) dan `hero_<id>.png` (statis).
- `card_rongawi_secret_idle.png` (4 frame 40x56) dan versi kecil 24x34.
- `icon_cash.png`, `icon_fragment.png`, `icon_card.png`, `badge_popular.png`, `badge_best_value.png`, `btn_buy_green_66x15.png`.
- Angka isi bundel (uang, fragmen, jumlah kartu) di preview hanya CONTOH, sesuaikan dengan ekonomi game.
