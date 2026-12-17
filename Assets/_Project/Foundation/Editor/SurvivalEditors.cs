using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace WorldFoundation.Editor
{
    [CustomEditor(typeof(ClothingProfile))]
    public sealed class ClothingProfileEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var p=(ClothingProfile)target;
            EditorGUILayout.LabelField("Clothing & Garment Definition",EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ItemName"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("Description"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("ClothingTint"));

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Thermal & Moisture Protection",EditorStyles.boldLabel);
            var ins=serializedObject.FindProperty("Insulation");
            ins.doubleValue=EditorGUILayout.Slider(new GUIContent("Thermal Insulation","Multiplier against cold weather [0.0 - 2.0]"),(float)ins.doubleValue,0f,2f);
            var wp=serializedObject.FindProperty("Waterproofing");
            wp.doubleValue=EditorGUILayout.Slider(new GUIContent("Waterproofing","Resistance to wetness and rain [0.0 - 1.0]"),(float)wp.doubleValue,0f,1f);

            serializedObject.ApplyModifiedProperties();
            string err=p.Validate();
            EditorGUILayout.HelpBox(err??"Clothing profile is valid and can be assigned to any survivor profile.",err==null?MessageType.Info:MessageType.Error);
        }
    }

    [CustomEditor(typeof(SurvivorProfile))]
    public sealed class SurvivorProfileEditor:UnityEditor.Editor
    {
        SerializedProperty traitsProp,colourProp,clothingProp;
        SerializedProperty idProp,nameProp,healthProp,metaProp,coldProp,heatProp,insProp,wpProp;
        SerializedProperty prudProp,frugProp,endurProp,speedProp;
        SerializedProperty socProp,coopProp,genProp,secProp,envyProp,gossipProp;
        SerializedProperty initFoodProp,initWaterProp,foodCapProp,waterCapProp;
        SerializedProperty isGuardProp,shelterProp,storageProp;
        SerializedProperty initialCoinsProp,coldInsProp,heatShadeProp;

        void OnEnable()
        {
            traitsProp=serializedObject.FindProperty("Traits");
            colourProp=serializedObject.FindProperty("Colour");
            clothingProp=serializedObject.FindProperty("EquippedClothing");

            if(traitsProp!=null)
            {
                idProp=traitsProp.FindPropertyRelative("Id");
                nameProp=traitsProp.FindPropertyRelative("DisplayName");
                healthProp=traitsProp.FindPropertyRelative("MaxHealth");
                metaProp=traitsProp.FindPropertyRelative("Metabolism");
                coldProp=traitsProp.FindPropertyRelative("ColdTolerance");
                heatProp=traitsProp.FindPropertyRelative("HeatTolerance");
                insProp=traitsProp.FindPropertyRelative("Insulation");
                wpProp=traitsProp.FindPropertyRelative("Waterproofing");

                prudProp=traitsProp.FindPropertyRelative("Prudence");
                frugProp=traitsProp.FindPropertyRelative("Frugality");
                endurProp=traitsProp.FindPropertyRelative("Endurance");
                speedProp=traitsProp.FindPropertyRelative("WalkingMetresPerSecond");

                socProp=traitsProp.FindPropertyRelative("Sociability");
                coopProp=traitsProp.FindPropertyRelative("Cooperation");
                genProp=traitsProp.FindPropertyRelative("Generosity");
                secProp=traitsProp.FindPropertyRelative("Secrecy");
                envyProp=traitsProp.FindPropertyRelative("Envy");
                gossipProp=traitsProp.FindPropertyRelative("Gossip");

                initFoodProp=traitsProp.FindPropertyRelative("InitialFood");
                initWaterProp=traitsProp.FindPropertyRelative("InitialWater");
                foodCapProp=traitsProp.FindPropertyRelative("FoodCarryCapacity");
                waterCapProp=traitsProp.FindPropertyRelative("WaterCarryCapacity");

                isGuardProp=traitsProp.FindPropertyRelative("IsNightGuard");
                shelterProp=traitsProp.FindPropertyRelative("AssignedShelter");
                storageProp=traitsProp.FindPropertyRelative("StorageCapacity");
                initialCoinsProp=traitsProp.FindPropertyRelative("InitialCoins");
                coldInsProp=traitsProp.FindPropertyRelative("ShelterColdInsulation");
                heatShadeProp=traitsProp.FindPropertyRelative("ShelterHeatShade");
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var p=(SurvivorProfile)target;

            // 1. Identity & Visuals
            EditorGUILayout.LabelField("Identity & Aesthetics",EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(idProp,new GUIContent("Profile ID","Unique cohort identifier (e.g. cohort_01)"));
            EditorGUILayout.PropertyField(nameProp,new GUIContent("Display Name","In-game character name"));
            EditorGUILayout.PropertyField(colourProp,new GUIContent("Accent Color","Primary identity color for overhead billboard and map icons"));

            EditorGUILayout.Space();

            // 2. Equipped Clothing & Outfits
            EditorGUILayout.LabelField("Equipped Clothing & Outfits",EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(clothingProp,new GUIContent("Equipped Clothing","Decoupled clothing profile supplying thermal insulation and waterproofing"));
            if(EditorGUI.EndChangeCheck())
            {
                serializedObject.ApplyModifiedProperties();
                p.SyncClothing();
                serializedObject.Update();
            }

            var clothing=clothingProp.objectReferenceValue as ClothingProfile;
            if(clothing!=null)
            {
                EditorGUILayout.HelpBox($"Outfit: {clothing.ItemName}\n{clothing.Description}\nThermal Insulation: {clothing.Insulation:F2}x  |  Waterproofing: {clothing.Waterproofing:P0}",MessageType.None);
                GUI.enabled=false;
                EditorGUILayout.Slider("Effective Insulation",(float)insProp.doubleValue,0f,2f);
                EditorGUILayout.Slider("Effective Waterproofing",(float)wpProp.doubleValue,0f,1f);
                GUI.enabled=true;
            }
            else
            {
                EditorGUILayout.HelpBox("No clothing equipped. Manual biological insulation and waterproofing are active.",MessageType.Warning);
                insProp.doubleValue=EditorGUILayout.Slider("Manual Insulation",(float)insProp.doubleValue,0f,2f);
                wpProp.doubleValue=EditorGUILayout.Slider("Manual Waterproofing",(float)wpProp.doubleValue,0f,1f);
            }

            EditorGUILayout.Space();

            // 3. Physical & Thermal Biology
            EditorGUILayout.LabelField("Physical & Thermal Biology",EditorStyles.boldLabel);
            healthProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Max Health","Peak physiological hit points [1 - 300]"),(float)healthProp.doubleValue,1f,300f);
            metaProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Metabolism","Rate of calorie and water consumption [0.2 - 3.0]"),(float)metaProp.doubleValue,0.2f,3f);
            coldProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Cold Tolerance","Baseline resistance to freezing damage [0 - 100]"),(float)coldProp.doubleValue,0f,100f);
            heatProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Heat Tolerance","Baseline resistance to heat stroke and thermal stress [0 - 100]"),(float)heatProp.doubleValue,0f,100f);
            speedProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Walking Speed (m/s)","Base walking speed across village terrain [0.1 - 5.0]"),(float)speedProp.doubleValue,0.1f,5f);

            EditorGUILayout.Space();

            // 4. Psychological Persona & Traits
            EditorGUILayout.LabelField("Psychological Persona & Traits",EditorStyles.boldLabel);
            prudProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Prudence","Risk aversion and threshold for seeking shelter/rest"),(float)prudProp.doubleValue,0f,100f);
            frugProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Frugality","Propensity to ration supplies and loot fallen corpses"),(float)frugProp.doubleValue,0f,100f);
            endurProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Endurance","Stamina and resistance to movement exhaustion"),(float)endurProp.doubleValue,0f,100f);
            socProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Sociability","Desire to initiate conversations and seek companions"),(float)socProp.doubleValue,0f,100f);
            coopProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Cooperation","Willingness to form search pacts and perform honorable burials"),(float)coopProp.doubleValue,0f,100f);
            genProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Generosity","Willingness to share discoveries and donate emergency supplies"),(float)genProp.doubleValue,0f,100f);
            secProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Secrecy","Tendency to withhold private discoveries from neighbors"),(float)secProp.doubleValue,0f,100f);
            envyProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Envy","Bitterness toward healthy neighbors with hoarded supplies"),(float)envyProp.doubleValue,0f,100f);
            gossipProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Gossip","Propensity to pass rumours and suspicion to others"),(float)gossipProp.doubleValue,0f,100f);

            EditorGUILayout.Space();

            // 5. Carrying Capacities, Starting Supplies & Coins
            EditorGUILayout.LabelField("Carrying Capacities, Supplies & Coins",EditorStyles.boldLabel);
            foodCapProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Food Capacity","Max food units carried in pack [0 - 100]"),(float)foodCapProp.doubleValue,0f,100f);
            waterCapProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Water Capacity","Max water liters carried in pack [0 - 100]"),(float)waterCapProp.doubleValue,0f,100f);
            initFoodProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Initial Food","Starting food rations at simulation launch"),(float)initFoodProp.doubleValue,0f,(float)foodCapProp.doubleValue);
            initWaterProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Initial Water","Starting water canteen level at simulation launch"),(float)initWaterProp.doubleValue,0f,(float)waterCapProp.doubleValue);
            if(initialCoinsProp!=null)initialCoinsProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Initial Coins","Starting metallic coin purse [0 - 100]"),(float)initialCoinsProp.doubleValue,0f,100f);

            EditorGUILayout.Space();

            // 6. Circadian Routine, Role & Dwelling
            EditorGUILayout.LabelField("Circadian Routine, Role & Dwelling",EditorStyles.boldLabel);
            if(isGuardProp!=null)isGuardProp.boolValue=EditorGUILayout.Toggle(new GUIContent("Night Guard (Sentinel)","Exempt from night sleep; stays awake to patrol borders and resource sites"),isGuardProp.boolValue);
            if(shelterProp!=null)EditorGUILayout.PropertyField(shelterProp,new GUIContent("Assigned Shelter","Dwelling tier: House (+1.0 ins, private storage), Camp (+0.4 ins, shared tent), or Rough Ground (homeless, weather penalty)"));
            if(storageProp!=null)storageProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Storage Capacity","Private cupboard storage capacity in home dwelling [0 - 100]"),(float)storageProp.doubleValue,0f,100f);
            if(coldInsProp!=null)coldInsProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Shelter Cold Insulation","Multiplier against freezing blizzards when resting inside dwelling [0.5 - 2.5]"),(float)coldInsProp.doubleValue,0.5f,2.5f);
            if(heatShadeProp!=null)heatShadeProp.doubleValue=EditorGUILayout.Slider(new GUIContent("Shelter Heat Shade","Thermal shade buffer against scorching heatwaves [0.2 - 1.0]"),(float)heatShadeProp.doubleValue,0.2f,1.0f);

            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            string error=p.Traits.Validate();
            EditorGUILayout.HelpBox(error??"Shared traits valid: modifying this asset configures the matching character across all villages on the next run.",error==null?MessageType.Info:MessageType.Error);
        }
    }

    [CustomEditor(typeof(BuildingAuthoring))]
    public sealed class BuildingAuthoringEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var b=(BuildingAuthoring)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Designer Reference Summary",EditorStyles.boldLabel);
            switch(b.Kind)
            {
                case BuildingKind.House:
                    EditorGUILayout.HelpBox("House (Private Dwelling):\n- High cold insulation (1.2 - 2.0x) protects completely from freezing blizzards.\n- Heat shade (0.8 - 1.0x) prevents daytime heat stroke.\n- Private storage cupboard holds emergency water and food.\n- Creates strong causal Stay Appeal (+120), anchoring the homeowner.",MessageType.Info);
                    break;
                case BuildingKind.Camp:
                    EditorGUILayout.HelpBox("Camp (Shared Tent):\n- Moderate insulation (0.5x) and partial weather exposure.\n- Holds modest emergency rations (+4 units).\n- Communal campfire boosts morale.",MessageType.Info);
                    break;
                case BuildingKind.RoughGround:
                    EditorGUILayout.HelpBox("Rough Ground (Homeless Sleeping Out):\n- ZERO insulation and 100% weather exposure.\n- In extreme heat (>34°C) or freezing snow (<4°C), homeless survivors suffer severe push factors (+70) and migrate down roads to find shelter.",MessageType.Warning);
                    break;
                case BuildingKind.CommunalWarehouse:
                    EditorGUILayout.HelpBox("Communal Warehouse (Public Granary):\n- Civic granary and water cistern storing hundreds of units.\n- Can be managed by an appointed warehouse keeper or raided during revolt.",MessageType.Info);
                    break;
                case BuildingKind.MarketBazaar:
                    EditorGUILayout.HelpBox("Market Bazaar (Central Trading Plaza):\n- Trading plaza where buyers spend Metallic Coins to purchase food/water from sellers with surplus.\n- Dynamic scarcity pricing automatically scales with village stock.",MessageType.Info);
                    break;
            }
        }
    }

    [CustomEditor(typeof(RegionalEconomyAuthoring))]
    public sealed class RegionalEconomyAuthoringEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var eco=(RegionalEconomyAuthoring)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Economic Specialization",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox($"Village ID: {eco.VillageId} ({eco.RegionName})\nExport: {eco.PrimaryExport}  |  Import Deficit: {eco.PrimaryDeficit}\nWater Abundance: {eco.WaterAbundance:F1}x  |  Food Abundance: {eco.FoodAbundance:F1}x  |  Coin Abundance: {eco.CoinAbundance:F1}x\nBase Prices: Food = {eco.BaseFoodPriceCoins:F1} Coins, Water = {eco.BaseWaterPriceCoins:F1} Coins",MessageType.Info);
        }
    }
    [CustomEditor(typeof(SurvivorView))]
    public sealed class SurvivorViewEditor:UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();var view=(SurvivorView)target;
            if(view.Profile!=null&&GUILayout.Button("Edit shared character profile"))Selection.activeObject=view.Profile;
            EditorGUILayout.HelpBox("Move Home and ResourceSiteAuthoring objects, then use World Foundation > Bake Navigation and Placements. WaterAccess/FoodAccess are used only when discovery is disabled.",MessageType.Info);
            var s=view.State;if(s==null)return;
            var runner=UnityEngine.Object.FindAnyObjectByType<WorldFoundationRunner>();var social=runner?.Survival?.SocialState(s.VillageId);int index=runner?.Survival?.ResidentIndex(s.VillageId, s.ProfileId)??-1;
            if(social!=null&&index>=0&&index<social.Agents.Length){var a=social.Agents[index];EditorGUILayout.LabelField("Navigation",s.NavigationStatus.ToString());
                EditorGUILayout.LabelField("Search pact",a.PactPartner<0?"None":runner.Survival.Profiles[a.PactPartner].DisplayName);
                EditorGUILayout.LabelField("Individual resource knowledge",EditorStyles.boldLabel);
                for(int r=0;r<a.Knowledge.Length;r++){var k=a.Knowledge[r];if(k.Evidence==EvidenceKind.Unknown)continue;var site=runner.Survival.ResourceDefinition(s.VillageId,r);EditorGUILayout.LabelField(site.Id,$"{k.Evidence} {k.Confidence:0}% / source {k.Source} / hops {k.Hops}");}
                EditorGUILayout.LabelField("Relationships",EditorStyles.boldLabel);
                for(int q=0;q<a.Relations.Length;q++)if(q!=index){var rel=a.Relations[q];if(!rel.Seen&&rel.Suspicion==0)continue;EditorGUILayout.LabelField(runner.Survival.Profiles[q].DisplayName,$"Trust {rel.Trust:0} | resentment {rel.Resentment:0} | suspicion {rel.Suspicion:0}");}
            }
            EditorGUILayout.LabelField("State",s.Action.ToString());EditorGUILayout.LabelField("Health / body temperature",$"{s.Health:F2} / {s.BodyTemperature:F2} C");
            EditorGUILayout.LabelField("Hunger / thirst / fatigue",$"{s.Hunger:F1} / {s.Thirst:F1} / {s.Fatigue:F1}");EditorGUILayout.LabelField("Carried food / water",$"{s.Food:F2} / {s.Water:F2}");
            EditorGUILayout.LabelField("Damage: cold / heat",$"{s.ColdDamage:F2} / {s.HeatDamage:F2}");EditorGUILayout.LabelField("Damage: thirst / hunger",$"{s.ThirstDamage:F2} / {s.HungerDamage:F2}");if(!s.Alive)EditorGUILayout.LabelField("Death",$"{s.DeathCause} @ {s.DeathMinute:F3} world minutes");
        }
        public override bool RequiresConstantRepaint()=>EditorApplication.isPlaying;
    }

    [CustomEditor(typeof(FactionTerritoryAuthoring))]
    public sealed class FactionTerritoryAuthoringEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var t = (FactionTerritoryAuthoring)target;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Territory Polygon Authoring Tools", EditorStyles.boldLabel);

            int markerCount = t.GetActiveMarkerCount();
            if (markerCount < 3)
            {
                EditorGUILayout.HelpBox($"Insufficient Markers ({markerCount}/3 minimum). A territory polygon requires at least 3 markers in the Hierarchy to connect an outline and fill.", MessageType.Warning);
            }
            else
            {
                EditorGUILayout.HelpBox($"Territory Polygon Valid: {markerCount} boundary markers connected with a ground-clinging outline and translucent fill.", MessageType.Info);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Add Boundary Marker"))
            {
                Undo.RegisterFullObjectHierarchyUndo(t.gameObject, "Add Territory Marker");
                Vector3 spawnPos = t.transform.position;
                if (t.BoundaryMarkers != null && t.BoundaryMarkers.Count > 0 && t.BoundaryMarkers[t.BoundaryMarkers.Count - 1] != null)
                {
                    spawnPos = t.BoundaryMarkers[t.BoundaryMarkers.Count - 1].position + new Vector3(3f, 0, 0);
                }
                t.AddMarkerAt(spawnPos);
                EditorUtility.SetDirty(t);
            }

            if (GUILayout.Button("- Remove Last Marker"))
            {
                Undo.RegisterFullObjectHierarchyUndo(t.gameObject, "Remove Territory Marker");
                t.RemoveLastMarker();
                EditorUtility.SetDirty(t);
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Snap Markers to Terrain"))
            {
                Undo.RegisterFullObjectHierarchyUndo(t.gameObject, "Snap Territory Markers");
                t.SnapMarkersToGround();
                EditorUtility.SetDirty(t);
            }

            if (GUILayout.Button("Rebuild Geometry"))
            {
                t.RebuildGeometry(t.GetActiveColor(), t.Visible);
                EditorUtility.SetDirty(t);
            }
            EditorGUILayout.EndHorizontal();
        }

        void OnSceneGUI()
        {
            var t = (FactionTerritoryAuthoring)target;
            if (t.BoundaryMarkers == null || t.BoundaryMarkers.Count == 0) return;

            Color col = t.GetActiveColor();
            Handles.color = col;

            int count = t.BoundaryMarkers.Count;
            for (int i = 0; i < count; i++)
            {
                var m = t.BoundaryMarkers[i];
                if (m == null) continue;

                Handles.color = col;
                Handles.DrawSolidDisc(m.position, Vector3.up, 0.45f);

                GUIStyle labelStyle = new GUIStyle();
                labelStyle.normal.textColor = Color.white;
                labelStyle.fontStyle = FontStyle.Bold;
                labelStyle.alignment = TextAnchor.MiddleCenter;
                Handles.Label(m.position + Vector3.up * 0.7f, $"Point {i + 1}", labelStyle);

                var nextM = t.BoundaryMarkers[(i + 1) % count];
                if (nextM != null)
                {
                    Handles.DrawDottedLine(m.position, nextM.position, 3f);
                }
            }
        }
    }

    public static class SurvivalBenchmarkMenu
    {
        [MenuItem("World Foundation/Clean Canvas (Purge Spawned Visuals)")]
        public static void PurgeAllVisuals()
        {
            var env = UnityEngine.Object.FindAnyObjectByType<VillageEnvironment>();
            if (env != null)
            {
                env.PurgeAllVisualEntities();
                EditorUtility.SetDirty(env);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
                Debug.Log("<color=yellow><b>World Foundation:</b> All spawned visual entities purged.</color>");
            }
        }

        [MenuItem("World Foundation/Restore Simulation Visuals")]
        public static void RestoreVisuals()
        {
            var env = UnityEngine.Object.FindAnyObjectByType<VillageEnvironment>();
            if (env != null)
            {
                env.EnsureCohortSpawned();
                EditorUtility.SetDirty(env);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
                Debug.Log("<color=green><b>World Foundation:</b> Simulation Visuals Restored!</color>");
            }
        }

        [MenuItem("World Foundation/Apply 500 Residents Benchmark")]
        public static void Apply500ResidentsBenchmark()
        {
            var exp = AssetDatabase.LoadAssetAtPath<SurvivalExperiment>("Assets/_Project/Foundation/Population/SurvivalExperiment.asset");
            if (exp != null)
            {
                exp.Enable500Benchmark = true;
                exp.Apply500BenchmarkConfiguration();
                EditorUtility.SetDirty(exp);
                AssetDatabase.SaveAssets();
                Debug.Log("<color=green><b>World Foundation:</b> Successfully applied 500 Residents Benchmark to SurvivalExperiment.asset!</color>");
            }

            var env = UnityEngine.Object.FindAnyObjectByType<VillageEnvironment>();
            if (env != null)
            {
                env.EnsureCohortSpawned();
                EditorUtility.SetDirty(env);
                Debug.Log("<color=green><b>World Foundation:</b> Successfully spawned 500 residents in current scene hierarchy!</color>");
            }
        }
    }
}
