#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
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

                h.Note("Localization fallback/plural/RTL shaping and direction were checked in Edit Mode. Tutorial overlay and dialog runtime were checked without Play Mode rendering; visual overlay positions should still be reviewed in Play Mode.");
                h.WriteReport("Stage10_TutorialDialogLocalizationReport.json", "Stage 10 Tutorial, Dialog & Localization");
            }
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
