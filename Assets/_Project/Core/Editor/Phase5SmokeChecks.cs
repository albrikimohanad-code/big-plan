using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Core.Data;
using Core.Presentation;
using UnityEditor;
using UnityEngine;

namespace Core.Editor
{
    /// <summary>
    /// Phase 5 Batch 1 verification checks: Layer-2 specialist skills, GuardArchetypes,
    /// AlarmNode sabotage/ring, VisionConeSensor safe destroy, and zero forbidden APIs.
    /// </summary>
    public static class Phase5SmokeChecks
    {
        private const string PresentationDir = "Assets/_Project/Core/Presentation";

        [MenuItem("Tools/Core/Run Phase 5 Smoke Checks")]
        public static void RunAllMenu()
        {
            StringBuilder sb = new StringBuilder(1024);
            int passed = 0;
            int failed = 0;

            Check(sb, ref passed, ref failed, "Layer-2 SpecialistSkillCatalog (5 skills)", CheckSpecialistCatalog);
            Check(sb, ref passed, ref failed, "ArmorPiercingTakedown counters Armored guard", CheckArmorPiercing);
            Check(sb, ref passed, ref failed, "GuardArchetypes (Armored/Lookout/Officer)", CheckGuardArchetypes);
            Check(sb, ref passed, ref failed, "AlarmNode registry, sabotage & ring", CheckAlarmNode);
            Check(sb, ref passed, ref failed, "VisionConeSensor safe teardown guard", CheckVisionConeTeardown);
            Check(sb, ref passed, ref failed, "ActivityZone Work/Buy/Sell economy loop", CheckActivityZones);
            Check(sb, ref passed, ref failed, "InputSystem SkillSpecialist action bound", CheckSpecialistInputBound);
            Check(sb, ref passed, ref failed, "6-village non-linear graph & Dijkstra symmetry", CheckSixVillageGraph);
            Check(sb, ref passed, ref failed, "6-chapter catalog satisfies Rule of Three Clues", CheckSixChaptersRuleOfThree);
            Check(sb, ref passed, ref failed, "ChapterTracker clue unlock & progression", CheckChapterTracker);
            Check(sb, ref passed, ref failed, "Zero forbidden APIs in Core/Presentation", CheckPresentationStaticGuards);

            string summary = "Summary: " + passed + " passed, " + failed + " failed\n" + sb;
            if (failed == 0)
            {
                Debug.Log("[Phase5SmokeChecks] PASS\n" + summary);
            }
            else
            {
                Debug.LogError("[Phase5SmokeChecks] FAIL\n" + summary);
            }
        }

        private delegate bool CheckFn(out string detail);

        private static void Check(StringBuilder sb, ref int passed, ref int failed, string label, CheckFn fn)
        {
            bool ok = fn(out string detail);
            if (ok) passed++; else failed++;
            sb.Append(ok ? "[PASS] " : "[FAIL] ").Append(label).Append(" — ").Append(detail).Append('\n');
        }

        private static bool CheckSpecialistCatalog(out string detail)
        {
            bool ap = SpecialistSkillCatalog.GetDef(SpecialistSkillId.ArmorPiercingTakedown).BypassesArmor;
            bool rs = SpecialistSkillCatalog.GetDef(SpecialistSkillId.RangedShot).MaxRange >= 15f;
            bool st = SpecialistSkillCatalog.GetDef(SpecialistSkillId.SnareTrap).MaxRange > 0f;
            bool pp = SpecialistSkillCatalog.GetDef(SpecialistSkillId.Pickpocket).MaxRange >= 2f;
            bool db = SpecialistSkillCatalog.GetDef(SpecialistSkillId.DisguiseBluff).DurationSec >= 5f;
            bool mapped = SpecialistSkillCatalog.GetPrimarySkillForProfession(0) == SpecialistSkillId.ArmorPiercingTakedown
                && SpecialistSkillCatalog.GetPrimarySkillForProfession(1) == SpecialistSkillId.RangedShot;
            detail = "AP=" + ap + ", Ranged=" + rs + ", Trap=" + st + ", Pick=" + pp + ", Disguise=" + db + ", Mapped=" + mapped;
            return ap && rs && st && pp && db && mapped;
        }

        private static bool CheckArmorPiercing(out string detail)
        {
            GameObject sysGo = new GameObject("_TempP5Sys");
            GameObject guardGo = new GameObject("_TempP5Guard");
            sysGo.hideFlags = HideFlags.HideAndDontSave;
            guardGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                SoundField sf = sysGo.AddComponent<SoundField>();
                UniversalActionExecutor exec = sysGo.AddComponent<UniversalActionExecutor>();
                exec.Sound = sf;

                CharacterViewRig rig = guardGo.AddComponent<CharacterViewRig>();
                rig.IsActive = true;
                rig.IsArmored = true;
                rig.Role = CharacterRole.Guard;

                GuardAwarenessController g = guardGo.AddComponent<GuardAwarenessController>();
                g.Rig = rig;
                g.IsArmored = true;
                g.SetArchetype(GuardArchetype.Armored);
                sf.RegisterGuard(g);

                bool ok = exec.TryExecuteSpecialistSkill(null, SpecialistSkillId.ArmorPiercingTakedown, Vector3.zero, -1, out ActionFailureReason reason);
                bool down = rig.IsUnconscious;
                detail = "ok=" + ok + ", reason=" + reason + ", unconscious=" + down;
                return ok && down && reason == ActionFailureReason.None;
            }
            finally
            {
                Object.DestroyImmediate(guardGo);
                Object.DestroyImmediate(sysGo);
            }
        }

        private static bool CheckGuardArchetypes(out string detail)
        {
            GameObject go = new GameObject("_TempP5Arch");
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                VisionConeSensor sensor = go.AddComponent<VisionConeSensor>();
                GuardAwarenessController g = go.AddComponent<GuardAwarenessController>();
                g.Sensor = sensor;

                g.SetArchetype(GuardArchetype.Lookout);
                bool lookoutOk = sensor.FarRange >= 17.9f && g.EffectiveFarFillSeconds() <= 1.05f;

                g.SetArchetype(GuardArchetype.Officer);
                bool officerOk = g.EffectiveShoutRadius() >= 31.9f;

                g.SetArchetype(GuardArchetype.Armored);
                bool armoredOk = g.IsArmored;

                detail = "lookout=" + lookoutOk + ", officer=" + officerOk + ", armored=" + armoredOk;
                return lookoutOk && officerOk && armoredOk;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckAlarmNode(out string detail)
        {
            GameObject go = new GameObject("_TempP5Alarm");
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                AlarmNode alarm = go.AddComponent<AlarmNode>();
                StealthRegistry.RegisterAlarm(alarm);
                AlarmNode found = StealthRegistry.FindNearestAlarm(Vector3.zero, 10f, true);
                bool ringed = alarm.TryRing(null, 0);
                bool onCooldown = !alarm.IsUsable;
                alarm.Repair();
                bool sabotaged = alarm.TrySabotage();
                bool blockedAfterSabotage = !alarm.IsUsable;
                detail = "found=" + (found == alarm) + ", ringed=" + ringed + ", cooldown=" + onCooldown + ", sab=" + sabotaged + ", blocked=" + blockedAfterSabotage;
                return found == alarm && ringed && onCooldown && sabotaged && blockedAfterSabotage;
            }
            finally
            {
                AlarmNode a = go.GetComponent<AlarmNode>();
                if (a != null) StealthRegistry.UnregisterAlarm(a);
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckVisionConeTeardown(out string detail)
        {
            string src = File.ReadAllText("Assets/_Project/Core/Presentation/Stealth/VisionConeSensor.cs");
            bool clearsMesh = src.Contains("ConeMeshFilter.sharedMesh = null");
            detail = "clearsSharedMeshOnDestroy=" + clearsMesh;
            return clearsMesh;
        }

        private static bool CheckActivityZones(out string detail)
        {
            GameObject sysGo = new GameObject("_TempP5ActSys");
            GameObject zGo = new GameObject("_TempP5ActZone");
            sysGo.hideFlags = HideFlags.HideAndDontSave;
            zGo.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                UniversalActionExecutor exec = sysGo.AddComponent<UniversalActionExecutor>();
                ActivityZone z = zGo.AddComponent<ActivityZone>();
                z.Kind = ActivityKind.Work;
                z.CoinDelta = 15;
                int before = exec.PlayerCoins;
                bool worked = exec.TryExecuteActivityZone(null, z);

                z.Kind = ActivityKind.MarketBuy;
                z.CoinDelta = -10;
                z.SupplyDelta = 1;
                bool bought = exec.TryExecuteActivityZone(null, z);

                z.Kind = ActivityKind.MarketSell;
                z.CoinDelta = 14;
                bool sold = exec.TryExecuteActivityZone(null, z);

                detail = "before=" + before + ", after=" + exec.PlayerCoins + ", sup=" + exec.SupplyCount + ", work=" + worked + ", buy=" + bought + ", sell=" + sold;
                return worked && bought && sold && exec.PlayerCoins == (before + 15 - 10 + 14);
            }
            finally
            {
                Object.DestroyImmediate(zGo);
                Object.DestroyImmediate(sysGo);
            }
        }

        private static bool CheckSpecialistInputBound(out string detail)
        {
            string json = File.ReadAllText("Assets/InputSystem_Actions.inputactions");
            bool hasAction = json.Contains("\"name\": \"SkillSpecialist\"");
            bool hasKey4 = json.Contains("<Keyboard>/4");
            detail = "action=" + hasAction + ", key4=" + hasKey4;
            return hasAction && hasKey4;
        }

        private static bool CheckSixVillageGraph(out string detail)
        {
            GameObject go = new GameObject("_TempP5World6");
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                SimBridge b = go.AddComponent<SimBridge>();
                b.InitializeIfNeeded();
                int count = b.NodeCount;
                int m05 = b.GetTravelMinutes(0, 5);
                int m50 = b.GetTravelMinutes(5, 0);
                int m14 = b.GetTravelMinutes(1, 4);
                detail = "nodes=" + count + ", mins0to5=" + m05 + ", mins5to0=" + m50 + ", mins1to4=" + m14;
                return count == 6 && m05 > 0 && m05 == m50 && m14 > 0;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckSixChaptersRuleOfThree(out string detail)
        {
            int valid = 0;
            for (int i = 0; i < StoryChapterCatalog.ChapterCount; i++)
            {
                if (StoryChapterCatalog.GetChapter(i).KeystoneClue.SatisfiesRuleOfThree()) valid++;
            }
            detail = "chapters=" + StoryChapterCatalog.ChapterCount + ", ruleOfThreeValid=" + valid;
            return StoryChapterCatalog.ChapterCount == 6 && valid == 6;
        }

        private static bool CheckChapterTracker(out string detail)
        {
            GameObject go = new GameObject("_TempP5Chap");
            go.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                ChapterTracker t = go.AddComponent<ChapterTracker>();
                bool blocked = !t.TryAdvanceChapter();
                bool unlocked = t.UnlockClue(0, ClueAccessPath.AllyOrBlackMarket);
                bool advanced = t.TryAdvanceChapter();
                detail = "blockedEarly=" + blocked + ", unlocked=" + unlocked + ", advanced=" + advanced + ", chapter=" + t.CurrentChapter;
                return blocked && unlocked && advanced && t.CurrentChapter == 1 && t.UnlockedClueCount == 1;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckPresentationStaticGuards(out string detail)
        {
            Regex forbidden = new Regex(@"Time\.timeScale\s*=|FindAnyObjectByType|RaycastAll|new Material\b|MaterialPropertyBlock");
            string[] files = Directory.GetFiles(PresentationDir, "*.cs", SearchOption.AllDirectories);
            int hits = 0;
            string first = string.Empty;
            for (int i = 0; i < files.Length; i++)
            {
                string[] lines = File.ReadAllLines(files[i]);
                for (int l = 0; l < lines.Length; l++)
                {
                    string trimmed = lines[l].TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("///") || trimmed.StartsWith("*")) continue;
                    Match m = forbidden.Match(lines[l]);
                    if (m.Success)
                    {
                        hits++;
                        if (first.Length == 0) first = Path.GetFileName(files[i]) + ":" + (l + 1);
                    }
                }
            }
            detail = "Files=" + files.Length + ", forbiddenHits=" + hits + (hits > 0 ? " first=" + first : "");
            return hits == 0;
        }
    }
}
