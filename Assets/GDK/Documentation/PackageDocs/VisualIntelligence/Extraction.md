# Extraction operations

## Offline, no Unity required

From GDK repository root, Python 3.9+ (Pillow needed only for atlas):

```bash
python Tools/VisualIntelligence/visual_catalog.py build
python Tools/VisualIntelligence/visual_catalog.py validate
python -m pip install -r Tools/VisualIntelligence/requirements.txt
python Tools/VisualIntelligence/visual_atlas.py source
```

Source atlas is in `Library/GDKVisualIntelligence/atlas_source`. Open a contact sheet and use its `index.json` to resolve the tile number + filename to the exact candidate. The sheets include reference screenshots separately from source sprites, and VFX dependency textures in their own pages with referencing prefab keys. Texture previews do not show VFX motion or final composition; do not treat them as new Unity assets.

## Unity Editor (recommended first pilot)

Use the actual GDK Unity 6000.6.4f1 project, not a sparse archive. Let it compile. Run **Ghomash > GameKit > AI > Visual Intelligence > Extract Pilot** (first 3 records per catalog), inspect Console, then open `Library/GDKVisualIntelligence/unity/last_run.json`. Check individual `record.json` and PNGs. A GUI pilot may contain prefabs only. To explicitly sample sources/FX/shaders by package, use Run below.

From a CLI-connected Editor or custom editor automation call:
```csharp
Ghomash.GameKit.Editor.GameKitVisualExtractor.Run("epic_toon_fx", 0, 5, false, false);
```
Arguments: catalog (all, gui_kit, epic_toon_fx, allin1), offset, limit **per catalog**, force refresh, suppress progress UI (batch). Offset/limit deterministic according to JSONL order; `all` means same shard for each catalog. Editor menu "Extract All" is intentionally explicit, cancelable between assets, and can take significant time.

Alternative Unity executable (PowerShell example; adjust path):
```powershell
$Unity = "C:\Program Files\Unity\Hub\Editor\6000.6.4f1\Editor\Unity.exe"
$Project = (Get-Location).Path
& $Unity -batchmode -projectPath $Project -executeMethod Ghomash.GameKit.Editor.GameKitVisualExtractor.RunBatch -gdkVisualPackage all -gdkVisualOffset 0 -gdkVisualLimit 3 -logFile "$Project\visual-pilot.log"
```
Do not use -nographics. Close any Editor locking the same project before this alternative. Exit 0 = success for selected entries, 2 = at least one failed/partial/canceled, 1 = runner failure. Inspect report and actual renders even on exit 0. For a full run choose limit 2147483647 or use bounded shards. The record cache skips prior successful matching outputs. Set -gdkVisualForce true to refresh.
```bash
python Tools/VisualIntelligence/visual_atlas.py unity
```
Output: `Library/GDKVisualIntelligence/atlas_unity`. No frame is promoted if its record is partial or failed.

## Acceptance checks on your Unity machine

1. Confirm compilation and no asset/import edits or unexpected scene changes.
2. Independently verify several Sprite and Prefab GUID/local IDs against Gateway, including preview references. Missing keys must report a failure rather than choose by filename.
3. VFX: confirm front/oblique frame sequences, seeds, relative framing, particle counts, loop/horizon and nonblank middle frames on one-shot and looping effects.
4. GUI: inspect sprite with alpha, static panel and a layout with TMP; test actual responsive and scripted states separately.
5. Shader: compare baseline/enabled/default/sweep; validate fade noise and proper keyword; unsupported pipeline must be flagged; scan for pink rendering manually.
6. Rerun same shard; successes should be cached. Force rerun or change a dependency; those outputs should refresh. Cancel full run and resume the same shard.
7. Inspect original asset hashes and Git status. No vendor edits should occur. Report Unity version, graphics backend and failures.

**Verification status:** Python generator and atlas can be validated here; Unity compilation/renders require the actual Editor and graphics device. Do not call Phase 2 fully runtime-validated until completing the pilot.
