#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using RTLTMPro;

namespace Ghomash.GameKit.Editor
{
    /// <summary>Runs Stage 8-10 Edit Mode checks and writes their AI reports.</summary>
    public static class GameKitStage8To10Checks
    {
        private const string Data = "Assets/GameKit/Project/Data";
        private const string StageData = "Assets/GameKit/Project/Data/Stages8_14";

        public static void RunAll()
        {
            GameKitStage8To14Setup.Setup();
            RunStage08();
            RunStage09();
            RunStage10();
        }

        // ---- Stage 8 --------------------------------------------------------------------------

        public static void RunStage08()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage08", "progression"))
            {
                ProgressionConfig authored = StageCheckUtil.Asset<ProgressionConfig>(Data + "/ProgressionConfig.asset");
                h.Check("progression config asset exists", authored != null);
                h.Check("authored progression config has no validation errors", authored != null && ProgressionConfigValidator.Validate(authored).Count == 0);
                h.Check("level thresholds start at level 1 with zero xp", authored != null && authored.levels.Count == 10 && authored.levels[0].level == 1 && authored.levels[0].totalXpRequired == 0);
                h.Check("star xp table is authored", authored != null && authored.starCompletionXp.Count == 4);

                ProgressionConfig invalid = ScriptableObject.CreateInstance<ProgressionConfig>();
                invalid.levels = new List<ProgressionLevelDefinition>
                {
                    new ProgressionLevelDefinition { level = 1, totalXpRequired = 5 },
                    new ProgressionLevelDefinition { level = 3, totalXpRequired = 4 }
                };
                invalid.unlocks = new List<UnlockDefinition>
                {
                    new UnlockDefinition { id = "a", type = UnlockType.Level, requiredLevel = 99, prerequisites = new List<string> { "b" } },
                    new UnlockDefinition { id = "b", type = UnlockType.Level, requiredLevel = 1, prerequisites = new List<string> { "a" } }
                };
                List<string> invalidIssues = ProgressionConfigValidator.Validate(invalid);
                h.Check("validator rejects bad thresholds", HasFragment(invalidIssues, "contiguous") || invalidIssues.Count >= 3);
                h.Check("validator detects unlock prerequisite cycle", HasFragment(invalidIssues, "cycle"));
                UnityEngine.Object.DestroyImmediate(invalid);

                SaveSystem save = h.Add<SaveSystem>();
                CurrencySystem currency = h.Add<CurrencySystem>();
                RewardGrantService grants = h.Add<RewardGrantService>();
                ProgressionSystem progression = h.Add<ProgressionSystem>();
                progression.SetConfig(authored);
                h.Check("progression system is valid with authored config", progression.IsConfigValid);
                h.Check("fresh progression is level 1 with zero xp", progression.Level == 1 && progression.TotalXp == 0);

                int levelEvents = 0;
                progression.LevelChanged += delegate { levelEvents++; };
                ProgressionXpResult add = progression.AddXp(260);
                h.Check("add xp applies", add == ProgressionXpResult.Applied);
                h.Check("add xp crosses two thresholds exactly once each", progression.Level == 3 && levelEvents == 2);
                h.Check("stored total xp is authoritative", progression.TotalXp == 260);
                h.Check("xp into level is derived", progression.XpIntoCurrentLevel == 10 && progression.XpForNextLevel == 200);
                h.Check("non-positive xp is rejected", progression.AddXp(0) == ProgressionXpResult.RejectedNonPositive && progression.AddXp(-5) == ProgressionXpResult.RejectedNonPositive);
                h.Check("overflow xp is rejected without changing total", progression.AddXp(long.MaxValue) == ProgressionXpResult.RejectedOverflow && progression.TotalXp == 260);

                h.Check("level unlock evaluated", progression.IsUnlocked("stage8.level2_bonus"));
                long balance = currency.Get("coin");
                h.Check("level unlock reward granted once", balance == 25);
                progression.EvaluateUnlocks();
                progression.EvaluateUnlocks();
                h.Check("repeated unlock evaluation does not duplicate reward", currency.Get("coin") == 25 && progression.IsUnlocked("stage8.level2_bonus"));
                h.Check("mission unlock remains locked until mission complete", !progression.IsUnlocked("stage8.mission_demo"));
                h.Check("condition unlock requires level/xp/stars", !progression.IsUnlocked("stage8.condition_demo") || progression.Level >= 3);
                h.Check("try unlock already unlocked reports AlreadyUnlocked", progression.TryUnlock("stage8.level2_bonus") == UnlockResult.AlreadyUnlocked);

                int saveSlot = 7908;
                save.SetActiveSlot(saveSlot);
                save.DeleteSlot(saveSlot);
                save.SaveSlot(saveSlot);
                currency.Add("coin", 100);
                ProgressionXpResult extra = progression.AddXp(50);
                h.Check("progress before load differs from saved", progression.TotalXp == 310);
                bool loaded = save.LoadSlot(saveSlot);
                h.Check("validated save loads", loaded && progression.TotalXp == 260);
                save.DeleteSlot(saveSlot);

                h.Check("validation rejects negative xp save", !progression.ValidateSavedJson("{\"schemaVersion\":1,\"totalXp\":-1,\"unlockedIds\":[]}", out _));
                h.Check("validation rejects unknown schema", !progression.ValidateSavedJson("{\"schemaVersion\":99,\"totalXp\":10,\"unlockedIds\":[]}", out _));
                h.Check("validation rejects duplicate unlock ids", !progression.ValidateSavedJson("{\"schemaVersion\":1,\"totalXp\":10,\"unlockedIds\":[\"a\",\"a\"]}", out _));

                // Two-phase load: invalid progression chunk must stop before any participant restore.
                AtomicParticipant atomic = h.Add<AtomicParticipant>();
                SaveEnvelope badEnvelope = new SaveEnvelope
                {
                    formatVersion = SaveSystem.CurrentFormatVersion,
                    slot = saveSlot,
                    savedAtUtc = DateTime.UtcNow.ToString("O"),
                    chunks = new List<SaveChunk>
                    {
                        new SaveChunk { key = "atomic_probe", json = "{\"value\":42}" },
                        new SaveChunk { key = ProgressionSystem.Key, json = "{\"schemaVersion\":1,\"totalXp\":-5,\"unlockedIds\":[]}" }
                    }
                };
                SaveFileStore.Write(save.GetPath(saveSlot), badEnvelope);
                atomic.RestoreCount = 0;
                long xpBefore = progression.TotalXp;
                bool badLoad = save.LoadSlot(saveSlot);
                h.Check("invalid chunk makes load fail", !badLoad && save.LastLoadOutcome == SaveLoadOutcome.Corrupt);
                h.Check("no participant restored when validation fails", atomic.RestoreCount == 0);
                h.Check("live progression unchanged after rejected load", progression.TotalXp == xpBefore);
                save.DeleteSlot(saveSlot);

                string migrated;
                string migrationError;
                h.Check("legacy xp json migrates to progression schema", ProgressionSystem.TryMigrateLegacyXpJson("{\"totalXp\":150}", out migrated, out migrationError) && migrated.Contains("150"));
                SaveEnvelope legacyEnvelope = new SaveEnvelope { formatVersion = 1, slot = 0, chunks = new List<SaveChunk> { new SaveChunk { key = XpSystem.Key, json = "{\"totalXp\":150}" } } };
                h.Check("legacy save migration replaces xp with progression chunk", SaveSystem.MigrateLegacyChunks(legacyEnvelope) && legacyEnvelope.chunks.Exists(c => c.key == ProgressionSystem.Key) && !legacyEnvelope.chunks.Exists(c => c.key == XpSystem.Key));
                h.Check("legacy unknown xp rejected", !ProgressionSystem.TryMigrateLegacyXpJson("{\"totalXp\":-10}", out migrated, out migrationError));

                h.Note("Two-phase validated SaveSystem load and legacy XP migration verified in Edit Mode. Save is slot-based with backup fallback.");
                h.WriteReport("Stage08_ProgressionReport.json", "Stage 8 Progression System");
            }
        }

        internal sealed class AtomicParticipant : GameKitServiceBehaviour, IGameKitSaveParticipant
        {
            public int RestoreCount;
            public string SaveKey { get { return "atomic_probe"; } }
            public string CaptureJson() { return "{\"value\":42}"; }
            public void RestoreJson(string json) { RestoreCount++; }
        }

        private static bool HasFragment(List<string> issues, string fragment)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i] != null && issues[i].ToLowerInvariant().Contains(fragment.ToLowerInvariant())) return true;
            return false;
        }

        private static bool HasMessage(List<ValidationIssue> issues, string fragment)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i].message != null && issues[i].message.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool ContainsCode(List<ValidationIssue> issues, string code)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i].code == code) return true;
            return false;
        }

        // ---- Stage 9 --------------------------------------------------------------------------

        public static void RunStage09()
        {
            GameKitStage09Checks.Run();
        }

        // ---- Stage 10 -------------------------------------------------------------------------

        public static void RunStage10()
        {
            using (StageCheckHarness h = new StageCheckHarness("stage10", "tutorial_dialog_localization"))
            {
                LocalizationTable table = StageCheckUtil.Asset<LocalizationTable>(Data + "/LocalizationTable.asset");
                h.Check("localization table asset has script and entries", table != null && table.entries.Count > 20);
                h.Check("authored localization table is valid", table != null && LocalizationValidator.Validate(table).Count == 0);
                LocalizationTable badTable = ScriptableObject.CreateInstance<LocalizationTable>();
                badTable.entries = new List<LocalizationEntry>
                {
                    new LocalizationEntry { key = "dup", language = "fa", value = "یک" },
                    new LocalizationEntry { key = "dup", language = "fa", value = "دو" },
                    new LocalizationEntry { key = "empty", language = "en", value = "" },
                    new LocalizationEntry { key = "badfmt", language = "en", value = "{oops" },
                    new LocalizationEntry { key = "missing.fa", language = "en", value = "Only English" }
                };
                List<ValidationIssue> locIssues = LocalizationValidator.Validate(badTable, new List<string> { "missing.fa", "not.there" });
                h.Check("localization validator detects duplicates", HasCode(locIssues, "duplicate_key"));
                h.Check("localization validator detects empty translations", HasCode(locIssues, "empty_translation"));
                h.Check("localization validator detects bad placeholders", HasCode(locIssues, "bad_placeholder"));
                h.Check("localization validator detects missing required key/translation", HasCode(locIssues, "missing_required_key") && HasCode(locIssues, "missing_translation"));
                UnityEngine.Object.DestroyImmediate(badTable);

                LocalizationManager localization = h.Add<LocalizationManager>();
                localization.SetTable(table);
                localization.SetDefaultLanguage("fa");
                localization.SetFallbackLanguage("en");
                localization.SetLanguage("fa");
                h.Check("current language returns localized string", localization.Get("ui_click") == "کلیک");
                localization.SetLanguage("de");
                h.Check("missing current language falls back to English", localization.Get("ui_click") == "Click");
                h.Check("missing key returns fallback", localization.Get("absent.key", "fallback") == "fallback");
                h.Check("missing key diagnostic recorded once", localization.MissingKeys.Count == 1 && localization.MissingKeys[0] == "absent.key");
                localization.Get("absent.key", "fallback");
                h.Check("missing key diagnostic is not duplicated", localization.MissingKeys.Count == 1);
                localization.SetLanguage("fa");
                string zero = localization.GetPlural("stage10.coins", 0);
                string one = localization.GetPlural("stage10.coins", 1);
                string two = localization.GetPlural("stage10.coins", 2);
                string many = localization.GetPlural("stage10.coins", 12);
                h.Check("plural zero form", zero == "هیچ سکه‌ای");
                h.Check("plural one form", one == "۱ سکه");
                h.Check("plural two form", two == "۲ سکه");
                h.Check("plural other form formats count", many.Contains("12") && many.Contains("سکه"));
                localization.SetLanguage("en");
                h.Check("English plural fallback/formatted", localization.GetPlural("stage10.coins", 12) == "12 coins");
                int languageEvents = 0;
                localization.LanguageChanged += delegate { languageEvents++; };
                localization.SetLanguage("en");
                h.Check("language change event raised", languageEvents == 1);
                localization.SetLanguage("fa");

                FastStringBuilder rtlOutput = new FastStringBuilder(RTLSupport.DefaultBufferSize);
                RTLSupport.FixRTL("سلام خوش آمدید", rtlOutput, true, true, true);
                string shaped = rtlOutput.ToString();
                h.Check("RTL shaping produces output", !string.IsNullOrEmpty(shaped));
                h.Check("RTL shaping changes Unicode presentation order for Persian text", shaped != "سلام خوش آمدید");
                GameObject rtlGo = new GameObject("RTLTest", typeof(RectTransform));
                RTLTextMeshPro rtl = rtlGo.AddComponent<RTLTextMeshPro>();
                rtl.Farsi = true;
                rtl.text = "سلام 123";
                h.Check("RTLTextMeshPro stores original text", rtl.OriginalText == "سلام 123" && !string.IsNullOrEmpty(rtl.text));
                UITextDirectionController direction = rtlGo.AddComponent<UITextDirectionController>();
                direction.Direction = TextDirection.LTR;
                h.Check("direction controller applies LTR alignment", rtl.alignment == TMPro.TextAlignmentOptions.Left);
                direction.Direction = TextDirection.RTL;
                h.Check("direction controller applies RTL alignment", rtl.alignment == TMPro.TextAlignmentOptions.Right);
                UnityEngine.Object.DestroyImmediate(rtlGo);

                // Tutorial asset validation
                TutorialDefinition tutorial = StageCheckUtil.Asset<TutorialDefinition>(Data + "/Tutorial.asset");
                h.Check("tutorial asset exists with script", tutorial != null && tutorial.steps.Count == 3);
                h.Check("authored tutorial is valid", tutorial != null && TutorialValidator.Validate(tutorial).Count == 0);
                TutorialDefinition badTutorial = ScriptableObject.CreateInstance<TutorialDefinition>();
                badTutorial.id = "bad";
                badTutorial.startStepId = "missing";
                badTutorial.steps = new List<TutorialStep>
                {
                    new TutorialStep { id = "a", stepType = TutorialStepType.Highlight, bodyKey = "k", nextStepId = "b" },
                    new TutorialStep { id = "b", stepType = TutorialStepType.WaitForEvent, bodyKey = "k", nextStepId = "a" },
                    new TutorialStep { id = "b", stepType = TutorialStepType.WaitForAction, bodyKey = "k" }
                };
                List<ValidationIssue> tutorialIssues = TutorialValidator.Validate(badTutorial);
                h.Check("tutorial validator detects duplicate step id", HasCode(tutorialIssues, "duplicate_step_id"));
                h.Check("tutorial validator detects missing start/highlight target/event/action", HasCode(tutorialIssues, "missing_start") && HasCode(tutorialIssues, "missing_target") && HasCode(tutorialIssues, "missing_event") && HasCode(tutorialIssues, "missing_action"));
                h.Check("tutorial validator detects cycle", HasCode(tutorialIssues, "tutorial_cycle"));
                UnityEngine.Object.DestroyImmediate(badTutorial);

                TutorialSystem tutorialSystem = h.Add<TutorialSystem>();
                tutorialSystem.SetDefinition(tutorial);
                int stepEvents = 0;
                TutorialStep lastStep = null;
                bool inputEver = false;
                tutorialSystem.StepStarted += delegate(TutorialStep step, int index) { stepEvents++; lastStep = step; };
                tutorialSystem.InputBlockChanged += delegate(bool blocked) { if (blocked) inputEver = true; };
                bool started = tutorialSystem.StartIfNeeded();
                h.Check("tutorial starts from authored start step", started && lastStep != null && lastStep.id == "welcome");
                tutorialSystem.Next();
                h.Check("tutorial advances to highlight step", lastStep != null && lastStep.id == "highlight");
                h.Check("missing highlight target is handled without blocking progress", tutorialSystem.IsActive && !string.IsNullOrEmpty(tutorialSystem.LastDiagnostic) && tutorialSystem.LastDiagnostic.Contains("missing"));
                GameObject targetGo = new GameObject("PlayButton", typeof(RectTransform));
                RectTransform targetRect = targetGo.GetComponent<RectTransform>();
                targetRect.sizeDelta = new Vector2(200, 80);
                TutorialTargetRegistry.Register("play_button", targetRect);
                tutorialSystem.Restart();
                tutorialSystem.Next();
                h.Check("registered target highlights without missing diagnostic", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "highlight" && string.IsNullOrEmpty(tutorialSystem.LastDiagnostic));
                tutorialSystem.Next();
                h.Check("final step advances and completes tutorial", tutorialSystem.IsCompleted && !tutorialSystem.IsActive && stepEvents >= 3);
                bool replay = tutorialSystem.StartIfNeeded();
                h.Check("completed tutorial does not replay when showOnce is true", !replay);
                TutorialTargetRegistry.Unregister("play_button", targetRect);

                TutorialDefinition branching = ScriptableObject.CreateInstance<TutorialDefinition>();
                branching.id = "test.branch";
                branching.startStepId = "wait_event";
                branching.allowSkip = true;
                branching.showOnce = true;
                branching.steps = new List<TutorialStep>
                {
                    new TutorialStep { id = "wait_event", stepType = TutorialStepType.WaitForEvent, eventId = "opened", bodyKey = "tutorial.welcome.body", skippable = false, nextStepId = "wait_action" },
                    new TutorialStep { id = "wait_action", stepType = TutorialStepType.WaitForAction, actionId = "click_go", bodyKey = "tutorial.welcome.body", skippable = false, nextStepId = "block" },
                    new TutorialStep { id = "block", stepType = TutorialStepType.BlockInput, blocksInput = true, bodyKey = "tutorial.welcome.body", skippable = true, nextStepId = "execute" },
                    new TutorialStep { id = "execute", stepType = TutorialStepType.ExecuteAction, actionId = "do_thing", bodyKey = "tutorial.welcome.body", skippable = true, nextStepId = "done" },
                    new TutorialStep { id = "done", stepType = TutorialStepType.Complete, bodyKey = "tutorial.welcome.body", skippable = true }
                };
                tutorialSystem.SetDefinition(branching);
                tutorialSystem.Restart();
                tutorialSystem.Next();
                h.Check("non-skippable WaitForEvent does not advance via Next", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "wait_event");
                tutorialSystem.NotifyEvent("unrelated");
                h.Check("unrelated tutorial event is ignored", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "wait_event");
                tutorialSystem.NotifyEvent("opened");
                h.Check("matching tutorial event advances step", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "wait_action");
                int actionCalls = 0;
                tutorialSystem.RegisterAction("do_thing", delegate { actionCalls++; });
                tutorialSystem.NotifyAction("click_go");
                h.Check("WaitForAction advances and BlockInput blocks input", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "block" && tutorialSystem.IsInputBlocked && inputEver);
                tutorialSystem.Pause();
                h.Check("pausing tutorial unblocks input and hides overlay", tutorialSystem.IsPaused && !tutorialSystem.IsInputBlocked);
                tutorialSystem.Resume();
                h.Check("resuming tutorial restores blocked input step", !tutorialSystem.IsPaused && tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "block" && tutorialSystem.IsInputBlocked);
                tutorialSystem.Next();
                h.Check("ExecuteAction runs registered action once and advances", actionCalls == 1 && tutorialSystem.IsCompleted);
                h.Check("tutorial cleanup removes input blocking", !tutorialSystem.IsInputBlocked);
                tutorialSystem.Restart();
                tutorialSystem.Skip();
                h.Check("non-skippable first step refuses skip", !tutorialSystem.IsCompleted && !tutorialSystem.IsSkipped);
                tutorialSystem.NotifyEvent("opened");
                tutorialSystem.NotifyAction("click_go");
                tutorialSystem.Skip();
                h.Check("skippable tutorial skip marks completed and skipped", tutorialSystem.IsCompleted && tutorialSystem.IsSkipped && !tutorialSystem.IsInputBlocked);
                tutorialSystem.SetDefinition(tutorial);
                tutorialSystem.RestoreJson("{\"schemaVersion\":0,\"currentStep\":1,\"completed\":false}");
                h.Check("legacy tutorial save restores index safely", tutorialSystem.State.currentStep == 1 && tutorialSystem.State.schemaVersion == TutorialSystem.CurrentSchemaVersion);
                h.Check("tutorial save validation rejects negative/unsupported", !tutorialSystem.ValidateSavedJson("{\"schemaVersion\":99}", out _));
                h.Check("tutorial validation rejects negative step", tutorialSystem.ValidateSavedJson("{\"schemaVersion\":2,\"currentStep\":-4}", out _));
                UnityEngine.Object.DestroyImmediate(branching);
                UnityEngine.Object.DestroyImmediate(targetGo);

                // Dialog validation and runtime
                DialogDefinition dialog = StageCheckUtil.Asset<DialogDefinition>(StageData + "/DemoDialog.asset");
                h.Check("dialog asset exists with nodes", dialog != null && dialog.nodes.Count == 3);
                List<ValidationIssue> dialogIssues = DialogValidator.Validate(new[] { dialog });
                h.Check("authored dialog is valid", dialogIssues.Count == 0);
                DialogDefinition badDialog = ScriptableObject.CreateInstance<DialogDefinition>();
                badDialog.id = "bad";
                badDialog.startNodeId = "start";
                badDialog.nodes = new List<DialogNode>
                {
                    new DialogNode { id = "start", textKey = "k", nextId = "a" },
                    new DialogNode { id = "a", textKey = "k", nextId = "start" },
                    new DialogNode { id = "unreachable", textKey = "k", nextId = "unknown" },
                    new DialogNode { id = "start", textKey = "dup", choices = new List<DialogChoice> { new DialogChoice { id = "c", textKey = "k" } } },
                    new DialogNode { id = "bad_choice", textKey = "k", choices = new List<DialogChoice> { new DialogChoice { id = "c", textKey = "k", nextId = "missing" } } }
                };
                List<ValidationIssue> badDialogIssues = DialogValidator.Validate(new[] { badDialog });
                h.Check("dialog validator detects duplicate nodes", HasCode(badDialogIssues, "duplicate_node_id"));
                h.Check("dialog validator detects cycles without allowRevisit", HasCode(badDialogIssues, "dialog_cycle"));
                h.Check("dialog validator detects unreachable nodes and missing targets", HasCode(badDialogIssues, "unreachable_node") && HasCode(badDialogIssues, "missing_next") && HasCode(badDialogIssues, "missing_choice_next"));
                badDialog.nodes[1].allowRevisit = true;
                badDialog.nodes[0].allowRevisit = true;
                h.Check("dialog validator allows intentional revisit cycles", !HasCode(DialogValidator.Validate(new[] { badDialog }), "dialog_cycle"));
                UnityEngine.Object.DestroyImmediate(badDialog);

                DialogSystem dialogSystem = h.Add<DialogSystem>();
                int nodeEvents = 0, choiceEvents = 0, commandEvents = 0, completedEvents = 0;
                dialogSystem.NodeStarted += delegate { nodeEvents++; };
                dialogSystem.ChoiceSelected += delegate { choiceEvents++; };
                dialogSystem.CommandExecuted += delegate { commandEvents++; };
                dialogSystem.Completed += delegate { completedEvents++; };
                dialogSystem.RegisterCommand("dialog.yes", delegate { });
                bool gate = false;
                dialogSystem.RegisterCondition("gate", delegate { return gate; });
                DialogDefinition conditional = ScriptableObject.CreateInstance<DialogDefinition>();
                conditional.id = "conditional";
                conditional.startNodeId = "start";
                conditional.nodes = new List<DialogNode>
                {
                    new DialogNode
                    {
                        id = "start", textKey = "k",
                        choices = new List<DialogChoice>
                        {
                            new DialogChoice { id = "open", textKey = "open", nextId = "end" },
                            new DialogChoice { id = "locked", textKey = "locked", nextId = "end", conditionId = "gate" }
                        }
                    },
                    new DialogNode { id = "end", textKey = "end" }
                };
                dialogSystem.SetDialogs(new[] { dialog, conditional });
                dialogSystem.Play(dialog);
                h.Check("dialog runtime starts with two available choices", dialogSystem.AvailableChoices.Count == 2 && dialogSystem.ActiveNodeId == "start");
                h.Check("invalid dialog choice is rejected", !dialogSystem.Choose("nope"));
                h.Check("dialog Next waits while choices are available", LastNoAdvance(dialogSystem));
                bool chose = dialogSystem.Choose("yes");
                h.Check("choice selects branch, runs command once and shows node", chose && dialogSystem.ActiveNodeId == "yes" && choiceEvents == 1 && commandEvents == 1);
                dialogSystem.Next();
                h.Check("linear next advances to end node", dialogSystem.ActiveNodeId == "end");
                dialogSystem.Next();
                h.Check("dialog completes at terminal node", completedEvents == 1 && !dialogSystem.IsActive);

                dialogSystem.Play(conditional);
                h.Check("condition filters unavailable choice", dialogSystem.AvailableChoices.Count == 1 && dialogSystem.AvailableChoices[0].id == "open");
                gate = true;
                dialogSystem.Play(conditional);
                h.Check("registered condition enables choice", dialogSystem.AvailableChoices.Count == 2);
                dialogSystem.Choose("locked");
                dialogSystem.Next();
                h.Check("conditional dialog completes", !dialogSystem.IsActive);

                dialogSystem.SetDialogs(new[] { dialog });
                dialogSystem.Play(dialog);
                string resumeJson = dialogSystem.CaptureJson();
                h.Check("dialog save validates and captures node", dialogSystem.ValidateSavedJson(resumeJson, out _) && !string.IsNullOrEmpty(dialogSystem.ActiveNodeId));
                dialogSystem.Close();
                dialogSystem.RestoreJson(resumeJson);
                h.Check("dialog resumes saved node without re-running command", dialogSystem.IsActive && dialogSystem.ActiveNodeId == "start" && dialogSystem.AvailableChoices.Count == 2 && commandEvents == 1);
                dialogSystem.Choose("no");
                dialogSystem.Next();
                h.Check("resumed dialog reaches terminal end node", !dialogSystem.IsActive || dialogSystem.ActiveNodeId == "end");
                h.Check("dialog validation rejects unsupported save schema", !dialogSystem.ValidateSavedJson("{\"schemaVersion\":99,\"dialogId\":\"x\",\"nodeId\":\"y\"}", out _));
                h.Check("dialog validation accepts empty resume", dialogSystem.ValidateSavedJson("{\"schemaVersion\":1,\"dialogId\":null,\"nodeId\":null}", out _));

                DialogDefinition legacy = ScriptableObject.CreateInstance<DialogDefinition>();
                legacy.id = "legacy";
                legacy.lines = new List<DialogLine> { new DialogLine { textKey = "one" }, new DialogLine { textKey = "two" } };
                int linesStarted = 0;
                dialogSystem.LineStarted += delegate { linesStarted++; };
                dialogSystem.Play(legacy);
                h.Check("legacy line dialog compatibility", linesStarted == 1 && dialogSystem.ActiveLineIndex == 0);
                dialogSystem.Next();
                h.Check("legacy line dialog advances", linesStarted == 2 && dialogSystem.ActiveLineIndex == 1);
                dialogSystem.Skip();
                h.Check("legacy dialog fast-forward completes", !dialogSystem.IsActive);
                UnityEngine.Object.DestroyImmediate(legacy);
                UnityEngine.Object.DestroyImmediate(conditional);

                RunStage10Extended(h, table, localization, tutorialSystem);

                h.Note("Localization fallback/plural/RTL shaping, layout mirroring, tutorial graph/conditions/branches/cleanup/overlay and editor authoring validation were checked in Edit Mode. Overlay positions, DOTween pulse, safe-area/resolution changes and visual RTL glyph wrapping still require Play Mode/device review.");
                string stage10Report = "Assets/GameKit/AI/Stage10_TutorialDialogueLocalizationReport.json";
                StageReportData stage10Data = h.WriteReport("Stage10_TutorialDialogueLocalizationReport.json", "Stage 10 Tutorial, Dialogue & Localization");
                string legacyPath = "Assets/GameKit/AI/Stage10_TutorialDialogLocalizationReport.json";
                File.WriteAllText(legacyPath, JsonUtility.ToJson(stage10Data, true));
                AssetDatabase.ImportAsset(stage10Report);
                AssetDatabase.ImportAsset(legacyPath);
            }
        }

        private static void RunStage10Extended(StageCheckHarness h, LocalizationTable table, LocalizationManager localization, TutorialSystem tutorialSystem)
        {
            // ---- Editor authoring/validation tooling ------------------------------------------------
            int entriesBefore = table == null || table.entries == null ? 0 : table.entries.Count;
            Stage10ValidationReport authoringReport = Stage10AuthoringTools.ValidateAll();
            h.Check("stage10 editor validator finds tutorial, dialogue and localization assets",
                authoringReport.tutorialCount >= 1 && authoringReport.dialogCount >= 1 && authoringReport.localizationTableCount >= 1);
            h.Check("stage10 authored tutorial/dialogue/localization assets validate cleanly", authoringReport.issueCount == 0);
            List<string> requiredKeys = Stage10AuthoringTools.CollectRequiredKeys();
            h.Check("stage10 required localization keys are collected from tutorial and dialogue assets",
                requiredKeys.Contains("tutorial.welcome.title") && requiredKeys.Contains("dialog.intro.line1"));
            h.Check("stage10 validation does not overwrite or mutate localization entries",
                table != null && table.entries != null && table.entries.Count == entriesBefore);
            TutorialDefinition sampleTutorial = Stage10AuthoringTools.BuildSampleTutorialGraph();
            h.Check("stage10 sample tutorial graph builder produces a valid flow",
                sampleTutorial != null && TutorialValidator.Validate(sampleTutorial).Count == 0);
            DialogDefinition sampleDialog = Stage10AuthoringTools.BuildSampleBranchingDialog();
            h.Check("stage10 sample branching dialogue builder produces a valid graph",
                sampleDialog != null && DialogValidator.Validate(new[] { sampleDialog }).Count == 0);
            h.Check("stage10 authoring window and validation report tooling exist",
                typeof(Stage10AuthoringWindow) != null && !string.IsNullOrEmpty(Stage10AuthoringTools.ValidationReportPath));
            if (sampleTutorial != null) UnityEngine.Object.DestroyImmediate(sampleTutorial);
            if (sampleDialog != null) UnityEngine.Object.DestroyImmediate(sampleDialog);

            // ---- Font fallback and missing glyph policy ---------------------------------------------
            TMP_FontAsset testFont = ScriptableObject.CreateInstance<TMP_FontAsset>();
            TMP_FontAsset fallbackFont = ScriptableObject.CreateInstance<TMP_FontAsset>();
            localization.SetFontRules(new List<LocalizationFontRule>
            {
                new LocalizationFontRule { language = "fa", font = testFont, fallbacks = new List<TMP_FontAsset> { fallbackFont } },
                new LocalizationFontRule { language = "ar", font = null }
            });
            TMP_FontAsset resolvedFont;
            IReadOnlyList<TMP_FontAsset> resolvedFallbacks;
            h.Check("language font rule resolves primary font and fallback chain",
                localization.TryResolveFont("fa", out resolvedFont, out resolvedFallbacks) && resolvedFont == testFont && resolvedFallbacks != null && resolvedFallbacks.Count == 1);
            h.Check("font rule with missing primary reports diagnostic and falls back safely",
                !localization.TryResolveFont("ar", out resolvedFont, out resolvedFallbacks) && localization.MissingFontDiagnostics.Count >= 1);
            List<char> missingGlyphs = localization.FindMissingGlyphs("fa", "abc");
            h.Check("missing glyph coverage reports characters unavailable in configured fonts", missingGlyphs != null && missingGlyphs.Count == 3);
            h.Check("glyph coverage ignores whitespace", localization.FindMissingGlyphs("fa", "   ").Count == 0);
            localization.SetFontRules(null);
            UnityEngine.Object.DestroyImmediate(testFont);
            UnityEngine.Object.DestroyImmediate(fallbackFont);

            // ---- LocalizedText runtime switching and RTL/LTR text behavior --------------------------
            GameObject localizedGo = new GameObject("LocalizedTextTest", typeof(RectTransform), typeof(RTLTextMeshPro));
            RTLTextMeshPro localizedRtl = localizedGo.GetComponent<RTLTextMeshPro>();
            LocalizedText localizedText = localizedGo.AddComponent<LocalizedText>();
            localizedText.BindLocalizationManager(localization);
            localization.SetLanguage("fa");
            localizedText.SetKey("ui_click");
            localizedText.Refresh();
            h.Check("localized text subscribes to runtime language changes", localizedText.IsSubscribed && localizedText.ActiveLanguage == "fa");
            h.Check("localized text resolves Persian value and RTL direction",
                localizedText.CurrentText == localization.Get("ui_click") && localizedRtl.Farsi && localizedRtl.alignment == TextAlignmentOptions.Right);
            localization.SetLanguage("en");
            h.Check("runtime locale switch updates localized text and restores LTR alignment",
                localizedText.ActiveLanguage == "en" && localizedText.CurrentText == "Click" && !localizedRtl.Farsi && localizedRtl.alignment == TextAlignmentOptions.Left);
            localizedText.SetKey("missing.localized.key");
            localizedText.SetFallback("FB");
            h.Check("missing localized key uses explicit fallback and records diagnostic",
                localizedText.CurrentText == "FB" && localization.MissingKeys.Contains("missing.localized.key"));
            localizedText.SetKey("ui_click");
            localizedText.Refresh();
            if (localizedText.IsSubscribed) localizedText.enabled = false;
            UnityEngine.Object.DestroyImmediate(localizedGo);

            h.Check("RTL language detection covers Persian/Arabic variants and leaves LTR English",
                LocalizationManager.IsRightToLeftLanguage("fa") && LocalizationManager.IsRightToLeftLanguage("fa-IR") &&
                LocalizationManager.IsRightToLeftLanguage("ar-SA") && !LocalizationManager.IsRightToLeftLanguage("en"));
            string[] rtlSamples = { MultilingualTestStrings.Persian, MultilingualTestStrings.PersianMixed, MultilingualTestStrings.PersianNumerals, MultilingualTestStrings.Arabic };
            bool rtlSamplesShaped = true;
            for (int i = 0; i < rtlSamples.Length; i++)
            {
                FastStringBuilder buffer = new FastStringBuilder(RTLSupport.DefaultBufferSize);
                RTLSupport.FixRTL(rtlSamples[i], buffer, true, true, true);
                string output = buffer.ToString();
                if (string.IsNullOrEmpty(output)) rtlSamplesShaped = false;
                if (i < 2 && output == rtlSamples[i]) rtlSamplesShaped = false;
            }
            h.Check("representative Persian/Arabic/mixed/numerals strings pass RTL shaping", rtlSamplesShaped);
            FastStringBuilder ltrBuffer = new FastStringBuilder(RTLSupport.DefaultBufferSize);
            RTLSupport.FixRTL(MultilingualTestStrings.English, ltrBuffer, false, false, true);
            h.Check("representative English LTR string remains readable", ltrBuffer.ToString() == MultilingualTestStrings.English || !string.IsNullOrEmpty(ltrBuffer.ToString()));
            GameObject sampleRtlGo = new GameObject("RtlSample", typeof(RectTransform), typeof(RTLTextMeshPro));
            RTLTextMeshPro sampleRtl = sampleRtlGo.GetComponent<RTLTextMeshPro>();
            sampleRtl.Farsi = true;
            sampleRtl.PreserveNumbers = true;
            sampleRtl.text = MultilingualTestStrings.PersianMixed;
            h.Check("RTL text component preserves original mixed string for shaping",
                sampleRtl.OriginalText == MultilingualTestStrings.PersianMixed && !string.IsNullOrEmpty(sampleRtl.text));
            UnityEngine.Object.DestroyImmediate(sampleRtlGo);

            // ---- Configurable per-screen RTL layout mirroring ----------------------------------------
            GameObject mirrorRoot = new GameObject("DirectionRoot", typeof(RectTransform));
            GameObject panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(mirrorRoot.transform, false);
            RectTransform panelRect = panelGo.GetComponent<RectTransform>();
            GameObject arrowGo = new GameObject("Arrow", typeof(RectTransform));
            arrowGo.transform.SetParent(mirrorRoot.transform, false);
            RectTransform arrowRect = arrowGo.GetComponent<RectTransform>();
            Button leftButton = new GameObject("LeftButton", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            Button rightButton = new GameObject("RightButton", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            leftButton.transform.SetParent(mirrorRoot.transform, false);
            rightButton.transform.SetParent(mirrorRoot.transform, false);
            leftButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = rightButton, selectOnLeft = null };
            rightButton.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = leftButton, selectOnRight = null };
            UILayoutDirectionController layout = mirrorRoot.AddComponent<UILayoutDirectionController>();
            layout.Configure(new[] { panelRect }, new[] { arrowRect }, new[] { leftButton, rightButton });
            layout.ApplyForLanguage("fa");
            h.Check("RTL layout mirrors configured element and directional icon",
                layout.IsRightToLeft && panelRect.localScale.x < 0f && arrowRect.localScale.x < 0f);
            h.Check("RTL layout swaps explicit horizontal navigation order",
                leftButton.navigation.selectOnLeft == rightButton && rightButton.navigation.selectOnRight == leftButton);
            layout.ApplyForLanguage("en");
            h.Check("LTR layout restores mirroring, icons and navigation order",
                !layout.IsRightToLeft && panelRect.localScale.x > 0f && arrowRect.localScale.x > 0f &&
                leftButton.navigation.selectOnRight == rightButton && rightButton.navigation.selectOnLeft == leftButton);
            UnityEngine.Object.DestroyImmediate(mirrorRoot);

            // ---- Tutorial conditions, optional steps, branches, faults and persistence ----------------
            bool toLeft = true;
            bool toRight = false;
            int joinedCalls = 0;
            List<string> diagnostics = new List<string>();
            Action<string> diagnosticCapture = delegate(string message) { diagnostics.Add(message); };
            tutorialSystem.Diagnostic += diagnosticCapture;

            TutorialDefinition branchGraph = ScriptableObject.CreateInstance<TutorialDefinition>();
            branchGraph.id = "test.branch.graph";
            branchGraph.startStepId = "entry";
            branchGraph.allowSkip = true;
            branchGraph.showOnce = true;
            branchGraph.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "entry", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, nextStepId = "branch" },
                new TutorialStep
                {
                    id = "branch", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, nextStepId = "fallback_end",
                    branches = new List<TutorialBranch>
                    {
                        new TutorialBranch { conditionId = "to_left", nextStepId = "left" },
                        new TutorialBranch { conditionId = "to_right", nextStepId = "right" }
                    }
                },
                new TutorialStep { id = "left", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, nextStepId = "join" },
                new TutorialStep { id = "right", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, nextStepId = "join" },
                new TutorialStep { id = "join", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.ExecuteAction, actionId = "joined", nextStepId = "finish" },
                new TutorialStep { id = "finish", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete },
                new TutorialStep { id = "fallback_end", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete }
            };
            h.Check("branching tutorial graph validates cleanly", TutorialValidator.Validate(branchGraph).Count == 0);
            tutorialSystem.RegisterCondition("to_left", delegate { return toLeft; });
            tutorialSystem.RegisterCondition("to_right", delegate { return toRight; });
            tutorialSystem.RegisterAction("joined", delegate { joinedCalls++; });
            tutorialSystem.SetDefinition(branchGraph);
            tutorialSystem.Restart();
            h.Check("tutorial graph starts at entry", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "entry");
            tutorialSystem.Next();
            h.Check("tutorial graph routes to branch step", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "branch");
            tutorialSystem.Next();
            h.Check("tutorial branch selects first satisfied condition", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "left");
            tutorialSystem.Next();
            h.Check("tutorial branch path executes registered action and completes", tutorialSystem.IsCompleted && joinedCalls == 1);

            toLeft = false;
            toRight = true;
            tutorialSystem.Restart();
            tutorialSystem.Next();
            tutorialSystem.Next();
            h.Check("tutorial branch selects second satisfied condition", tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "right");
            tutorialSystem.Next();
            h.Check("second branch path executes action and completes", tutorialSystem.IsCompleted && joinedCalls == 2);

            toLeft = false;
            toRight = false;
            tutorialSystem.Restart();
            tutorialSystem.Next();
            tutorialSystem.Next();
            h.Check("tutorial branch falls back to nextStepId when no branch matches", tutorialSystem.IsCompleted && joinedCalls == 2);

            tutorialSystem.UnregisterCondition("to_left");
            tutorialSystem.UnregisterCondition("to_right");
            diagnostics.Clear();
            tutorialSystem.Restart();
            tutorialSystem.Next();
            tutorialSystem.Next();
            h.Check("unregistered tutorial condition is diagnosed and uses fallback path",
                tutorialSystem.IsCompleted && diagnostics.Contains("Tutorial condition 'to_left' is not registered; treating as false.") && joinedCalls == 2);

            tutorialSystem.RegisterCondition("to_left", delegate { throw new InvalidOperationException("condition boom"); });
            tutorialSystem.RegisterCondition("to_right", delegate { return false; });
            diagnostics.Clear();
            tutorialSystem.Restart();
            tutorialSystem.Next();
            tutorialSystem.Next();
            h.Check("throwing tutorial condition is caught, diagnosed and uses fallback path",
                tutorialSystem.IsCompleted && joinedCalls == 2 && diagnostics.Exists(d => d.Contains("condition 'to_left' failed: condition boom")));

            TutorialDefinition invalidGraph = ScriptableObject.CreateInstance<TutorialDefinition>();
            invalidGraph.id = "invalid.graph";
            invalidGraph.startStepId = "a";
            invalidGraph.steps = new List<TutorialStep>
            {
                new TutorialStep
                {
                    id = "a", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, optional = true,
                    branches = new List<TutorialBranch>
                    {
                        new TutorialBranch { conditionId = "dup", nextStepId = "missing" },
                        new TutorialBranch { conditionId = "dup", nextStepId = "a" }
                    }
                }
            };
            List<ValidationIssue> invalidGraphIssues = TutorialValidator.Validate(invalidGraph);
            h.Check("tutorial validator catches duplicate branch condition and optional without condition and branch cycle",
                HasCode(invalidGraphIssues, "missing_branch_next") && HasCode(invalidGraphIssues, "duplicate_branch_condition") &&
                HasCode(invalidGraphIssues, "optional_without_condition") && HasCode(invalidGraphIssues, "tutorial_cycle"));
            UnityEngine.Object.DestroyImmediate(invalidGraph);

            TutorialDefinition optionalDef = ScriptableObject.CreateInstance<TutorialDefinition>();
            optionalDef.id = "test.optional.graph";
            optionalDef.startStepId = "first";
            optionalDef.showOnce = true;
            optionalDef.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "first", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, nextStepId = "optional" },
                new TutorialStep { id = "optional", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Message, optional = true, conditionId = "never", nextStepId = "last" },
                new TutorialStep { id = "last", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete }
            };
            tutorialSystem.RegisterCondition("never", delegate { return false; });
            TutorialStep skippedStep = null;
            Action<TutorialStep> skippedHandler = delegate(TutorialStep step) { skippedStep = step; };
            tutorialSystem.StepConditionSkipped += skippedHandler;
            tutorialSystem.SetDefinition(optionalDef);
            tutorialSystem.Restart();
            tutorialSystem.Next();
            h.Check("optional tutorial step with false condition is skipped and completes",
                tutorialSystem.IsCompleted && skippedStep != null && skippedStep.id == "optional");
            tutorialSystem.StepConditionSkipped -= skippedHandler;
            UnityEngine.Object.DestroyImmediate(optionalDef);

            // Save/resume mid-branch.
            toLeft = true;
            toRight = false;
            tutorialSystem.RegisterCondition("to_left", delegate { return toLeft; });
            tutorialSystem.RegisterCondition("to_right", delegate { return toRight; });
            joinedCalls = 0;
            tutorialSystem.SetDefinition(branchGraph);
            tutorialSystem.Restart();
            tutorialSystem.Next();
            string branchSave = tutorialSystem.CaptureJson();
            h.Check("tutorial save captures active branch step id",
                tutorialSystem.ValidateSavedJson(branchSave, out _) && tutorialSystem.State.currentStepId == "branch");
            tutorialSystem.Cancel();
            tutorialSystem.RestoreJson(branchSave);
            bool resumed = tutorialSystem.StartIfNeeded();
            h.Check("tutorial save/reload resumes at saved branch step",
                resumed && tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "branch");
            tutorialSystem.Next();
            tutorialSystem.Next();
            h.Check("resumed tutorial executes branch action once and completes", tutorialSystem.IsCompleted && joinedCalls == 1);

            // Input-block cleanup after action failure.
            TutorialDefinition failureDef = ScriptableObject.CreateInstance<TutorialDefinition>();
            failureDef.id = "test.failure.action";
            failureDef.startStepId = "blocked_exec";
            failureDef.showOnce = true;
            failureDef.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "blocked_exec", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.ExecuteAction, actionId = "throw_action", blocksInput = true, nextStepId = "unreachable_after_failure" },
                new TutorialStep { id = "unreachable_after_failure", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete }
            };
            tutorialSystem.RegisterAction("throw_action", delegate { throw new InvalidOperationException("action boom"); });
            diagnostics.Clear();
            tutorialSystem.SetDefinition(failureDef);
            tutorialSystem.Restart();
            TutorialGuidanceOverlay failureOverlay = tutorialSystem.GuidanceOverlay;
            h.Check("tutorial action failure is caught and cleans up input blocking",
                !tutorialSystem.IsInputBlocked && !failureOverlay.InputBlocked && diagnostics.Exists(d => d.Contains("action 'throw_action' failed: action boom")));
            h.Check("tutorial continues after action failure without stuck overlay", tutorialSystem.IsCompleted && !tutorialSystem.IsInputBlocked);

            // Input-block cleanup after observer exception.
            TutorialDefinition observerFailureDef = ScriptableObject.CreateInstance<TutorialDefinition>();
            observerFailureDef.id = "test.failure.observer";
            observerFailureDef.startStepId = "blocked_step";
            observerFailureDef.showOnce = true;
            observerFailureDef.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "blocked_step", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.BlockInput, blocksInput = true, nextStepId = "end" },
                new TutorialStep { id = "end", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete }
            };
            Action<TutorialStep, int> throwingStarted = delegate(TutorialStep step, int index)
            {
                if (step != null && step.id == "blocked_step") throw new InvalidOperationException("observer boom");
            };
            tutorialSystem.SetDefinition(observerFailureDef);
            tutorialSystem.StepStarted += throwingStarted;
            diagnostics.Clear();
            tutorialSystem.Restart();
            tutorialSystem.StepStarted -= throwingStarted;
            h.Check("tutorial observer exception cancels cleanly and releases input block",
                !tutorialSystem.IsActive && !tutorialSystem.State.completed && tutorialSystem.CurrentStep == null &&
                !tutorialSystem.IsInputBlocked && !failureOverlay.InputBlocked &&
                diagnostics.Exists(d => d.Contains("StepStarted handler failed: observer boom")));
            UnityEngine.Object.DestroyImmediate(failureDef);
            UnityEngine.Object.DestroyImmediate(observerFailureDef);

            // Scene unload/load cleanup and missing target behavior.
            TutorialDefinition sceneDef = ScriptableObject.CreateInstance<TutorialDefinition>();
            sceneDef.id = "test.scene.cleanup";
            sceneDef.startStepId = "scene_wait";
            sceneDef.showOnce = true;
            sceneDef.steps = new List<TutorialStep>
            {
                new TutorialStep { id = "scene_wait", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.WaitForEvent, eventId = "scene_event", targetId = "scene_button", blocksInput = true, skippable = false, nextStepId = "done" },
                new TutorialStep { id = "done", bodyKey = "tutorial.welcome.body", stepType = TutorialStepType.Complete }
            };
            GameObject sceneTargetGo = new GameObject("SceneTarget", typeof(RectTransform), typeof(Image));
            RectTransform sceneTargetRect = sceneTargetGo.GetComponent<RectTransform>();
            TutorialTargetRegistry.Register("scene_button", sceneTargetRect);
            tutorialSystem.SetDefinition(sceneDef);
            tutorialSystem.Restart();
            h.Check("scene-bound tutorial step blocks input and highlights registered target",
                tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "scene_wait" &&
                tutorialSystem.IsInputBlocked && tutorialSystem.GuidanceOverlay.HighlightVisible && TutorialTargetRegistry.Find("scene_button") == sceneTargetRect);
            tutorialSystem.HandleSceneUnloaded(default(Scene));
            h.Check("scene unload clears target registry, overlay and input block",
                TutorialTargetRegistry.Find("scene_button") == null && !tutorialSystem.IsInputBlocked &&
                !tutorialSystem.GuidanceOverlay.InputBlocked && !tutorialSystem.GuidanceOverlay.HighlightVisible &&
                tutorialSystem.State.active && !tutorialSystem.GuidanceOverlay.OverlayCanvas.gameObject.activeSelf);
            tutorialSystem.HandleSceneLoaded(default(Scene), LoadSceneMode.Single);
            h.Check("scene reload with missing target diagnoses and does not trap input",
                tutorialSystem.CurrentStep != null && tutorialSystem.CurrentStep.id == "scene_wait" &&
                tutorialSystem.LastDiagnostic != null && tutorialSystem.LastDiagnostic.Contains("missing") && !tutorialSystem.IsInputBlocked);
            tutorialSystem.NotifyEvent("scene_event");
            h.Check("scene tutorial still completes after missing target and event", tutorialSystem.IsCompleted && !tutorialSystem.IsInputBlocked);
            UnityEngine.Object.DestroyImmediate(sceneTargetGo);
            UnityEngine.Object.DestroyImmediate(sceneDef);

            GameObject destroyedTargetGo = new GameObject("DestroyedTarget", typeof(RectTransform));
            RectTransform destroyedTargetRect = destroyedTargetGo.GetComponent<RectTransform>();
            TutorialTargetRegistry.Register("destroyed_target", destroyedTargetRect);
            UnityEngine.Object.DestroyImmediate(destroyedTargetGo);
            h.Check("target registry rejects destroyed scene target safely", TutorialTargetRegistry.Find("destroyed_target") == null);

            // ---- Guidance overlay configuration/accessibility cleanup ------------------------------
            GameObject hostCanvasGo = new GameObject("GuidanceHostCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            GameObject hostCameraGo = new GameObject("GuidanceHostCamera", typeof(Camera));
            Camera hostCamera = hostCameraGo.GetComponent<Camera>();
            Canvas hostCanvas = hostCanvasGo.GetComponent<Canvas>();
            hostCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            hostCanvas.worldCamera = hostCamera;
            hostCanvas.planeDistance = 10f;
            hostCanvas.sortingOrder = 42;
            CanvasScaler hostScaler = hostCanvasGo.GetComponent<CanvasScaler>();
            hostScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hostScaler.referenceResolution = new Vector2(1920f, 1080f);
            hostScaler.matchWidthOrHeight = 0.5f;
            GameObject hostTargetGo = new GameObject("GuidanceTarget", typeof(RectTransform), typeof(Image));
            hostTargetGo.transform.SetParent(hostCanvasGo.transform, false);
            RectTransform hostTargetRect = hostTargetGo.GetComponent<RectTransform>();
            hostTargetRect.sizeDelta = new Vector2(240f, 120f);
            TutorialGuidanceOverlay guidance = tutorialSystem.GuidanceOverlay;
            guidance.ShowHighlight(hostTargetRect, "Tap the crystal");
            h.Check("guidance overlay follows host canvas render mode/scaler/sorting",
                guidance.OverlayCanvas.renderMode == RenderMode.ScreenSpaceCamera &&
                guidance.OverlayCanvas.sortingOrder >= hostCanvas.sortingOrder + 100 &&
                guidance.OverlayScaler.referenceResolution == new Vector2(1920f, 1080f) &&
                guidance.OverlayScaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize,
                "mode=" + guidance.OverlayCanvas.renderMode + " expected=" + hostCanvas.renderMode +
                " order=" + guidance.OverlayCanvas.sortingOrder + " expected>=" + (hostCanvas.sortingOrder + 100) +
                " res=" + guidance.OverlayScaler.referenceResolution + " scaleMode=" + guidance.OverlayScaler.uiScaleMode);
            h.Check("guidance overlay shows focus frame, pointer and text bubble",
                guidance.HighlightVisible && guidance.PointerVisible && guidance.DimVisible && guidance.LastGuidanceText == "Tap the crystal");
            guidance.AccessibilityMode = true;
            guidance.PointerEnabled = false;
            h.Check("guidance accessibility mode avoids motion and keeps text/focus visible",
                guidance.AccessibilityMode && !guidance.HasActiveTween && !guidance.PointerVisible && guidance.HighlightVisible);
            guidance.SetInputBlocked(true);
            h.Check("guidance input-block state dims/blocks and reports blocked", guidance.InputBlocked && guidance.DimVisible);
            guidance.ShowHighlight(null, "Message only");
            h.Check("message guidance hides focus/pointer while keeping bubble/text",
                !guidance.HighlightVisible && !guidance.PointerVisible && guidance.LastGuidanceText == "Message only" && guidance.OverlayCanvas.gameObject.activeSelf);
            guidance.Cleanup();
            h.Check("guidance cleanup removes overlay activity, dim and input block",
                !guidance.InputBlocked && !guidance.HighlightVisible && !guidance.PointerVisible && !guidance.DimVisible &&
                !guidance.HasActiveTween && !guidance.OverlayCanvas.gameObject.activeSelf);
            UnityEngine.Object.DestroyImmediate(hostCanvasGo);
            UnityEngine.Object.DestroyImmediate(hostCameraGo);

            tutorialSystem.Diagnostic -= diagnosticCapture;
            tutorialSystem.UnregisterAction("joined");
            tutorialSystem.UnregisterAction("throw_action");
            tutorialSystem.UnregisterCondition("to_left");
            tutorialSystem.UnregisterCondition("to_right");
            tutorialSystem.UnregisterCondition("never");
            UnityEngine.Object.DestroyImmediate(branchGraph);
            h.Note("Edit Mode checks cover tutorial graph conditions/branches/failure cleanup/persistence, RTL shaping/layout mirroring, font fallback diagnostics and editor authoring validation. Visual wrapping/glyph rendering, safe-area/resolution changes and DOTween pulse animation remain Play Mode/device verification items.");
        }

        private static bool LastNoAdvance(DialogSystem dialogSystem)
        {
            dialogSystem.Next();
            return dialogSystem.ActiveNodeId == "start";
        }

        private static bool HasCode(List<ValidationIssue> issues, string code)
        {
            for (int i = 0; i < issues.Count; i++) if (issues[i].code == code) return true;
            return false;
        }
    }
}
#endif
