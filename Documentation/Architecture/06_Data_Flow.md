# 06 — تدفق البيانات وملكيتها (`Data Flow & Ownership`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [03_System_Architecture.md](03_System_Architecture.md) | [05_Execution_Flow.md](05_Execution_Flow.md) | [10_Technical_Debt.md](10_Technical_Debt.md)

---

## 1. مخطط تدفق البيانات العام

```mermaid
flowchart LR
    subgraph Authoring["أصول التأليف (Disk / Editor)"]
        WD["WorldDefinition.asset"]
        SE["SurvivalExperiment.asset"]
        SP["SurvivorProfile / ClothingProfile"]
        VND["VillageNavigationData"]
        LEX["DialogueLexicon.asset"]
        CAT["ModularWardrobeCatalog.asset"]
    end

    subgraph KernelSSoT["مصدر الحقيقة المنطقي (Kernel SSoT)"]
        WCC["WorldClockClimate\n(settings, Villages, Minutes)"]
        SIM_H["HabitatState[]\n(Stock, Residents, Ecosystem, Ownership)"]
        SIM_S["SocialHabitatState[]\n(Stock[], Agents[], Journal[], Factions[], Territories[])"]
        SIM_G["SurvivalSimulation Globals\n(Quests[16], Squad, WorldTransit)"]
        NAV["CrowdNavigation[] + NavigationGrid"]
    end

    subgraph Views["العرض والواجهات (Runtime)"]
        SV["SurvivorView (MotionTrail, Labels)"]
        FTV["FactionTerritoryView + Authoring"]
        HUD["HUDs (Journal, Squad, Travelers, Comparison, Foundation)"]
        MOD["ModularCharacterView (معزول)"]
    end

    subgraph DiskSave["التخزين الدائم"]
        JSON["world-population-v5.json\n(.tmp + .bak)"]
    end

    WD -->|Deep Copy| WCC
    SE -->|Deep Copy Habitats| SIM_H
    SP -->|Copy Traits| SIM_H
    VND -. "Reference Leak (No Copy!)" .-> NAV
    WCC --> SIM_H
    SIM_H <--> SIM_S
    SIM_H <--> NAV

    SIM_H -->|Read + MotionSampled| SV
    SV -->|Direct Mutation! Stamina/Posture/X/Z| SIM_H
    SIM_S -->|Read| FTV
    SIM_H -->|Read| FTV
    SIM_H -->|Read| HUD
    SIM_S -->|Read| HUD
    HUD -->|Commands: ExecuteSkill / Update / Paused| SIM_G
    LEX -->|Read-Only Templates| HUD
    CAT -->|Read-Only| MOD

    WCC -->|CaptureSave / RestoreSave| JSON
    SIM_H -->|CaptureSave / RestoreSave| JSON
    SIM_S -->|CaptureSave / RestoreSave| JSON
    SIM_G -->|CaptureSave / RestoreSave| JSON
```

---

## 2. مصفوفة تدفق البيانات الرئيسية ومصدر الحقيقة (`SSoT`)

| نوع البيانات | أين تُعرّف | أين تُنشأ وتُخزّن | المالك (`SSoT`) | من يعدّلها | من يقرؤها | متى تُحدَّث / تتخلص | تعدد النسخ وتعارضات التزامن |
|---|---|---|---|---|---|---|---|
| **إعدادات العالم والمناخ** (`WorldSettings`, `VillageClimate`) | `WorldClockClimate.cs`, `WorldFoundationSystems.cs` | `WorldDefinition.asset` $\rightarrow$ تُنسخ عميقًا في `new WorldClockClimate` | `WorldClockClimate` (`settings`, `villages`) | `WorldClockClimate.AdvanceTo` / `SelectVillage` / `RestoreSave`; `WorldFoundationRunner` يعدّل LOD | `SurvivalSimulation`, `VillageEnvironment`, `FoundationHud`, `ComparisonHud`, `TravelersHud` | كل إطار في `Advance`, أو عند `SelectVillage` و`RestoreSave` | نسخة معزولة عن `WorldDefinition.asset`؛ **تعارض:** `WorldTravelersHud` و`VillageEnvironment` و`VillageSceneRouter` يتنافسون على استدعاء `SelectVillage` |
| **قواعد السكان وتخطيط القرى** (`SurvivalRules`, `HabitatDefinition`) | `SurvivalModels.cs`, `SurvivalExperiment.cs` | `SurvivalExperiment.asset` $\rightarrow$ `SurvivalSimulation.habitats` | `SurvivalSimulation.habitats` | `SurvivalExperiment.Apply500BenchmarkConfiguration` يعدل الأصل مباشرة؛ `ExpandVillageSlot` يوسع `Placements` | `SurvivalSimulation`, `SurvivorView`, `SocialJournalHud`, `ComparisonHud` | عند الإنشاء أو التوسعة عبر الهجرة أو استعادة الحفظ | **خطر مزدوج:** `Apply500BenchmarkConfiguration()` تكتب فوق أصل الـ SO؛ و`RestoreSave()` تنشئ `Placements` بعناصر `null` عند اختلاف العدد (`L803`) |
| **شبكة الملاحة** (`NavigationGrid`, `CrowdNavigation`) | `CrowdNavigation.cs`, `VillageNavigationData.cs` | تخبز عبر `WorldNavigationBaker` في `.asset`؛ تُنشأ في `SurvivalSimulation` | `SurvivalSimulation.navigation[]` و`habitats[].Navigation` | `CrowdNavigation.Move`/`Cancel`, `SurvivalSocial` (`CellOwnerResident`), `SurvivalSimulation.EnsureDefaultEcosystem` (`IsFaunaBlocked`) | `CrowdNavigation`, `SurvivalSocial`, `SurvivalSimulation.HasLineOfSight`, `FactionTerritoryView`, `VillageNavigationAuthoring` | كل نبضة (`CatchUp`) وعند التوسعة | **تسريب مرجع مؤكد:** `SurvivalExperiment.cs:117-119` يمرّر `data.Grid` دون `.Copy()`, و`SurvivalSimulation.cs:100` يربط `CellOwnerResident` من جديد بالمدخل الأصلي، مما يلوّث الأصل أثناء Play Mode |
| **حالة السكان الحيوية** (`SurvivorState`) | `SurvivalModels.cs:420` | مصفوفة `HabitatState.Residents[]` داخل `SurvivalSimulation.states` | `HabitatState.Residents` | `Step`, `MoveResidents`, `Decide*`, `SocialTick`, `ExecuteSkill`, `CompleteTransitArrival` **+ `SurvivorView` مباشرًة** | `SurvivorView`, `PlayerSquadHud`, `SocialJournalHud`, `ComparisonHud`, `FoundationHud`, `BuildingAuthoring` | كل نبضة (`1/60` دقيقة) + كل إطار من `SurvivorView` | **تعارض ملكية حرج:** `SurvivorView` يعدّل `Stamina`, `Posture`, `IsPossessed`, `X/Z` متسابقًا مع النواة؛ كما أن `CompleteTransitArrival:2545` يكتب فوق `profiles[]` المشتركة في `homogeneousCohort`! |
| **المعرفة والعلاقات واليوميات** (`SocialAgentState`, `SocialRelation`, `SocialHabitatState`) | `SocialModels.cs` | `SurvivalSimulation.social[]` (`SocialHabitatState`) | `SocialHabitatState` | `SocialTick`, `Meet`, `Gossip`, `Exchange`, `TryTrade`, `DecideSocial`, `ObserveResource`, `TickCausalQuests`, `SetPossessed/Posture/EmitNoise` | `SocialJournalHud`, `ResourceSiteAuthoring`, `SurvivorView`, `DialogueLexicon`, `FoundationHud` | كل نبضة / كل `3s` إدراك / عند التملك والحوادث | **تعارض حرج:** `SocialAgentState` يكرر `IsPossessed`, `Posture`, `AlertState`, `IsUnconscious`, `DestinationX/Z` من `SurvivorState` مع مزامنة ناقصة (مثال: `SwitchControlledSquadMember` لا يصفّر `a.IsPossessed`) |
| **البيئة ومباني الملكية** (`WaterSources`, `AgriculturalPlots`, `Fauna`, `*Ownership`) | `SurvivalModels.cs`, `SocialModels.cs` | مصفوفات ثابتة في `HabitatState` **و** `SocialHabitatState` | **`HabitatState` هو SSoT الفعلي** | `TickAgriculture`, `TickProcessingFacilities`, `TickFaunaEcosystem`, `RemoveCoOwner` | `FactionTerritoryView`, `DecideSocial` | كل نبضة (عمليًا فارغة لأن `EnsureDefaultEcosystem` ميتة) | **ازدواجية ميتة:** الحقول نفسها موجودة بالكامل في `SocialHabitatState` (`SocialModels.cs:392-404`) وتُنسخ وتُنظّف دون أي قراءة أو تشغيل |
| **الفصائل والأراضي** (`FactionState`, `TerritoryNodeRecord`) | `SocialModels.cs:21-60` | `SocialHabitatState.Factions[8]` و`Territories[64]` | `SocialHabitatState` | `UpdateFactions`, `EnsureInitialTerritories`, `ExpandResidentTerritoryCells` | `FactionTerritoryView`, `SocialJournalHud`, `SurvivorView`, `DecideCircadian` | كل نبضة (بعد الدقيقة `1440` للفصائل) | **تعارض تمثيل:** `FactionTerritoryAuthoring` ينشئ `BoundaryMarkers` لمرة واحدة ولا يحدّثها عند تغير المركز في `UpdateFactions` إلا بتقليص نصف القطر |
| **المهام والفرقة والنقل** (`Quests[16]`, `PlayerSquadState`, `WorldTransitState`) | `SurvivalModels.cs:164-356` | حقول عامة مباشرة على `SurvivalSimulation` | `SurvivalSimulation` (`Quests`, `Squad`, `WorldTransit`) | `TickCausalQuests`, `AdvanceQuest*`, `SwitchControlledSquadMember`, `QueueShadowAction`, `InitiateTransit`, `TickWorldTransit` | `SocialJournalHud`, `PlayerSquadHud`, `WorldTravelersHud`, `SurvivorView` | `WorldTransit` في `UpdateRealtime`، والفرقة من HUD، والمهام داخل كل قرية | **نسخة ثالثة ميتة:** `HabitatState.Quests[16]` مكررة وتُنسخ في الحفظ ولا تُقرأ؛ و`TravelerRecord.StateSnapshot` يشارك مراجع مصفوفات `Skills` و`QuestInventory` مع `destState` عند الوصول! |
| **المظهر والملابس** (`CharacterDNA`, `ModularWardrobeCatalog`) | `CharacterDNA.cs`, `ModularWardrobeCatalog.cs` | مكونات `ModularCharacterView` وأصل `ModularWardrobeCatalog.asset` | `ModularCharacterView` | `CharacterSetupBuilder`, `PrototypePlaygroundBuilder`, `ModularCharacterViewEditor` (في المحرر فقط) | `ModularCharacterView`, `PlayerCharacterController`, `VillageNPCController` | عند التهيئة أو تعديل المحرر | معزول كليًا عن `SurvivorTraits` و`ClothingProfile` |
| **لقطة الحفظ** (`PopulationWorldSave`) | `FoundationPersistence.cs`, `SurvivalModels.cs`, `WorldFoundationSystems.cs` | ملف JSON في `Application.persistentDataPath` (`world-population-v5.json`) | الملف على القرص بين الجلسات | `FoundationPersistence.SaveWorld()` | `FoundationPersistence.LoadWorld()` + فحوص `LiveChecks` | يدويًا عبر زر الحفظ/الاستعادة | لا توجد آلية إبطال أو تحديث للـ Views عند `LoadWorld()`؛ و`completedTransitTicks` غير محفوظة في اللقطة |

---

## 3. أبرز تعارضات الملكية والتزامن المكتشفة (ملخص الأدلة)

1. **تلوث مصفوفة `profiles` عند هجرة السكان (`SurvivalSimulation.cs:61, 2545`):**
   - إذا كان `homogeneousCohort == true`، تشير كل عناصر `villageProfiles[i]` إلى المرجع ذاته `this.profiles`.
   - عندما يعيد `CompleteTransitArrival` استخدام خانة متوفٍ أو مغادر في القرية الهدف، ينفذ `villageProfiles[targetV][targetP] = profile;` — مما يعدّل `this.profiles[targetP]` نفسها ويفسد تعريف الشخصيات في بقية القرى التسع!
2. **تناقض التملك بين `SurvivorState.IsPossessed` و`SocialAgentState.IsPossessed`:**
   - `SetPossessed()` يحدّث الاثنين، لكن `InitializeDefaultSquad`, `DismissCompanion`, `SwitchControlledSquadMember`, `TerminateSurvivor`, ومسار Fallback في `SurvivorView` تعدّل `SurvivorState.IsPossessed` فقط. وبما أن `DecideSocial` و`DecideCircadian` تفحصان `if (s.IsPossessed || a.IsPossessed) return;`, قد تتجمد قرارات شخصية سابقة للأبد بعد تبديل عضو الفرقة.
3. **انقسام الحقيقة بين `BuildingAuthoring` والنواة:**
   - يمتلك المصمم على `BuildingAuthoring` حقول `ColdInsulation`, `HeatShade`, `WeatherExposure`, `FoodStorageCapacity`, `CoOwners`، لكن النواة لا تحتفظ بهذه القيم لكل مبنى (تأخذ فقط أعداد `VacantHouses`/`VacantCamps` وإحداثيات `Warehouse`/`Market` وقت الخبز).
4. **ازدواجية `HabitatState.Food/Water` مع `SocialHabitatState.Stock[]` (`SurvivalSocial.cs:7, 30-48, 411`):**
   - تُفعَّل `DiscoveryEnabled => rules.Social.Enabled` (`1` في `SurvivalExperiment.asset:28`). عندها يصبح `SocialHabitatState.Stock[]` مصدر الحقيقة لمخزون القرية ويُجمع دوريًا إلى `HabitatState.Food/Water` عبر `SumStocks(v)`. إذا كان `Resources` فارغًا (`0` مواقع، كما في الوضع الراهن) فإن `SumStocks(v)` تصفّر `Food` و`Water` تمامًا متجاهلةً `InitialFood`/`InitialWater`.
5. **عدم عزل أصول `ScriptableObject` عند الاختبار والتشغيل:**
   - `SurvivalExperiment.Apply500BenchmarkConfiguration()` (`SurvivalExperiment.cs:15-95`) و`SurvivalExperiment.Create()` (`L117`) تعدّلان `Habitats` أو تشاركان `VillageNavigationData.Grid` مباشرةً دون استنساخ.
