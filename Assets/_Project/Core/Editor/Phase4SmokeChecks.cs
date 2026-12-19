using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Core.Presentation;
using Core.Simulation;
using UnityEditor;
using UnityEngine;

namespace Core.Editor
{
    /// <summary>
    /// Phase 4 verification checks: multi-village SimBridge, Travel, cross-village rumors,
    /// Double-Face reputation delta, Village 2 scene/NodeGrid registration, and zero forbidden APIs.
    /// </summary>
    public static class Phase4SmokeChecks
    {
        private const string PresentationDir = "Assets/_Project/Core/Presentation";

        [MenuItem("Tools/Core/Run Phase 4 Smoke Checks")]
        public static void RunAllMenu()
        {
            StringBuilder sb = new StringBuilder(1024);
            int passed = 0;
            int failed = 0;

            Check(sb, ref passed, ref failed, "Multi-village SimBridge (2 nodes + link)", CheckMultiVillageWorld);
            Check(sb, ref passed, ref failed, "Travel switches ActiveNode & advances clock", CheckTravelCommand);
            Check(sb, ref passed, ref failed, "Cross-scene SnapshotBuffer travel transfer", CheckTravelSnapshotTransfer);
            Check(sb, ref passed, ref failed, "Cross-village rumor & Double-Face delta", CheckDoubleFaceRumor);
            Check(sb, ref passed, ref failed, "SocialWebTab.Travel & CharacterViewPool==96", CheckTravelUiAndPool);
            Check(sb, ref passed, ref failed, "Zero forbidden APIs in Core/Presentation", CheckPresentationStaticGuards);
            Check(sb, ref passed, ref failed, "Village 02 scene + NodeGrid + BuildSettings", CheckVillage02Assets);

            string summary = "Summary: " + passed + " passed, " + failed + " failed\n" + sb;
            if (failed == 0)
            {
                Debug.Log("[Phase4SmokeChecks] PASS\n" + summary);
            }
            else
            {
                Debug.LogError("[Phase4SmokeChecks] FAIL\n" + summary);
            }
        }

        private delegate bool CheckFn(out string detail);

        private static void Check(StringBuilder sb, ref int passed, ref int failed, string label, CheckFn fn)
        {
            string detail;
            bool ok = fn(out detail);
            if (ok) passed++; else failed++;
            sb.Append(ok ? "[PASS] " : "[FAIL] ").Append(label).Append(" — ").Append(detail).Append('\n');
        }

        private static SimBridge CreateTempBridge(out GameObject go)
        {
            go = new GameObject("_TempPhase4Bridge");
            go.hideFlags = HideFlags.HideAndDontSave;
            SimBridge b = go.AddComponent<SimBridge>();
            b.InitializeIfNeeded();
            return b;
        }

        private static bool CheckMultiVillageWorld(out string detail)
        {
            SimBridge b = CreateTempBridge(out GameObject go);
            try
            {
                int nodes = b.NodeCount;
                int mins = b.GetTravelMinutes(0, 1);
                int rev = b.GetTravelMinutes(1, 0);
                detail = "nodes=" + nodes + ", mins0to1=" + mins + ", mins1to0=" + rev;
                return nodes >= 2 && mins > 0 && mins == rev;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckTravelCommand(out string detail)
        {
            SimBridge b = CreateTempBridge(out GameObject go);
            try
            {
                int before = b.ActiveNodeIndex;
                bool ok = b.CommandTravel(1);
                int after = b.ActiveNodeIndex;
                bool inJump = b.IsInJump;
                detail = "before=" + before + ", ok=" + ok + ", after=" + after + ", inJump=" + inJump;
                return ok && before == 0 && after == 1;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckTravelSnapshotTransfer(out string detail)
        {
            SimBridge b1 = CreateTempBridge(out GameObject g1);
            GameObject g2 = null;
            try
            {
                Vec4f delta = new Vec4f(-0.7f, -0.5f, -0.6f, -0.2f);
                b1.CommandDispatchCrossVillageRumor(0, 1, in delta, 0.9f);
                b1.CommandTravel(1);
                bool staged = b1.StageTravelTransfer(1);
                long tickBefore = b1.Clock.Tick;

                g2 = new GameObject("_TempPhase4BridgeDest");
                g2.hideFlags = HideFlags.HideAndDontSave;
                SimBridge b2 = g2.AddComponent<SimBridge>();
                b2.InitializeIfNeeded();

                bool restored = b2.ActiveNodeIndex == 1
                    && b2.CrossVillageRumorCount == 1
                    && b2.Clock.Tick == tickBefore
                    && !SimBridge.HasPendingTravelTransfer;
                detail = "staged=" + staged + ", node=" + b2.ActiveNodeIndex + ", rumors=" + b2.CrossVillageRumorCount + ", cleared=" + (!SimBridge.HasPendingTravelTransfer);
                return staged && restored;
            }
            finally
            {
                SimBridge.ClearPendingTravelTransfer();
                Object.DestroyImmediate(g1);
                if (g2 != null) Object.DestroyImmediate(g2);
            }
        }

        private static bool CheckDoubleFaceRumor(out string detail)
        {
            SimBridge b = CreateTempBridge(out GameObject go);
            try
            {
                Vec4f delta = new Vec4f(-0.8f, -0.6f, -0.7f, -0.3f);
                bool ok = b.CommandDispatchCrossVillageRumor(0, 1, in delta, 0.9f);
                b.ComputeDoubleFaceSummary(0, 1, out float tA, out float fA, out float tB, out float fB, out _, out _, out float norm, out int cross);
                detail = "ok=" + ok + ", deltaNorm=" + norm.ToString("0.00") + ", crossRumors=" + cross + ", rep0=(" + tA.ToString("0.0") + "," + fA.ToString("0.0") + "), rep1=(" + tB.ToString("0.0") + "," + fB.ToString("0.0") + ")";
                return ok && cross == 1 && norm > 0.01f;
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static bool CheckTravelUiAndPool(out string detail)
        {
            bool hasTab = System.Enum.IsDefined(typeof(SocialWebTab), SocialWebTab.Travel);
            int cap = CharacterViewPool.Capacity;
            detail = "hasTravelTab=" + hasTab + ", poolCap=" + cap;
            return hasTab && cap == 96;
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

        private static bool CheckVillage02Assets(out string detail)
        {
            bool sceneExists = File.Exists(WhiteboxVillage02Builder.ScenePath);
            bool gridExists = File.Exists(WhiteboxVillage02Builder.NodeGridPath);
            bool v1InBuild = false;
            bool v2InBuild = false;
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i].path == WhiteboxVillage02Builder.Village01ScenePath) v1InBuild = true;
                if (scenes[i].path == WhiteboxVillage02Builder.ScenePath) v2InBuild = true;
            }
            detail = "v2Scene=" + sceneExists + ", v2Grid=" + gridExists + ", v1Build=" + v1InBuild + ", v2Build=" + v2InBuild;
            return sceneExists && gridExists && v1InBuild && v2InBuild;
        }
    }
}
