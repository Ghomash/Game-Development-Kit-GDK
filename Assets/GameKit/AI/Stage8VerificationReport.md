# Stage 8 — Production Readiness Verification Report

Date: 2026-12-18 (UTC)
Unity: 6000.6.4f1, Windows Standalone x64 (Player build) + Editor checks

## Player build verification

- Build: `Builds/Stage8/ShopTrialStage8.exe` from `Assets/GameKit/Templates/ShopTrial.unity` (result: Succeeded).
- Driver: `Assets/GDK/GameKit/Runtime/Diagnostics/GameKitStage8SelfCheck.cs` (active only with `-gdkStage8 fresh|relaunch`).
- Editor entry: `Ghomash/GameKit/Editor/GameKitStage8Checks.cs` -> menu `Ghomash/GameKit/Checks/Build and Run Stage 8 Player Checks`.
- Reports: `Stage8PlayerBuildReport.json`, `Stage8PlayerFreshReport.json`, `Stage8PlayerRelaunchReport.json`.

### Fresh run (new Player process, test save slot 88) — PASSED
- Test slot isolation: active slot 88, path `gamekit_slot_88.json`.
- Fresh state: Coins 100, Gems 0.
- Starter purchase: Coins 100->40, Gems 0->1; `ShopSystem.Purchased` = 1, EventBus `ShopTransactionResult` = 1, `AudioManager.SfxPlayed` = 1; save file written; HUD text matched.
- Repeat one-time purchase: `AlreadyPurchased`, no state or save change.
- Earn +25, refill purchase: Coins 65->15, Gems 1->2; duplicate same requestId returned `DuplicateRequest`, no state or save change.
- Insufficient funds: `MissingCurrency`, no state or save change.
- Injected item-grant failure (`ShopSystem.TestFailDuringItemGrant`): `GrantFailed`, rolled back, no Purchased event, save hash unchanged.
- Injected save failure (`SaveSystem.TestFailBeforeWrite`): `SaveFailed`, rolled back, no Purchased event, save hash unchanged; reload matched; next purchase succeeded once.
- Chest default claim id `default-chest`: +30 coins granted once (50->80); repeat returned no reward.
- Wheel default claim id `default-wheel`: +1 gem granted once (3->4); repeat returned null.
- `ResetChestClaim`/`ResetWheelClaim`: new GUID claim ids saved and reloaded; chest +30 (80->110), wheel +1 gem (4->5); final HUD `Coins: 110    Gems: 5    Inventory: Trial Gem (shop-trial.gem) x5`.

### Relaunch run (second Player process, same slot 88) — PASSED
- Loaded state: Coins 110, Gems 5, starterCount 1, refillCount 2, HUD matched.
- Claim ids persisted across restart; `OpenChest(null)` and `SpinWheel(null)` granted nothing; default and reset grants still recorded.
- Starter returned `AlreadyPurchased`; requestId `stage8-req-refill` returned `DuplicateRequest`.
- New purchase after restart: earn +100, refill bought, Coins 110->160, Gems 5->6, refillCount 3, reloaded state matched.
- Main save slot 0 hash unchanged across both Player runs (`19ccd78f...1fb7`).
- Test slot 88 deleted at the end.

## Changes made

- `Assets/GDK/GameKit/Runtime/Shop/ShopTrial.cs`: ShopTrial is now a save participant (`shop_trial` chunk). Default claim ids are stable (`default-chest`, `default-wheel`). `ResetChestClaim`/`ResetWheelClaim` create a new GUID claim id and save it. Explicit claim ids are saved after a successful grant.
- `Assets/GDK/GameKit/Runtime/Diagnostics/GameKitStage8SelfCheck.cs`: Player self-check driver (new).
- `Assets/GDK/GameKit/Editor/GameKitStage8Checks.cs`: Player build + two-process run + report writer (new).
- `Assets/GDK/GameKit/Runtime/Feedback/FeedbackManager.cs` and `Assets/GDK/Utility/Runtime/ir.ghomash.utility/Tools/Vibration.cs`: `Handheld.Vibrate` is now compiled only for Android/iOS. The first real Player build failed with 6 errors because `Handheld` does not exist for Windows Standalone in Unity 6000.6.

## Regression checks (all re-run after the changes)

| Suite | Mode | Result |
|---|---|---|
| SaveChecks | Edit | 11/11 passed |
| AssetLibraryChecks | Edit | 24/24 passed |
| RoleSuggestionChecks | Edit | 19/19 passed |
| TemplateSceneChecks | Edit | 27/27 passed |
| FlowChecks | Play (GameKitDemo) | 11/11 passed |
| ShopFlowChecks (Stage 7) | Play (ShopTrial, slot 77) | 8/8 passed |
| TemplateScenePlayChecks (Stage 6) | Play (Pickup, GemRush, ShopTrial slot 97) | 3/3 passed |

Note: the first Stage 6 Play run had a ShopTrial timeout caused by a concurrent script eval during the run; the clean rerun passed 3/3.

## Architecture / dependency findings

- Runtime assembly `Ghomash.GameKit` has 0 references to `UnityEditor`.
- Input: project uses Input System (`activeInputHandler = 2`, both). No change.
- Build warning found in third-party code: Feel v5 uses deprecated `BinaryFormatter` (UAC0023). Not changed.
- Risk found during regression: `GameKitFlowChecks` runs in `GameKitDemo` scene, whose services use save slot 0. That Play Mode run wrote `gamekit_slot_0.json` (hash changed from `19ccd78f...` to `f948d13c...`). The stage test suites themselves do not touch slot 0, but the demo scene does. The previous slot 0 content was not backed up and cannot be restored.

## Not verified (honest limits)

- Real mouse clicks on the IMGUI buttons were not simulated. Button handlers call the same methods verified by the Player self-check.
- Visual HUD on screen was not observed; only HUD text strings were checked.
- Audible sound was not heard; only `AudioManager.SfxPlayed` event counts were checked in the Player build.
- Manual close/relaunch with a visible window was not done by hand; relaunch was two separate Player processes started by the build check.
