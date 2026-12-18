using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Core.Presentation;
using UnityEditor;
using UnityEngine;

namespace Core.Editor
{
    /// <summary>
    /// Deterministic smoke validation suite for Phase 3 invariants.
    /// Menu: Tools/Core/Run Phase 3 Smoke Checks
    /// </summary>
    public static class Phase3SmokeChecks
    {
        private const string PresentationDir = "Assets/_Project/Core/Presentation";
        private const string PcRpAssetPath = "Assets/Settings/PC_RPAsset.asset";
        private const string MobileRpAssetPath = "Assets/Settings/Mobile_RPAsset.asset";
        private const string ProjectSettingsPath = "ProjectSettings/ProjectSettings.asset";
        private const string StubName = "InvestigationOverlayStub";

        [MenuItem("Tools/Core/Run Phase 3 Smoke Checks")]
        public static void RunAllMenu()
        {
            string report;
            bool ok = RunAll(out report);
            if (ok)
            {
                Debug.Log("[Phase3SmokeChecks] PASS\n" + report);
            }
            else
            {
                Debug.LogError("[Phase3SmokeChecks] FAIL\n" + report);
            }
        }

        public static bool RunAll(out string report)
        {
            int passed = 0;
            int failed = 0;
            StringBuilder sb = new StringBuilder(1024);

            Check(sb, ref passed, ref failed, "RPAsset SRP Batcher ON & Dynamic Batching OFF", CheckRenderPipelineBatching);
            Check(sb, ref passed, ref failed, "PlayerSettings Static Batching OFF & 0 BatchingStatic on dynamic rigs", CheckStaticBatchingOff);
            Check(sb, ref passed, ref failed, "SocialWebPools fixed capacities (65/128/16/16/16)", CheckSocialWebPoolCapacities);
            Check(sb, ref passed, ref failed, "CharacterViewPool.Capacity == 96", CheckCharacterPoolCapacity);
            Check(sb, ref passed, ref failed, "Zero forbidden APIs in Core/Presentation", CheckPresentationStaticGuards);
            Check(sb, ref passed, ref failed, "Zero active references to InvestigationOverlayStub", CheckNoStubReferences);
            Check(sb, ref passed, ref failed, "Phase 3 scene objects (if Whitebox loaded)", CheckActiveScenePhase3Wiring);

            sb.Insert(0, "Summary: " + passed + " passed, " + failed + " failed\n");
            report = sb.ToString();
            return failed == 0;
        }

        private delegate bool CheckFn(out string detail);

        private static void Check(StringBuilder sb, ref int passed, ref int failed, string label, CheckFn fn)
        {
            string detail;
            bool ok = fn(out detail);
            if (ok)
            {
                passed++;
                sb.Append("[PASS] ").Append(label);
            }
            else
            {
                failed++;
                sb.Append("[FAIL] ").Append(label);
            }

            if (!string.IsNullOrEmpty(detail))
            {
                sb.Append(" — ").Append(detail);
            }
            sb.Append('\n');
        }

        private static bool CheckRenderPipelineBatching(out string detail)
        {
            bool pcOk = CheckRpAsset(PcRpAssetPath, out string pcInfo);
            bool mobOk = CheckRpAsset(MobileRpAssetPath, out string mobInfo);
            detail = "PC(" + pcInfo + "), Mobile(" + mobInfo + ")";
            return pcOk && mobOk;
        }

        private static bool CheckRpAsset(string path, out string info)
        {
            if (!File.Exists(path))
            {
                info = "missing";
                return false;
            }
            string yaml = File.ReadAllText(path);
            bool srpOn = Regex.IsMatch(yaml, @"m_UseSRPBatcher:\s*1\b");
            bool dynOff = Regex.IsMatch(yaml, @"m_SupportsDynamicBatching:\s*0\b");
            info = "SRP=" + (srpOn ? "1" : "0") + ", Dyn=" + (dynOff ? "0" : "1");
            return srpOn && dynOff;
        }

        private static bool CheckStaticBatchingOff(out string detail)
        {
            int staticEnabledTargets = 0;
            if (File.Exists(ProjectSettingsPath))
            {
                string yaml = File.ReadAllText(ProjectSettingsPath);
                MatchCollection matches = Regex.Matches(yaml, @"m_StaticBatching:\s*1\b");
                staticEnabledTargets = matches.Count;
            }

            int badSceneObjects = 0;
            CharacterViewRig[] rigs = Object.FindObjectsByType<CharacterViewRig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < rigs.Length; i++)
            {
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(rigs[i].gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) badSceneObjects++;
            }

            SecuritySlotMarker[] slots = Object.FindObjectsByType<SecuritySlotMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < slots.Length; i++)
            {
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(slots[i].gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) != 0) badSceneObjects++;
            }

            detail = "ProjectSettingsStaticTargets=" + staticEnabledTargets + ", BatchingStaticRigsAndSlots=" + badSceneObjects;
            return staticEnabledTargets == 0 && badSceneObjects == 0;
        }

        private static bool CheckSocialWebPoolCapacities(out string detail)
        {
            bool ok = SocialWebPools.MaxNodeCards == 65
                && SocialWebPools.MaxEdgeLines == 128
                && SocialWebPools.MaxClueRows == 16
                && SocialWebPools.MaxRumorRows == 16
                && SocialWebPools.MaxBlockedGoalRows == 16;
            detail = "Nodes=" + SocialWebPools.MaxNodeCards
                + ", Edges=" + SocialWebPools.MaxEdgeLines
                + ", Clues=" + SocialWebPools.MaxClueRows
                + ", Rumors=" + SocialWebPools.MaxRumorRows
                + ", Goals=" + SocialWebPools.MaxBlockedGoalRows;
            return ok;
        }

        private static bool CheckCharacterPoolCapacity(out string detail)
        {
            int cap = CharacterViewPool.Capacity;
            detail = "Capacity=" + cap;
            return cap == 96;
        }

        private static bool CheckPresentationStaticGuards(out string detail)
        {
            if (!Directory.Exists(PresentationDir))
            {
                detail = "Missing " + PresentationDir;
                return false;
            }

            Regex forbidden = new Regex(@"Time\.timeScale\s*=|FindAnyObjectByType|RaycastAll|new Material\b|MaterialPropertyBlock");
            string[] csFiles = Directory.GetFiles(PresentationDir, "*.cs", SearchOption.AllDirectories);
            int hits = 0;
            string firstHit = string.Empty;

            for (int i = 0; i < csFiles.Length; i++)
            {
                string[] lines = File.ReadAllLines(csFiles[i]);
                for (int l = 0; l < lines.Length; l++)
                {
                    string trimmed = lines[l].TrimStart();
                    if (trimmed.StartsWith("//") || trimmed.StartsWith("///") || trimmed.StartsWith("*")) continue;
                    Match m = forbidden.Match(lines[l]);
                    if (m.Success)
                    {
                        hits++;
                        if (firstHit.Length == 0)
                        {
                            firstHit = Path.GetFileName(csFiles[i]) + ":" + (l + 1) + " (" + m.Value + ")";
                        }
                    }
                }
            }

            detail = "Files=" + csFiles.Length + ", forbiddenHits=" + hits + (hits > 0 ? " first=" + firstHit : string.Empty);
            return hits == 0;
        }

        private static bool CheckNoStubReferences(out string detail)
        {
            string[] dirs = new string[]
            {
                "Assets/_Project/Core/Presentation",
                "Assets/_Project/Core/Editor",
                "Assets/_Project/Core/Data",
                "Assets/_Project/Core/Simulation"
            };

            int hits = 0;
            string firstHit = string.Empty;
            for (int d = 0; d < dirs.Length; d++)
            {
                if (!Directory.Exists(dirs[d])) continue;
                string[] files = Directory.GetFiles(dirs[d], "*.cs", SearchOption.AllDirectories);
                for (int i = 0; i < files.Length; i++)
                {
                    string fileName = Path.GetFileName(files[i]);
                    if (fileName == "Phase3SmokeChecks.cs") continue;
                    string src = File.ReadAllText(files[i]);
                    if (src.Contains(StubName))
                    {
                        hits++;
                        if (firstHit.Length == 0) firstHit = fileName;
                    }
                }
            }

            detail = "hits=" + hits + (hits > 0 ? " first=" + firstHit : string.Empty);
            return hits == 0;
        }

        private static bool CheckActiveScenePhase3Wiring(out string detail)
        {
            VillageLiveSyncController sync = Object.FindFirstObjectByType<VillageLiveSyncController>();
            RecoveryAnchor[] anchors = Object.FindObjectsByType<RecoveryAnchor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            SecuritySlotMarker[] slots = Object.FindObjectsByType<SecuritySlotMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            SocialWebController web = Object.FindFirstObjectByType<SocialWebController>();
            SaveLoadController save = Object.FindFirstObjectByType<SaveLoadController>();

            if (sync == null && anchors.Length == 0 && slots.Length == 0)
            {
                detail = "Whitebox_Village01 not currently open (skipped live count check)";
                return true;
            }

            bool residentOk = sync != null && sync.ClampedTargetCount >= 40 && sync.ClampedTargetCount <= 65;
            bool anchorsOk = anchors.Length >= 4;
            bool slotsOk = slots.Length >= 6;
            detail = "targetResidents=" + (sync != null ? sync.ClampedTargetCount : 0)
                + ", synced=" + (sync != null ? sync.SyncedCount : 0)
                + ", anchors=" + anchors.Length
                + ", securitySlots=" + slots.Length
                + ", socialWeb=" + (web != null)
                + ", saveLoad=" + (save != null);
            return residentOk && anchorsOk && slotsOk && web != null && save != null;
        }
    }
}
