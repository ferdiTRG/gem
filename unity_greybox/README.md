# NCG Unity Greybox

This is the first Unity greybox implementation of the NCG game from the GDD.

## Open

1. Install/open Unity Hub.
2. Add this folder as a Unity project:
   `D:/iipeel/unity_greybox`
3. Open `Assets/NCG/Scenes/Main.unity`.
4. Press Play.

Recommended editor: Unity 2022.3 LTS or newer.

## UI direction

The top HUD follows the GDD: Coins, RPS, total Cards, and Stage. Gems and Energy are intentionally not included because they are not specified in the GDD.

## Included greybox loop

- Jualan: earn money with the Sell button.
- Shop/Gacha: buy a placeholder booster card and Merch Van.
- Deck/Album: collect cards and build a 5-card deck.
- Battle: resolve simplified auto-battles and advance stages.
- HUD: money, passive revenue, card count, and stage.
- Placeholder UI only: no final art, animation, sound, or production balancing yet.

## Current art integration

- Branch: `art/food-truck-ui`
- Source art: `Assets/NCG/Art/Backgrounds/NCG_MainHub.jpg` and runtime copy `Assets/Resources/NCG_MainHub.jpg`.
- The runtime UI uses a 1376×768 reference canvas, preserving the supplied 16:9 composition. The art is displayed as a non-raycast background; explicit transparent buttons provide interactions.
- Top bar values are rendered separately over the art: Money, RPS, Fragments, Stage, and Cards.
- The truck scene is the Sell hit area. It calls the existing `Sell()` method; the visible grey SELL action was removed. Upgrade remains a separate action.
- Bottom navigation provides Sell, Shop, Upgrade, Album, Deck, and Setting mappings. Shop, Album/Deck, Battle, and Settings remain greybox.

## Verification status

- Verified by source inspection: asset exists, runtime UI uses Scale With Screen Size (1376×768, Match 0.5), transparent raycast buttons, existing game methods, and the requested branch checkpoint.
- Requires Unity Editor Play-mode verification: imported sprite appearance, click coordinates at runtime, safe-area behavior, and Console error-free status.

## Open mapping decision

The supplied six-button art has both Album and Deck, while the current greybox has one combined Deck/Album screen. Both buttons currently route to that existing collection/deck flow. Setting routes to the existing Settings screen; there is no separate `Panel_Settings` in the current generated hierarchy.

