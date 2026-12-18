using System.IO;
using System.Text.RegularExpressions;
using Core.Data;
using Core.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Core.Editor
{
    /// <summary>
    /// Deterministic smoke validation suite for Phase 2 greybox invariants.
    /// Menu: Tools/Core/Run Phase 2 Smoke Checks
    /// </summary>
    public static class Phase2SmokeChecks
    {
        private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
        private const string CutoutShaderPath = "Assets/_Project/Core/Presentation/Shaders/GreyboxWallCutout.shader";
        private const string MaterialsDir = "Assets/_Project/Core/Presentation/Materials";
        private const string PresentationDir = "Assets/_Project/Core/Presentation";

        [MenuItem("Tools/Core/Run Phase 2 Smoke Checks")]
        public static void RunAllMenu()
        {
            string report;
            bool ok = RunAll(out report);
            if (ok)
            {
                Debug.Log("[Phase2SmokeChecks] PASS\n" + report);
            }
            else
            {
                Debug.LogError("[Phase2SmokeChecks] FAIL\n" + report);
            }
        }

        public static bool RunAll(out string report)
        {
            int passed = 0;
            int failed = 0;
            System.Text.StringBuilder sb = new System.Text.StringBuilder(1024);

            Check(sb, ref passed, ref failed, "InputActionMaps (3 new + 2 legacy)", CheckInputActionMaps);
            Check(sb, ref passed, ref failed, "CharacterViewPool.Capacity == 96", CheckPoolCapacity);
            Check(sb, ref passed, ref failed, "LanternNode LightShadows.None", CheckLanternShadows);
            Check(sb, ref passed, ref failed, "GreyboxWallCutout shader & UnityPerMaterial", CheckCutoutShader);
            Check(sb, ref passed, ref failed, "Zero m_InvalidKeywords on Phase 2 materials", CheckMaterialInvalidKeywords);
            Check(sb, ref passed, ref failed, "TacticalPlanner Green/Yellow/Red rules", CheckTacticalRules);
            Check(sb, ref passed, ref failed, "Armored takedown reject & 2-distract partner call", CheckGuardInvariants);
            Check(sb, ref passed, ref failed, "Zero forbidden APIs in Core/Presentation", CheckPresentationStaticGuards);

            sb.Insert(0, "Summary: " + passed + " passed, " + failed + " failed\n");
            report = sb.ToString();
            return failed == 0;
        }

        private delegate bool CheckFn(out string detail);

        private static void Check(System.Text.StringBuilder sb, ref int passed, ref int failed, string label, CheckFn fn)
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

        private static bool CheckInputActionMaps(out string detail)
        {
            InputActionAsset asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            if (asset == null)
            {
                detail = "Missing " + InputActionsPath;
                return false;
            }

            bool hasPlayer = asset.FindActionMap("Player", false) != null;
            bool hasUi = asset.FindActionMap("UI", false) != null;
            bool hasGp = asset.FindActionMap(InputRouter.GameplayMapName, false) != null;
            bool hasTp = asset.FindActionMap(InputRouter.TacticalMapName, false) != null;
            bool hasInv = asset.FindActionMap(InputRouter.UiMapName, false) != null;

            detail = "Player=" + hasPlayer + ", UI=" + hasUi + ", Gameplay_Direct=" + hasGp + ", Tactical_Planning=" + hasTp + ", UI_Investigation=" + hasInv;
            return hasPlayer && hasUi && hasGp && hasTp && hasInv;
        }

        private static bool CheckPoolCapacity(out string detail)
        {
            int cap = CharacterViewPool.Capacity;
            detail = "Capacity=" + cap;
            return cap == 96;
        }

        private static bool CheckLanternShadows(out string detail)
        {
            LanternNode[] lanterns = Object.FindObjectsByType<LanternNode>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int bad = 0;
            for (int i = 0; i < lanterns.Length; i++)
            {
                Light l = lanterns[i].PointLight != null ? lanterns[i].PointLight : lanterns[i].GetComponentInChildren<Light>(true);
                if (l != null && l.shadows != LightShadows.None)
                {
                    bad++;
                }
            }
            detail = "Lanterns=" + lanterns.Length + ", withShadows=" + bad;
            return bad == 0;
        }

        private static bool CheckCutoutShader(out string detail)
        {
            if (!File.Exists(CutoutShaderPath))
            {
                detail = "Missing " + CutoutShaderPath;
                return false;
            }
            string src = File.ReadAllText(CutoutShaderPath);
            bool hasCbuffer = src.Contains("CBUFFER_START(UnityPerMaterial)");
            bool hasPlayerPos = src.Contains("_CutoutPlayerPos");
            bool hasCamPos = src.Contains("_CutoutCamPos");
            Shader s = Shader.Find("Core/GreyboxWallCutout");
            bool shaderLoaded = s != null && !ShaderUtil.ShaderHasError(s);

            detail = "UnityPerMaterial=" + hasCbuffer + ", globals=" + (hasPlayerPos && hasCamPos) + ", loadedNoError=" + shaderLoaded;
            return hasCbuffer && hasPlayerPos && hasCamPos && shaderLoaded;
        }

        private static bool CheckMaterialInvalidKeywords(out string detail)
        {
            if (!Directory.Exists(MaterialsDir))
            {
                detail = "No materials directory yet";
                return true;
            }
            string[] matFiles = Directory.GetFiles(MaterialsDir, "*.mat", SearchOption.AllDirectories);
            int invalidHits = 0;
            for (int i = 0; i < matFiles.Length; i++)
            {
                string yaml = File.ReadAllText(matFiles[i]);
                if (yaml.Contains("m_InvalidKeywords:"))
                {
                    // Empty array in YAML is "m_InvalidKeywords: []"
                    if (!Regex.IsMatch(yaml, @"m_InvalidKeywords:\s*\[\s*\]"))
                    {
                        invalidHits++;
                    }
                }
            }
            detail = "Materials=" + matFiles.Length + ", invalidKeywordHits=" + invalidHits;
            return invalidHits == 0;
        }

        private static bool CheckTacticalRules(out string detail)
        {
            OrderLockReason reason;
            Vector3 a = Vector3.zero;
            Vector3 b = new Vector3(4f, 0f, 0f);

            OrderStatus green = TacticalPlanner.EvaluateOrderRules(a, b, UniversalActionId.SimpleTakedown, true, false, false, false, true, 1.0f, 1.0f, out reason);
            bool okGreen = green == OrderStatus.GreenGuaranteed && reason == OrderLockReason.None;

            OrderStatus yellow = TacticalPlanner.EvaluateOrderRules(a, b, UniversalActionId.SimpleTakedown, true, false, false, false, true, 1.25f, 1.0f, out reason);
            bool okYellow = yellow == OrderStatus.YellowModified && reason == OrderLockReason.None;

            OrderStatus redArmor = TacticalPlanner.EvaluateOrderRules(a, b, UniversalActionId.SimpleTakedown, true, true, false, false, true, 1.0f, 1.0f, out reason);
            bool okArmor = redArmor == OrderStatus.RedLocked && reason == OrderLockReason.ArmoredTarget;

            OrderStatus redKill = TacticalPlanner.EvaluateOrderRules(a, b, UniversalActionId.SimpleTakedown, true, false, false, true, true, 1.0f, 1.0f, out reason);
            bool okKill = redKill == OrderStatus.RedLocked && reason == OrderLockReason.KillLocked;

            OrderStatus redRange = TacticalPlanner.EvaluateOrderRules(a, new Vector3(50f, 0f, 0f), UniversalActionId.PebbleOrWhistle, false, false, false, false, true, 1.0f, 1.0f, out reason);
            bool okRange = redRange == OrderStatus.RedLocked && reason == OrderLockReason.OutOfRange;

            OrderStatus redPath = TacticalPlanner.EvaluateOrderRules(a, b, UniversalActionId.PebbleOrWhistle, false, false, false, false, false, 1.0f, 1.0f, out reason);
            bool okPath = redPath == OrderStatus.RedLocked && reason == OrderLockReason.NoPath;

            detail = "Green=" + okGreen + ", Yellow=" + okYellow + ", Armor=" + okArmor + ", KillLock=" + okKill + ", Range=" + okRange + ", NoPath=" + okPath;
            return okGreen && okYellow && okArmor && okKill && okRange && okPath;
        }

        private static bool CheckGuardInvariants(out string detail)
        {
            bool thresholdOk = GuardAwarenessController.PartnerCallThreshold == 2;
            bool callRadiusOk = GuardAwarenessController.PartnerCallRadius >= 18f;
            bool resetOk = GuardAwarenessController.DistractResetSeconds >= 90f;

            // Verify Armored takedown fails cleanly via temporary isolated GameObjects (cleaned up immediately).
            GameObject guardGo = new GameObject("__SmokeTempGuard");
            GameObject rigGo = new GameObject("__SmokeTempRig");
            rigGo.transform.SetParent(guardGo.transform, false);
            CharacterViewRig rig = rigGo.AddComponent<CharacterViewRig>();
            rig.IsArmored = true;
            rig.IsActive = true;
            GuardAwarenessController guard = guardGo.AddComponent<GuardAwarenessController>();
            guard.Rig = rig;
            guard.IsArmored = true;

            guard.OnFailedArmoredTakedown(Vector3.zero);
            bool alertOnFail = guard.State == GuardAlertState.ActiveAlert;

            Object.DestroyImmediate(guardGo);

            detail = "PartnerThreshold2=" + thresholdOk + ", CallRadius18=" + callRadiusOk + ", Reset90=" + resetOk + ", ArmoredFailAlert=" + alertOnFail;
            return thresholdOk && callRadiusOk && resetOk && alertOnFail;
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
            string firstHit = "";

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

            detail = "Files=" + csFiles.Length + ", forbiddenHits=" + hits + (hits > 0 ? " first=" + firstHit : "");
            return hits == 0;
        }
    }
}
