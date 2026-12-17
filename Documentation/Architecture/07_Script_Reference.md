# 07 — مرجع السكربتات (`Script Reference`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [04_Dependency_Graph.md](04_Dependency_Graph.md) | [10_Technical_Debt.md](10_Technical_Debt.md) | [11_System_Status.md](11_System_Status.md)

**ملاحظة منهجية:** السكربتات أدناه مرتبة وفق **الاعتماديات المنطقية الطبقية** (من الأساس المجرد إلى الأعلى)، وليس أبجديًا أو حسب المجلدات. تشمل التغطية جميع سكربتات المشروع الـ `53` بالإضافة إلى `link.xml` والـ `3` Shaders وملفات الاختبار الـ `12`.

---

## المستوى 0: أساس النواة ونماذج البيانات النقية (`Kernel Models & Data`)

### 1. `Assets/_Project/Foundation/Kernel/CharacterDNA.cs` (437 سطرًا)
- **الهدف والمسؤولية الفعلية:** تمثيل مظهر الشخصية المعياري كـ `struct` قيمية من 49 حقلًا (بايت) لأوزان BlendShapes والوضعية والألوان وخانات الملابس الثماني، مع دوال تحويل ومُنشئ عشوائي `GenerateRandom`. *(موضوع في `Kernel` رغم أنه بيانات عرض بحتة)*.
- **الأنواع المعرفة:** `enum BodySubmeshMask : byte`, `enum CharacterOutfitStyle : byte`, `struct CharacterDNA`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك 49 حقل `byte`؛ دوال التحويل قراءة فقط (بلا حالة ساكنة)؛ `GenerateRandom` يخصص `new System.Random(seed)` رغم تعليق يدّعي صفر تخصيصات (`L357, 375`).
- **الاعتماديات:** لا يعتمد على أي ملف آخر في المشروع. **تعتمد عليه:** `ModularCharacterView`, `PlayerCharacterController`, `VillageNPCController`, `CharacterSetupBuilder`, `ModularCharacterViewEditor`, `PrototypePlaygroundBuilder`.
- **متى يُستدعى:** عند بناء الـ Prefabs في المحرر وفي `ModularCharacterView.ApplyDNA()` و`GetLocomotionSpeedMultiplier()` كل إطار في المتحكمين المعياريين.
- **أثر تعطيله/حذفه:** تتعطل منظومة `ModularCharacterView` ومحررها والمتحكمون، **دون أي أثر على `SurvivalSimulation` أو `WorldClockClimate`**.
- **حالة الاستخدام الفعلية:** **مستخدم فعليًا** في `Proto_01..10`, `Sandyan`, و`Greybox_Playground`؛ 6 دوال وضعية (`GetHeadScaleMultiplier`..`GetStanceSpreadAngle`) ميتة تمامًا.

### 2. `Assets/_Project/Foundation/Kernel/SocialModels.cs` (427 سطرًا)
- **الهدف والمسؤولية الفعلية:** تعريف جميع مخططات البيانات والتعدادات (`[Serializable]`) للمحاكاة الاجتماعية، الوعي بالموارد، العلاقات، الفصائل، الأراضي، العقود، التجارة، والملكية المشتركة للمباني.
- **الأنواع المعرفة:** `ShelterKind`, `DayPhase`, `ResourceKind`, `EvidenceKind`, `SocialEventKind`, `SocialReason`, `CurrencyMode`, `LaborContractKind`, `FactionKind`, `SovereigntyKind`, `TerritoryNodeRecord`, `FactionState`, `TradeOffer`, `CoOwnerRecord`, `BuildingOwnershipState`, `SocialRules`, `ResourceSiteDefinition`, `ResourceKnowledge`, `SocialRelation`, `SocialAgentState`, `SocialEvent`, `SocialHabitatState` (`0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك بنى الحالة الاجتماعية (`Agents`, `Factions`, `Territories`, `Journal`, `Stock`)؛ `BuildingOwnershipState.AddContribution()` يعدّل حصص المساهمة (ميت) و`SocialAgentState.ResetForMigrant()` يصفّر حالة المهاجر (غير مستدعى من `CompleteTransitArrival`).
- **الاعتماديات:** لا يعتمد على ملفات أخرى. **تعتمد عليه:** `WorldFoundationSystems.cs` (`ResourceKind`), `SurvivalModels.cs`, `SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SurvivalSocialDecisions.cs`, و`Runtime`/`Editor`/`Tests`.
- **متى وكيف يُستدعى:** تُنشأ نماذجه عند تهيئة `SurvivalSimulation` وتُقرأ وتُعدّل كل نبضة (`SocialTick`/`DecideCircadian`) وكل تحديث واجهة (`SocialJournalHud`, `FactionTerritoryView`, `ResourceSiteAuthoring`) وعند الحفظ/الاستعادة.
- **أثر تعطيله/حذفه:** ينهار تجميع النواة وطبقة التشغيل بالكامل.
- **حالة الاستخدام الفعلية:** **أساسي ومستخدم**؛ يحتوي حقولًا مكررة ميتة في `SocialHabitatState` (`WaterSources`, `AgriculturalPlots`, `Fauna`, 4 `*Ownership`) وأخرى منقوصة التزامن في `SocialAgentState` (`Posture`, `IsUnconscious`, `IsPossessed`).

### 3. `Assets/_Project/Foundation/Kernel/WorldClockClimate.cs` (125 سطرًا)
- **الهدف والمسؤولية الفعلية:** تعريف نماذج الطقس (`WeatherKind`, `WeatherPercentages`), تعريف القرية والمناخ (`VillageDefinition`, `WorldSettings`, `VillageClimate`)، والنصف الأول من `partial class WorldClockClimate` (الإنشاء مع النسخ العميق، التقويم، التقديم الزمني `Advance`، والاختيار الحتمي للطقس `Choose`).
- **الأنواع المعرفة:** `WeatherKind`, `WeatherPercentages`, `VillageDefinition`, `WorldSettings`, `VillageClimate`, `partial class WorldClockClimate` (`0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `settings` (نسخة عميقة معزولة من `WorldDefinition`)، `villages` (`List<VillageClimate>`)، و`Minutes`؛ يعدّل `Minutes` وحالة الطقس والحرارة في `Advance()`.
- **الاعتماديات:** `WorldFoundationSystems.cs` (`VillageGeography`, `SimulationLOD`, `AdvanceTo`, `RefreshState`). **تعتمد عليه:** معظم `Kernel` و`Runtime` و`Editor` والاختبارات.
- **متى وكيف يُستدعى:** يُنشأ في `WorldFoundationRunner.Awake()` ويُستدعى `Advance()` في `Update()` كل إطار، و`RestoreSave()` عند الاسترجاع.
- **أثر تعطيله/حذفه:** يتوقف الزمن والطقس والمحاكاة كلها.
- **حالة الاستخدام الفعلية:** **مكتمل ومستخدم فعليًا**.

### 4. `Assets/_Project/Foundation/Kernel/WorldFoundationSystems.cs` (160 سطرًا)
- **الهدف والمسؤولية الفعلية:** نماذج الجغرافيا والـ LOD (`SimulationLOD`, `Biome`, `VillageGeography`)، لقطة الحفظ `FoundationSave`، وإكمال `WorldClockClimate` (أحداث الساعة/اليوم/الطقس، منطق `SelectVillage`، معادلة الحرارة اليومية والموسمية، `ConfigurationHash`، والتحقق من الحفظ واستعادته).
- **الأنواع المعرفة:** `SimulationLOD`, `Biome`, `VillageGeography`, `FoundationSave`, `WeatherChange`, ويكمل `partial class WorldClockClimate` (`0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** `SelectedVillage`, `NearbyRadiusKm/Interval`, `DistantIntervalMinutes`, وأحداث `HourPassed`, `DayPassed`, `WeatherChanged`, `WorldRestored`؛ يحدّث `LOD` القرى ودرجات الحرارة.
- **الاعتماديات:** `WorldClockClimate.cs` و`SocialModels.cs` (`ResourceKind`). **تعتمد عليه:** `SurvivalSimulation`, `SurvivalSocial`, `SurvivalSocialDecisions`, `Runtime` HUDs/Router/Runner.
- **متى وكيف يُستدعى:** تُستدعى دواله عبر `WorldClockClimate.Advance` كل إطار في `WorldFoundationRunner.Update()`، وعند دخول قرية (`SelectVillage` في `VillageSceneRouter`/`WorldTravelersHud`/`VillageEnvironment`) وعند الحفظ (`FoundationPersistence`).
- **أثر تعطيله/حذفه:** يفشل تجميع `WorldClockClimate` و`SurvivalSimulation`.
- **حالة الاستخدام الفعلية:** **مكتمل ومستخدم فعليًا** (`WorldRestored` بلا مشتركين، و`ElevationMeters` مهمل في حرارة المناخ).

### 5. `Assets/_Project/Foundation/Kernel/SurvivalModels.cs` (620 سطرًا)
- **الهدف والمسؤولية الفعلية:** تعريف 37 نوعًا تغطي الفيزيولوجيا، التخفي والمهارات التكتيكية، المياه والزراعة والحيوانات، المهام السببية، النقل العالمي، الفرقة الرباعية وتخطيط الظل، الصفات `SurvivorTraits`، المواطن `HabitatState`، ولقطة الحفظ `SurvivalSnapshot`.
- **الأنواع المعرفة:** 17 `enum` (`SurvivalAction`, `MortalityCause`, `TacticalPosture`, `GuardAlertState`, `TacticalSkillId`, `WaterBodyKind`, `WaterPurity`, `WaterFacilityFlags`, `CropGrowthStage`, `FoodCommodityKind`, `FaunaKind`, `AnimalSize`, `QuestObjectiveType`, `QuestState`, `TravelerKind`, `TravelerStatus`, `ShadowActionType`) + 11 `struct` (`WaterSourceSiteRecord`, `AgriculturalPlotRecord`, `FaunaStateRecord`, `TacticalSkillRecord`, `NoiseEvent`, `CausalQuestNode`, `TradeCargo`, `TravelerRecord`, `ShadowActionRecord`, `PlayerSquadInventory`, `SquadMember`) + 9 `classes` (`WorldTransitState`, `PlayerSquadState`, `SurvivorTraits`, `SurvivalRules`, `SurvivorPlacement`, `HabitatDefinition`, `SurvivorState`, `HabitatState`, `SurvivalSnapshot`) (`0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** يحتوي نماذج وحاويات حالة البقاء والفرقة والنقل والتخزين؛ دوال المساعدة فيه (`Copy`, `Validate`, `RemoveMember`) تنسخ التعريفات أو تزيل أعضاء الفرقة.
- **الاعتماديات:** `WorldClockClimate.cs`, `CrowdNavigation.cs`, `SocialModels.cs`. **تعتمد عليه:** كل `SurvivalSimulation*` ومعظم `Runtime`, `Editor`, و`Tests`.
- **متى وكيف يُستدعى:** يُقرأ ويُعدّل باستمرار في كل نبضة (`Step`/`CatchUp`) ومن واجهات `Runtime` (`SurvivorView`, `HUDs`) وملفات المحرر والاختبارات.
- **أثر تعطيله/حذفه:** ينهار تجميع المحاكاة والـ Runtime بالكامل.
- **حالة الاستخدام الفعلية:** **مستخدم للأساسيات؛ مع كتل ميتة/جزئية** (`SharedInventory`, `BottlingOwnership`, `ButcherStationOwnership`, `BoilingWater`/`CookingMeal`/`HuntingFauna`/`TendingCrop`).

### 6. `Assets/_Project/Foundation/Kernel/CrowdNavigation.cs` (227 سطرًا)
- **الهدف والمسؤولية الفعلية:** شبكة المشي 8-اتجاهات `NavigationGrid`، خوارزمية A* الحتمية مع حجز الخلايا لـ 3 خطوات قادمة، تجنب التصادم الكاسح `FreeSweep`، و`MotionTrail` (حلقة استيفاء 256 نقطة للعرض البصري).
- **الأنواع المعرفة:** `NavigationStatus`, `NavigationGrid`, `NavigationAgentSave`, `NavigationVillageSave`, `CrowdNavigation` (داخله `sealed class Agent`), `MotionTrail` (داخله `struct Point`) (`0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Edges`, `Elevations`, `CellOwnerResident`, `IsFaunaBlocked` على `NavigationGrid`، ومصفوفة `Agent[]` داخل `CrowdNavigation`، وحلقة `Point[256]` داخل `MotionTrail`؛ ويعدّل `states[index].{X, Y, Z}` مباشرةً داخل `Move()`.
- **الاعتماديات:** `SurvivalModels.cs` (`SurvivorState`, `SurvivorTraits.Range`). **تعتمد عليه:** `SurvivalSimulation`, `SurvivalSocial`, `SurvivalSocialDecisions`, `SurvivorView` (`MotionTrail`), `WorldNavigationBaker`, `Tests`.
- **متى وكيف يُستدعى:** يُبنى أثناء `WorldNavigationBaker.Bake()` وتهيئة `SurvivalSimulation`، ويُستدعى `Move()`/`Cancel()` كل خطوة فرعية داخل `MoveResidents()` (`CatchUp`)، و`MotionTrail.Record/Sample` عند التمثيل في `SurvivorView`.
- **أثر تعطيله/حذفه:** تتوقف الملاحة والخبز وعرض حركة الشخصيات.
- **حالة الاستخدام الفعلية:** **مكتمل ومستخدم في النواة** (لكن بـ $O(N^2)$ في `FreeSweep` عند تكبير السكان).

---

## المستوى 1: محرك المحاكاة المركزي (`Kernel Simulation God Class`)

### 7. `Assets/_Project/Foundation/Kernel/SurvivalSimulation.cs` (2,618 سطرًا)
- **الهدف والمسؤولية الفعلية:** الجذر الأساسي لـ `partial class SurvivalSimulation`: التهيئة، الجدولة `UpdateRealtime` و`Update` و`CatchUp`، الفيزيولوجيا `Step`، التحقق والحفظ/الاسترجاع، الإدراك التكتيكي والتخفي والمهارات، المهام السببية، الفرقة وتخطيط الظل، والنقل العالمي بين القرى.
- **الأنواع المعرفة:** `public sealed partial class SurvivalSimulation` (ويكتمل في الملفين التاليين، `0` واجهات).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `world`, `rules`, `profiles`, `habitats`, `villageProfiles`, `navigation`, `states`, `Quests[16]`, `Squad`, `WorldTransit`, `configurationHash`, `completedTransitTicks`, وحدث `MotionSampled`؛ يقرأ `WorldClockClimate` ويعدّل كل حالة السكان والقرى والنقل والفرقة والمهام.
- **الاعتماديات:** كل ملفات `Kernel` (عدا `CharacterDNA`). **تعتمد عليه:** `WorldFoundationRunner`, `FoundationPersistence`, `VillageSceneRouter`, `SurvivorView`, كل HUDs، `BuildingAuthoring`, `ResourceSiteAuthoring`, `RegionalEconomyAuthoring`, `FactionTerritoryView`, `Tests`.
- **متى وكيف يُستدعى:** يُنشأ عبر `SurvivalExperiment.Create()` في `WorldFoundationRunner.Awake()`؛ يُحدّث كل إطار عبر `UpdateRealtime()`، أو تزامنيًا عبر `Update()` من `CaptureSave`/`SurvivalComparisonHud`/الاختبارات، أو عند أوامر اللاعب والـ HUD.
- **أثر تعطيله/حذفه:** تتوقف المحاكاة كليًا.
- **حالة الاستخدام الفعلية:** النواة والجدولة والفيزيولوجيا **مكتملة ومستخدمة**؛ `EnsureDefaultEcosystem`، `RecruitCompanion`، `DismissCompanion`، و`AddQuest`/`ClearQuests` **غير مستدعاة**؛ و`TravelerKind.Trader` غير مُطلق؛ و`SprintBurst` بلا تسريع.

### 8. `Assets/_Project/Foundation/Kernel/SurvivalSocial.cs` (2,957 سطرًا)
- **الهدف والمسؤولية الفعلية:** استكمال `SurvivalSimulation`: تهيئة الحالة الاجتماعية، الاستكشاف والذاكرة المعرفية، الثقة والارتياب والشائعات (`Meet`, `Gossip`)، المقايضة (`TryTrade`)، دورة حياة الفصائل وتوزيع المؤن والقانون (`UpdateFactions`)، واجهات الأراضي والسيادة، والحلقات البيئية (`TickAgriculture`, `TickProcessingFacilities`, `TickFaunaEcosystem`).
- **الأنواع المعرفة:** لا يعرّف أنواعًا مستقلة (يكمل `public sealed partial class SurvivalSimulation`).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك المصفوفة الخاصة `social[]` (`SocialHabitatState`)؛ يعدّل `Stock[]`, `Relations`, `Knowledge`, `Factions`, `Territories`, `Journal[256]`, و`NavigationGrid.CellOwnerResident`.
- **الاعتماديات:** `SurvivalSimulation.cs`, `SurvivalSocialDecisions.cs`, `SocialModels.cs`, `SurvivalModels.cs`, `WorldClockClimate`/`WorldFoundationSystems`, `CrowdNavigation`. **تعتمد عليه:** `CatchUp`, `SocialJournalHud`, `FactionTerritoryView`, `ResourceSiteAuthoring`, `SurvivorView`, `FoundationHud`, `SocialTests`, `SocialLivenessTests`.
- **متى وكيف يُستدعى:** تُستدعى `InitializeSocial()` في الباني، و`SocialTick()` في كل نبضة من `CatchUp` عند تفعيل النظام الاجتماعي (`DiscoveryEnabled`)، ودوال القراءة (`SocialState`, `Visible`, `SumStocks`) من `HUDs` و`ResourceSiteAuthoring`.
- **أثر تعطيله/حذفه:** ينهار تجميع `SurvivalSimulation`.
- **حالة الاستخدام الفعلية:** الإدراك والمشاركة والشائعات والتجارة نشطة عند `DiscoveryEnabled=true`؛ مسار `TransferMigrant` ميت؛ واجهات `ConfederateTerritory`/`SubjugateTerritory`/`CollectVassalTribute`/`CreateClandestineCell`/`EvaluatePursuitKinematics` ميتة؛ ثورة المستودع غير قابلة للوصول (`WarehouseKeeper = -1`).

### 9. `Assets/_Project/Foundation/Kernel/SurvivalSocialDecisions.cs` (1,381 سطرًا)
- **الهدف والمسؤولية الفعلية:** استكمال `SurvivalSimulation`: منطق الذكاء الاصطناعي للمقيمين عندما تكون `DiscoveryEnabled = true` (`DecideSocial` التفاعلي + `DecideCircadian` الإيقاع اليومي وتقييم المنافع وترقية المأوى والتمرد وطلب الهجرة).
- **الأنواع المعرفة:** لا يعرّف أنواعًا مستقلة (يكمل `public sealed partial class SurvivalSimulation`).
- **البيانات المملوكة / المقروءة / المعدّلة:** لا يمتلك حقول مثيلة خاصة؛ يقرأ `WorldClockClimate` و`SocialHabitatState` و`NavigationGrid`، ويعدّل `SurvivorState.Action`, `CurrentPhase`, `CurrentShelter`, وغايات وعقود `SocialAgentState`.
- **الاعتماديات:** `SurvivalSimulation.cs`, `SurvivalSocial.cs`, `SocialModels.cs`, `SurvivalModels.cs`, `CrowdNavigation.cs`, `WorldClockClimate`. **تعتمد عليه:** `CatchUp` (`SurvivalSimulation.cs:408`) و`SurvivalTests`/`SocialTests`.
- **متى وكيف يُستدعى:** يُستدعى `DecideCircadian()` داخل `CatchUp` مرة في كل نبضة لقرية عندما `DiscoveryEnabled == true`.
- **أثر تعطيله/حذفه:** ينهار تجميع `SurvivalSimulation`.
- **حالة الاستخدام الفعلية:** **مستخدم فعليًا في دورة النبضة**؛ `CheckCivicInfrastructureProgression` دالة فارغة (`Stub`)، و`ResolveAgentDayPhase` غير مستدعى.

---

## المستوى 2: أصول التأليف وقوالب البيانات في `Runtime` (`ScriptableObjects & Passive Data`)

### 10. `Assets/_Project/Foundation/Runtime/WorldDefinition.cs` (10 أسطر)
- **الهدف والمسؤولية الفعلية:** حاوية `ScriptableObject` لإعدادات العالم (`WorldSettings`) تُحرّر في المحرر وتُمرّر لإنشاء `WorldClockClimate`؛ تولّد `Guid` تلقائيًا في `OnValidate()` إذا كان `VillageDefinition.Id` فارغًا.
- **الأنواع المعرفة:** `public sealed class WorldDefinition : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك الحقل العام `Settings` (`WorldSettings`)؛ يقرأ ويعدّل `Villages[i].Id` داخل `OnValidate()`.
- **الاعتماديات:** `WorldClockClimate.cs` (`WorldSettings`, `VillageDefinition`). **تعتمد عليه:** `WorldFoundationRunner`, `VillageEnvironment`, `WorldDefinitionEditor`, `PrototypePlaygroundBuilder`.
- **متى وكيف يُستدعى:** تستدعي Unity الدالة `OnValidate()` في المحرر عند التعديل؛ ويُقرأ `Settings` في `WorldFoundationRunner.Awake()` (و`VillageEnvironment.EnsureBootstrap()`).
- **أثر تعطيله/حذفه:** تتوقف تهيئة العالم (`WorldFoundationRunner` يفتقد `Definition`) وينكسر بناء المحرر.
- **حالة الاستخدام الفعلية:** **نشط** عبر `Assets/_Project/Foundation/WorldDefinition.asset` (`V_Proto_01..10`).

### 11. `Assets/_Project/Foundation/Runtime/VillageSceneDefinition.cs` (26 سطرًا)
- **الهدف والمسؤولية الفعلية:** ربط `VillageId` بمشهد `.unity` (`SceneAsset` في المحرر $\rightarrow$ `ScenePath` مخفي للبناء عبر الخاصية `Path`).
- **الأنواع المعرفة:** `public sealed class VillageSceneDefinition : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `VillageId`, `ScenePath`، وفي `#if UNITY_EDITOR` يمتلك `Scene` (`SceneAsset`)؛ يحدّث `ScenePath` في `OnValidate()` أو عند طلب `Path` إذا كان فارغًا فقط.
- **الاعتماديات:** `UnityEngine` (+ `UnityEditor` داخل `#if UNITY_EDITOR`). **تعتمد عليه:** `VillageSceneRouter`, `VillageEnvironment`, `VillageNavigationData`, `ResourceSiteAuthoring`, `SurvivorView`, `SurvivalResourceView`, `FoundationSceneEditors`, `WorldNavigationBaker`, `PrototypePlaygroundBuilder`, `SandyanLevelBuilder`.
- **متى وكيف يُستدعى:** يُقرأ عند إقلاع المشاهد والانتقال (`VillageSceneRouter.Transition`) وفي محرر المفتش وأدوات الخبز.
- **أثر تعطيله/حذفه:** ينهار توجيه المشاهد وربط المواطن والموارد بها.
- **حالة الاستخدام الفعلية:** **نشط** عبر `Villages/Proto_01..10.asset`؛ أما `Sandyan.asset` (`V_Sandyan`) فيتيم غير مربوط.

### 12. `Assets/_Project/Foundation/Runtime/ClothingProfile.cs` (42 سطرًا)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` لتعريف قطعة/طقم ملابس بمواصفات العزل الحراري ومقاومة البلل واللون لتغذية `SurvivorProfile`.
- **الأنواع المعرفة:** `public sealed class ClothingProfile : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `ItemName`, `Description`, `Insulation`, `Waterproofing`, `ClothingTint`؛ دالة `Validate()` تتحقق من النطاقات قراءةً فقط.
- **الاعتماديات:** `SurvivalModels.cs` (`SurvivorTraits.Range`). **تعتمد عليه:** `SurvivorProfile`, `SurvivalEditors` (`ClothingProfileEditor`).
- **متى وكيف يُستدعى:** يُستدعى `Validate()` من `ClothingProfileEditor`، وتُنسخ قيمه عبر `SurvivorProfile.SyncClothing()`.
- **أثر تعطيله/حذفه:** تفشل ترجمة `SurvivorProfile` ومحرر الملابس (`SurvivalEditors`), دون أثر على `ModularCharacterView`.
- **حالة الاستخدام الفعلية:** **يتيم فعليًا** (`5` أصول محفوظة في `Population/Clothing/`، لكن `ClothingTint` غير مقروءة أصلًا، ولا توجد أصول `SurvivorProfile` تستخدمها حاليًا).

### 13. `Assets/_Project/Foundation/Runtime/SurvivorProfile.cs` (25 سطرًا)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` يمثل قالب شخصية محاكاة واحدة (`Traits` + لون التسمية + `EquippedClothing`) مع مزامنة خصائص الملابس في `OnValidate()` / `SyncClothing()`.
- **الأنواع المعرفة:** `public sealed class SurvivorProfile : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Traits` (`SurvivorTraits`), `Colour` (`Color`), `EquippedClothing` (`ClothingProfile`)؛ يقرأ `EquippedClothing` وينسخ `Insulation`/`Waterproofing` إلى `Traits`.
- **الاعتماديات:** `SurvivalModels.cs` (`SurvivorTraits`), `ClothingProfile`. **تعتمد عليه:** `SurvivalExperiment`, `VillageEnvironment`, `SurvivorView`, `BuildingAuthoring`, `SurvivalEditors` (`SurvivorProfileEditor`), `WorldNavigationBaker`.
- **متى وكيف يُستدعى:** يُنسخ في `OnValidate()` أو عند تغيير الملابس بالـ Inspector، ويُقرأ في `SurvivalExperiment.Create()` و`SurvivorView` و`BuildingAuthoring`.
- **أثر تعطيله/حذفه:** ينهار تجميع `SurvivalExperiment` و`SurvivorView` وأدوات التأليف.
- **حالة الاستخدام الفعلية:** **غير مستخدم حاليًا في الأصول** (`0` ملفات في `Population/Profiles/`, و`Profiles: []` في `SurvivalExperiment.asset`).

### 14. `Assets/_Project/Foundation/Runtime/VillageNavigationData.cs` (10 أسطر)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` لتخزين شبكة الملاحة المخبوزة `NavigationGrid` الخاصة بقرية محددة لاستخدامها عند إنشاء المحاكاة.
- **الأنواع المعرفة:** `public sealed class VillageNavigationData : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Village` (`VillageSceneDefinition`) و`Grid` (`NavigationGrid`)؛ يُكتب من `WorldNavigationBaker` ويُقرأ بالمرجع (دون `.Copy()`!) في `SurvivalExperiment.Create()`.
- **الاعتماديات:** `VillageSceneDefinition`, `CrowdNavigation.cs` (`NavigationGrid`). **تعتمد عليه:** `SurvivalExperiment`, `VillageNavigationAuthoring`, `WorldNavigationBaker`.
- **متى وكيف يُستدعى:** عند الخبز عبر `WorldNavigationBaker.Bake()` وعند إنشاء المحاكاة في `SurvivalExperiment.Create()`.
- **أثر تعطيله/حذفه:** يفشل تجميع `SurvivalExperiment` و`WorldNavigationBaker`.
- **حالة الاستخدام الفعلية:** **غير مستخدم حاليًا** (`0` ملفات في `Population/Navigation/`، و`Navigation: []` في `SurvivalExperiment.asset`).

### 15. `Assets/_Project/Foundation/Runtime/SurvivalExperiment.cs` (150 سطرًا)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` يجمع قواعد المحاكاة والملفات والمواطن وشبكات الملاحة، ويعمل كمصنع `Create(WorldClockClimate)` لبناء `SurvivalSimulation` وتهيئة إعدادات `500` ساكن.
- **الأنواع المعرفة:** `public sealed class SurvivalExperiment : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Rules` (`SurvivalRules`), `Profiles` (`SurvivorProfile[]`), `Habitats` (`HabitatDefinition[]`), `Navigation` (`VillageNavigationData[]`), `Enable500Benchmark`؛ دالة `Apply500BenchmarkConfiguration()` **تعدّل المصفوفة `Habitats` مباشرة على أصل الـ ScriptableObject**.
- **الاعتماديات:** `SurvivalModels.cs`, `WorldClockClimate.cs`, `SurvivalSimulation.cs`, `SurvivorProfile`, `VillageNavigationData`. **تعتمد عليه:** `WorldFoundationRunner`, `VillageEnvironment`, `CharacterSelectionModal`, `WorldNavigationBaker`, `SurvivalEditors`.
- **متى وكيف يُستدعى:** يُقرأ ويُنفّذ `Create()` في `WorldFoundationRunner.Awake()` (أو `EnsureBootstrap`)، و`Apply500BenchmarkConfiguration()` يدويًا من قائمة `World Foundation/Apply 500 Residents Benchmark`.
- **أثر تعطيله/حذفه:** تتوقف تهيئة محاكاة البقاء كليًا.
- **حالة الاستخدام الفعلية:** **نشط عبر `SurvivalExperiment.asset`، لكنه بحالة `Omar` الفارغة** (`Profiles: []`, `Placements: []`) مما يفعّل المسار الاحتياطي (10 مواطن فارغة).

### 16. `Assets/_Project/Foundation/Runtime/DialogueLexicon.cs` (283 سطرًا)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` لقوالب صياغة سجلات الأحداث الاجتماعية (`SocialEvent`) إلى نصوص وصفية قابلة للقراءة عبر `Compose()`.
- **الأنواع المعرفة:** `public sealed class DialogueLexicon : ScriptableObject` (وقوالبه التسلسلية الداخلية للأنماط والمصادر).
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك قوائم قوالب النصوص (`Patterns` وغيرها لنهايات الشائعات ومؤهلات الإدراك `Witnessed`/`Hearsay`/`Inferred`)؛ يملؤها بـ `SetDefaults()`، وتقرأ `Compose()` من `SurvivalSimulation` لترجمة الرموز داخل `lock (buffer)`.
- **الاعتماديات:** `SocialModels.cs`, `SurvivalSimulation.cs`, `System.Threading`. **تعتمد عليه:** `SocialJournalHud`.
- **متى وكيف يُستدعى:** يُستدعى `Compose()` كلما حدث `SocialJournalHud` قائمة الأحداث؛ و`SetDefaults()` عند التهيئة أو فحص الأصناف.
- **أثر تعطيله/حذفه:** تفشل ترجمة سجل `SocialJournalHud` وينكسر تجميعه.
- **حالة الاستخدام الفعلية:** **نشط** عبر `DialogueLexicon.asset` (يغطي الأنماط `0..26` فقط من `39` قيمة في `SocialEventKind`؛ و`SetDefaults()` تغطي `0..33` فقط).

### 17. `Assets/_Project/Foundation/Runtime/ModularWardrobeCatalog.cs` (122 سطرًا)
- **الهدف والمسؤولية الفعلية:** `ScriptableObject` يمثّل فهرسًا مركزيًا لقطع الملابس والأقنعة وخصائص الإخفاء عبر 8 خانات قياسية.
- **الأنواع المعرفة:** `public enum CharacterWardrobeSlot : byte` (`Headgear`, `Hair`, `EyewearAndMasks`, `Top`, `Outerwear`, `Bottom`, `Footwear`, `FullOutfit`)، `public sealed class WardrobeItemDefinition`، `public sealed class ModularWardrobeCatalog : ScriptableObject`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك القائمة `Items` (`List<WardrobeItemDefinition>`)؛ يوفر دوال قراءة فقط `GetItem()` و`GetSlotCount()`.
- **الاعتماديات:** `UnityEngine` فقط (0 اعتماديات على `Kernel`). **تعتمد عليه:** `ModularCharacterView`, `ModularCharacterViewEditor`, `CharacterSetupBuilder`, `PrototypePlaygroundBuilder`.
- **متى وكيف يُستدعى:** عند بناء الـ Prefabs والمشاهد في المحرر، وعند استدعاء `ModularCharacterView.ApplyDNA()` / `Awake`.
- **أثر تعطيله/حذفه:** تتوقف أنظمة الملابس وتخصيص المظهر في `ModularCharacterView` وأدوات البناء.
- **حالة الاستخدام الفعلية:** **نشط** عبر `Assets/_Project/Prefabs/Authoring/ModularWardrobeCatalog.asset` (`15` عنصرًا، وكل `CoverageMask` فيها فارغ `null`).

### 18. `Assets/_Project/Foundation/Runtime/ProtoVillageProfile.cs` (19 سطرًا)
- **الهدف والمسؤولية الفعلية:** `MonoBehaviour` لتخزين بيانات وصفية نصية ورقمية للقرية الرمادية (`Biome`, `Economy`, `Faction`, `Prosperity`, `Defense`, `ResidentCount`) في Inspector.
- **الأنواع المعرفة:** `public sealed class ProtoVillageProfile : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك حقول العرض `VillageIndex`, `VillageName`, `BiomeType`, `EconomyFocus`, `FactionName`, `Prosperity`, `DefenseLevel`, `ResidentCount`؛ لا يقرأ ولا يعدّل أي بيانات تشغيلية.
- **الاعتماديات:** لا يعتمد على أي ملف في المشروع (`UnityEngine` فقط). **تعتمد عليه:** فقط `PrototypePlaygroundBuilder.cs:274-282` (كتابة قيم عند توليد المشاهد).
- **متى وكيف يُستدعى:** لا يُستدعى في أي `Awake`/`Start`/`Update` أو أي استعلام تشغيل (`0` قارئين).
- **أثر تعطيله/حذفه:** تتعطل خطوة كتابة الحقول في `PrototypePlaygroundBuilder` فقط، ولا يتأثر أي تشغيل فعلي.
- **حالة الاستخدام الفعلية:** **ميت وظيفيًا (Write-Only)** — موجود على `VillageEnvironment` في `Proto_01..10.unity` و`Greybox_Playground.unity` كزينة بيانات فقط.

### 19. `Assets/_Project/Foundation/Runtime/VillageNavigationAuthoring.cs` (13 سطرًا)
- **الهدف والمسؤولية الفعلية:** `MonoBehaviour` يوضع على `VillageEnvironment` لتحديد دقة الشبكة (`CellSize`) ونصف قطر العميل (`ResidentRadius`) قبل الخبز، مع رسم `Gizmos` للمربعات المشيّة.
- **الأنواع المعرفة:** `public sealed class VillageNavigationAuthoring : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `CellSize`, `ResidentRadius`, `Data` (`VillageNavigationData`)؛ يقرأ `Data.Grid` لرسم `Gizmos` في المحرر فقط.
- **الاعتماديات:** `VillageNavigationData` (+ `NavigationGrid` في `Kernel`). **تعتمد عليه:** `WorldNavigationBaker.cs:35, 75, 353` فقط.
- **متى وكيف يُستدعى:** عبر `OnDrawGizmosSelected()` / `OnDrawGizmos()` في نافذة Scene، وعند استدعاء `WorldNavigationBaker.Bake()`.
- **أثر تعطيله/حذفه:** ينهار تجميع `WorldNavigationBaker` وأزرار خبز الملاحة.
- **حالة الاستخدام الفعلية:** **غير متواجد في أي مشهد حاليًا** (ولكنه ينضاف برمجيًا لو نُفّذ `WorldNavigationBaker.Bake`).

---

## المستوى 3: التنسيق، المشاهد، الإقلاع، والحفظ (`Runtime Orchestration`)

### 20. `Assets/_Project/Foundation/Runtime/WorldFoundationRunner.cs` (114 سطرًا)
- **الهدف والمسؤولية الفعلية:** جذر التركيب والتشغيل الزمني للمحاكاة (`[DefaultExecutionOrder(-1000)]`)؛ ينشئ `World` و`Survival` في `Awake()`, يضيف `FactionTerritoryView` ويهيئ الواجهات في `Start()`, ويضبط تقدم الزمن بميزانية CPU في `Update()`.
- **الأنواع المعرفة:** `public sealed class WorldFoundationRunner : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Definition`, `Experiment`, `EnableStoryQuests`, `Enable500Benchmark` (ميت)، `Speed`, `MaxGameMinutesPerFrame`, `MaxSurvivalTicksPerFrame`, `SimulationBudgetMilliseconds` (6ms)، `MaxVillageLagTicks` (2)، `World`, `Survival`, `EffectiveSpeed`, `Paused`, `TransitionInProgress`, `HoursObserved`, `DaysObserved`, `WeatherChangesObserved`, و`tickCostMilliseconds` (EMA)؛ يحدّث `World` و`Survival`.
- **الاعتماديات:** `WorldDefinition`, `SurvivalExperiment`, `WorldClockClimate`, `SurvivalSimulation`, `FactionTerritoryView`, `VillageEnvironment`. **تعتمد عليه:** معظم طبقة `Runtime` والاختبارات الحية و`WorldFoundationRunnerEditor`.
- **متى وكيف يُستدعى:** تلقائيًا عبر Unity Lifecycle (`Awake`, `Start`, `Update` بترتيب `-1000`)؛ ويستجيب لأحداث الساعة/اليوم/الطقس.
- **أثر تعطيله/حذفه:** تتعطل المحاكاة والساعة والـ HUDs بالكامل.
- **حالة الاستخدام الفعلية:** **نشط وأساسي في `WorldFoundation.unity`** (`Enable500Benchmark` عليه غير مقروء إطلاقًا).

### 21. `Assets/_Project/Foundation/Runtime/VillageCamera.cs` (151 سطرًا)
- **الهدف والمسؤولية الفعلية:** كاميرا الأيزومتريك المتحكم بها بالماوس واللوحة: تحريك حر (`WASD`/أسهم)، تتبع هدف حي (`TrackingTarget`), تدوير متدرج `Q/E` بـ 45°، تقريب بالعجلة، وتقييد الإحداثيات ضمن `PlayableBounds`.
- **الأنواع المعرفة:** `public sealed class VillageCamera : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Environment`, `TrackingTarget`, `focus`, `distance`, `currentYaw/targetYaw` وإعدادات الزوايا/التقريب؛ يقرأ `InputSystem`, `EventSystem`, و`SurvivorView.HasActiveInteractionPrompt`، ويعدّل `Camera.transform` و`cullingMask` و`fieldOfView`.
- **الاعتماديات:** `VillageEnvironment`, `SurvivorView`, `Unity.InputSystem`, `EventSystem`. **تعتمد عليه:** `VillageSceneRouter`, `PlayerCharacterController`, `PlayerSquadHud`, `CharacterSelectionModal`, `SurvivorView`.
- **متى وكيف يُستدعى:** `Bind()` و`SetTrackingTarget()` من `VillageSceneRouter`/`PlayerCharacterController`/`SurvivorView`، و`LateUpdate()` كل إطار في Unity.
- **أثر تعطيله/حذفه:** تتوقف الكاميرا والتتبع وقمع عرض خريطة العالم أو رؤية القرى.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`**؛ وموجود في `Greybox_Playground.unity` لكنه عاطل هناك لبقاء `Environment == null` (`LateUpdate` تخرج فورًا).

### 22. `Assets/_Project/Foundation/Runtime/VillageEnvironment.cs` (522 سطرًا)
- **الهدف والمسؤولية الفعلية:** تعريف بيئة القرية المحلية (`Definition`, `PlayableBounds`, `Sun`, إعدادات الكاميرا)، الإقلاع البديل عند فتح قرية منفردة (`EnsureBootstrap`), توليد الكبسولات ومزامنتها، إنشاء الـ `Canvas`/`EventSystem` و3 HUDs، عرض السماء/الضباب/المطر (`Present`), وتنظيف المشهد (`PurgeAllVisualEntities`).
- **الأنواع المعرفة:** `public sealed class VillageEnvironment : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Definition`, `Sun`, `CameraAngles`, `CameraDistance`, `CameraFieldOfView`, `PlayableBounds`، وكائنات الإضاءة/السماء/المطر المولّدة؛ يقرأ `WorldFoundationRunner` و`SurvivalSimulation` ويعدّل `RenderSettings` و`World.SelectedVillage` عند البوتستراب ويولّد مثيلات `SurvivorView` والـ UI.
- **الاعتماديات:** `WorldFoundationRunner`, `SurvivalExperiment`, `SurvivorView`, `CharacterSelectionModal`, `PlayerSquadHud`, `WorldTravelersHud`, `SocialJournalHud`, `FactionTerritoryView`, `InputSystemUIInputModule` (+ `AssetDatabase` في المحرر). **تعتمد عليه:** `WorldFoundationRunner.Start()`, `VillageSceneRouter`, `VillageCamera`, `BuildingAuthoring`, `SandyanLevelBuilder`, `PrototypePlaygroundBuilder`, `WorldNavigationBaker`, `SurvivalEditors`.
- **متى وكيف يُستدعى:** `Awake()` عند فتح قرية، `EnsureCanvasAndEventSystem()` في `Runner.Start()`, `Update()` كل إطار، و`Present()` مرتين كل إطار (عبره وعبر `Router`).
- **أثر تعطيله/حذفه:** تتوقف إدارة حدود القرى وتوليد الكبسولات وواجهة الاختيار/الفرقة/المسافرين وبوتستراب المحرر.
- **حالة الاستخدام الفعلية:** **نشط في `Proto_01..10.unity`, `Sandyan.unity`, `WorldFoundation.unity`**؛ جزء `EnsureCohortSpawned` لا يولّد شخصيات حاليًا بسبب خلو `SurvivalExperiment.asset`، ومساره `#else` في Player مكسور لخلو `Assets/Resources`.

### 23. `Assets/_Project/Foundation/Runtime/VillageSceneRouter.cs` (186 سطرًا)
- **الهدف والمسؤولية الفعلية:** تحميل وتفريغ مشاهد القرى إضافيًا (`LoadSceneMode.Additive`)، مزامنة `World.SelectVillage`, تصريف نبضات القرية قبل الدخول، إدارة `SinglePlayer`, إظهار/إخفاء خريطة الأساس، واستدعاء `Environment.Present` في `Update()`.
- **الأنواع المعرفة:** `public sealed class VillageSceneRouter : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, `CameraRig`, `Villages` (`VillageSceneDefinition[]`), `SinglePlayer`, `AutoEnterFirstVillage`, `PlayerHomeVillageIndex`, `CurrentVillage`, `Busy`, `Error`, `Environment`, و`playerSavedPos/Rot` (مكسور لأن `CurrentVillage` يُصفّر قبل الحفظ)؛ يعدّل `World.SelectedVillage`, المشاهد المحملة، وموضع `SinglePlayer`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageCamera`, `VillageSceneDefinition`, `VillageEnvironment`, `SceneManager` (+ `EditorBuildSettings`/`AssetDatabase` في المحرر). **تعتمد عليه:** `FoundationHud`, `SocialJournalHud`, `FactionTerritoryView`, `TacticalNoiseRenderer`, `WorldNavigationBaker`, `PrototypePlaygroundBuilder`, اختبارات.
- **متى وكيف يُستدعى:** `Awake()` و`Start()` و`Update()` كل إطار، و`Enter(index)` عند ضغط زر قرية في `FoundationHud`؛ أما `TravelThroughGateToVillage()` فبلا مستدعين.
- **أثر تعطيله/حذفه:** ينقطع الانتقال بين القرى ولا تفتح أي قرية من الخريطة.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`** (`AutoEnterFirstVillage = 0`)؛ سيُعطل في أي Standalone Build لأن المشاهد تحقن عبر `#if UNITY_EDITOR` فقط.

### 24. `Assets/_Project/Foundation/Runtime/FoundationPersistence.cs` (51 سطرًا)
- **الهدف والمسؤولية الفعلية:** تسلسل واستعادة حالة العالم والمحاكاة (`PopulationWorldSave`) بصيغة JSON ذريًا (`.tmp` + `.bak`) في `Application.persistentDataPath` مع فحص مزدوج قبل تطبيق أي تعديل.
- **الأنواع المعرفة:** `public sealed class PopulationWorldSave` (`Version = 5`, `FoundationSave World`, `SurvivalSnapshot Population`)، `public sealed class FoundationPersistence : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner` وخاصية `Status` ومسار الملف؛ يقرأ اللقطة من `World.CaptureSave()` و`Survival.CaptureSave()` (ما يجبر `Survival.Update(true)`) ويكتب/يستعيد حالة العالم.
- **الاعتماديات:** `WorldFoundationRunner`, `WorldClockClimate`, `SurvivalSimulation`, `Newtonsoft.Json`, `System.IO`. **تعتمد عليه:** `FoundationHud`, أزرار الحفظ/الاستعادة في `WorldFoundation.unity`, `SocialLiveChecks`, `SurvivalLiveChecks`.
- **متى وكيف يُستدعى:** يدويًا عبر نقر أزرار Save/Load المرتبطة بـ `SaveWorld()` و`LoadWorld()`.
- **أثر تعطيله/حذفه:** يتوقف حفظ اللعبة واستعادتها، رغم وجود `FoundationHud` (يقرأ `Persistence.Status`).
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`** (لكنه يجمّد الخيط الرئيسي أثناء الحفظ ولا يُخطِر الـ Views/HUDs بعد التحميل).

### 25. `Assets/_Project/Foundation/Runtime/link.xml` (26 سطرًا)
- **الهدف والمسؤولية الفعلية:** ملف XML لإعدادات الـ Linker يمنع `IL2CPP Managed Stripping` من حذف أنواع الحفظ المستخدمة بالتسلسل العاكس عبر `Newtonsoft.Json`.
- **الأنواع المحمية / المفقودة:** يحمي حاليًا `17` نوعًا في `WorldFoundation.Kernel` + `PopulationWorldSave`؛ **ويغفل `17+` نوعًا متداخلًا في `SurvivalSnapshot`** (`FactionState`, `TerritoryNodeRecord`, `WaterSourceSiteRecord`, `AgriculturalPlotRecord`, `FaunaStateRecord`, `BuildingOwnershipState`, `CoOwnerRecord`, `NoiseEvent`, `CausalQuestNode`, `PlayerSquadState`, `PlayerSquadInventory`, `SquadMember`, `ShadowActionRecord`, `WorldTransitState`, `TravelerRecord`, `TradeCargo`, `TacticalSkillRecord`).
- **الاعتماديات:** لا شيء (إعداد Unity Linker). **يعتمد عليه:** عملية بناء IL2CPP + `FoundationPersistence`.
- **متى وكيف يُستدعى:** تلقائيًا أثناء خطوة ربط الأكواد (`IL2CPP`) عند بناء المشروع.
- **أثر تعطيله/حذفه:** فشل `JsonConvert` في النسخ المترجمة IL2CPP بسبب حذف الأنواع/البواني غير المستدعاة مباشرًة.
- **حالة الاستخدام الفعلية:** **نشط لكنه ناقص بشدة** أمام توسعة `SurvivalSnapshot v7`.

---

## المستوى 4: التمثيل المرئي، التأليف الميداني، المتحكمات، والمظللات (`Views, Authoring, Controllers & Shaders`)

### 26. `Assets/_Project/Foundation/Runtime/ResourceSiteAuthoring.cs` (25 سطرًا)
- **الهدف والمسؤولية الفعلية:** مكون تأليف لموضع مورد في المشهد (`ResourceSiteDefinition`) يتحكم بإخفاء/إظهار مجسماته (`Visuals`) حسب اكتشاف السكان له، ويعرض اسمه ومخزونه الحي فوقه (`TextMesh`).
- **الأنواع المعرفة:** `public sealed class ResourceSiteAuthoring : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Village`, `Definition` (`ResourceSiteDefinition`), `HideUntilDiscovered`, `Visuals`, `Label`; يقرأ مخزون واكتشاف المورد من `SurvivalSimulation` ويحدّث `Visuals.SetActive` و`Label.text` بتواتر `2.5 Hz`.
- **الاعتماديات:** `VillageSceneDefinition`, `WorldFoundationRunner`, `SurvivalSimulation`, `SocialModels.cs`. **تعتمد عليه:** `WorldNavigationBaker`, `SandyanLevelBuilder`, `AuthoringPrefabGenerator`, `SocialLiveChecks`, `SocialSceneAudit`.
- **متى وكيف يُستدعى:** يُقرأ عند الخبز في `WorldNavigationBaker.BakeResources()`، ويدير عرضه كل `0.4s` في `Update()`؛ يرمي `NullReferenceException` إذا أعادت `SurvivalSimulation.ResourceDefinition` قيمة `null`.
- **أثر تعطيله/حذفه:** تفشل أدوات الخبز وPrefabs الآبار والأشجار المثمرة وتوليد `Sandyan` والفحوصات الحية.
- **حالة الاستخدام الفعلية:** **مستخدم فقط في `Sandyan.unity`** (`Prefab_FruitTree`, `Prefab_WaterWell`, و`3` قطع في المشهد)؛ وغائب كليًا عن `Proto_01..10.unity`.

### 27. `Assets/_Project/Foundation/Runtime/BuildingAuthoring.cs` (191 سطرًا)
- **الهدف والمسؤولية الفعلية:** تعريف نوع المبنى وخصائصه الحرارية والتخزينية والملكية الفردية/المشتركة على المباني المؤلفة، وعرض مخزون المستودع أو منزل المالك الفردي عبر `TextMesh` (`2 Hz`).
- **الأنواع المعرفة:** `public enum BuildingKind` (`House`, `Camp`, `RoughGround`, `CommunalWarehouse`, `MarketBazaar`)، `public sealed class BuildingAuthoring : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Kind`, `FoodStorageCapacity`, `WaterStorageCapacity`, `ColdInsulation`, `HeatShade`, `WeatherExposure`, `Owner` (`SurvivorProfile`), `CoOwners`; يقرأ `SurvivalSimulation` و`VillageEnvironment` لتحديث `TextMesh` فقط، بينما لا تُحفظ خصائصه الحرارية ولا `CoOwners` ديناميكيًا لكل مبنى في النواة.
- **الاعتماديات:** `SurvivorProfile`, `WorldFoundationRunner`, `VillageEnvironment`. **تعتمد عليه:** `SocialJournalHud` (الانتقاء ثلاثي الأبعاد), `WorldNavigationBaker.BakeBuildings`, `SandyanLevelBuilder`, `AuthoringPrefabGenerator`, `SurvivalEditors` (`BuildingAuthoringEditor`).
- **متى وكيف يُستدعى:** يُستدعى `BakeBuildings()` عند الخبز لحساب أعداد `VacantHouses`/`VacantCamps` وإحداثيات المستودع/السوق فقط؛ ويحدّث نصه كل `0.5s` في `Update()` (مع خطر NRE إذا `Owner.Traits == null` عند `L157`).
- **أثر تعطيله/حذفه:** تفشل Prefabs المباني الأربعة ومشاهد `Sandyan` و`SocialJournalHud` وأدوات الخبز.
- **حالة الاستخدام الفعلية:** **مستخدم فقط في `Sandyan.unity`** و4 Prefabs؛ غائب عن `Proto_01..10.unity`؛ ويتجاهل `MarketBazaar` و`CoOwners` في عرضه.

### 28. `Assets/_Project/Foundation/Runtime/RegionalEconomyAuthoring.cs` (101 سطرًا)
- **الهدف والمسؤولية الفعلية:** مكون صُمم نظريًا لتعريف وفرة الموارد والأسعار الأساسية للتخصص الإقليمي للقرية، لكنه فعليًا يقرأ الأسعار والأرصدة من `SurvivalSimulation` ويعرضها بالـ Inspector (`2 Hz`) فقط.
- **الأنواع المعرفة:** `public sealed class RegionalEconomyAuthoring : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `VillageId`, `RegionName`, `PrimaryExport`, `PrimaryDeficit`, `WaterAbundance`, `FoodAbundance`, `CoinAbundance`, `BaseFoodPriceCoins`, `BaseWaterPriceCoins`; يقرأ `Runner.Survival` للعرض بالـ Inspector دون تغذية النواة بأي معامل.
- **الاعتماديات:** `WorldFoundationRunner`, `SurvivalSimulation`. **تعتمد عليه:** `SurvivalEditors.cs:210` (`RegionalEconomyAuthoringEditor`) فقط.
- **متى وكيف يُستدعى:** لو وُضع في مشهد يُستدعى `Update()` كل `0.5s`؛ حاليًا له `0` مثيلات.
- **أثر تعطيله/حذفه:** لا يتأثر أي تشغيل للمحاكاة أو أي مشهد (يلزم فقط حذف محرره من `SurvivalEditors.cs`).
- **حالة الاستخدام الفعلية:** **مهجور / غير مستخدم في أي مشهد أو Prefab** (تدفق بيانات عكسي صوري فقط).

### 29. `Assets/_Project/Foundation/Runtime/SurvivalResourceView.cs` (19 سطرًا)
- **الهدف والمسؤولية الفعلية:** لافتة `TextMesh` قديمة وبسيطة لعرض إجمالي `HabitatState.Food` و`Water` داخل قرية.
- **الأنواع المعرفة:** `public sealed class SurvivalResourceView : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك مرجع `Village` (`VillageSceneDefinition`)؛ يقرأ `HabitatState` ويكتب إلى `TextMesh`، ويرمي `NullReferenceException` إن كان `Village == null`.
- **الاعتماديات:** `VillageSceneDefinition`, `WorldFoundationRunner`, `SurvivalSimulation`. **تعتمد عليه:** لا أحد (`0` مراجع أو مثيلات).
- **متى وكيف يُستدعى:** لا يُستدعى أو يُنشأ في أي مكان بالمشروع حاليًا.
- **أثر تعطيله/حذفه:** **لا يوجد أي أثر** (كود ميت بالكامل).
- **حالة الاستخدام الفعلية:** **ميت / مهجور تمامًا (0 مستدعين أو مثيلات)**.

### 30. `Assets/_Project/Foundation/Runtime/VisionConeView.cs` (202 سطرًا)
- **الهدف والمسؤولية الفعلية:** جدولة `64` شعاع `RaycastCommand` متوازيًا عبر Unity Job System وبناء شبكة مثلثات مخروط رؤية ديناميكي (`coneMesh`) ملوّن حسب `GuardAlertState`, مع استطلاع مفتاح `[Tab]` للتسليط.
- **الأنواع المعرفة:** `public sealed class VisionConeView : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `BoundSurvivor`, `FOV` (80°), `MaxDistance` (16m), `NearDistance` (6m), `RayCount` (64), `AlertState`, `IsHighlighted`, `RaycastLayers`, `NativeArray<RaycastCommand>`, `NativeArray<RaycastHit>`, `JobHandle`, `coneMesh`, `vertices`, `triangles`, `colors`, `propBlock`؛ يقرأ `BoundSurvivor.State` و`Keyboard.current` ويعدّل `coneMesh` ومادة `MeshRenderer` (مع تسريب `Material` إن أُعيد إنشاؤه).
- **الاعتماديات:** `SurvivorView`, `SurvivalModels.cs`, `Unity.Jobs`, `Unity.Collections`, `Unity.InputSystem`. **تعتمد عليه:** `SurvivorView.EnsureVisionCone()`.
- **متى وكيف يُستدعى:** يُنشأ عند حاجة `SurvivorView`، ويجدول الـ Job في `Update()` ويكمله ويرفع الشبكة في `LateUpdate()`، ويحرر `NativeArray` في `OnDestroy()`.
- **أثر تعطيله/حذفه:** تتوقف مخاريط الرؤية البصرية لـ `SurvivorView` وينكسر تجميعه.
- **حالة الاستخدام الفعلية:** **مرتبط وظيفيًا بـ `SurvivorView`** (خامل حاليًا عند غياب `SurvivorView`، ومفتاح `[Tab]` فيه يتصادم مع `PlayerSquadHud`).

### 31. `Assets/_Project/Foundation/Runtime/TacticalNoiseRenderer.cs` (166 سطرًا)
- **الهدف والمسؤولية الفعلية:** مجمع كائنات من `16` `LineRenderer` لرسم حلقات موجات صوتية متوسعة ومتلاشية من مخزن `HabitatState.NoiseEvents` أو عبر `EmitVisualPing()`.
- **الأنواع المعرفة:** `public sealed class TacticalNoiseRenderer : MonoBehaviour` وداخله `struct ActiveRing`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, `Router`, `rings[16]`, `linePool[16]`, `pointBuffer[33]`, `unitCircle`, `lastProcessedNoiseHead`؛ يقرأ `HabitatState.NoiseEvents` الدائري ويحدّث مواضع وألوان `LineRenderer`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneRouter`, `SurvivalModels.cs` (`HabitatState`). **تعتمد عليه:** فقط `SocialJournalHud.cs:316` عبر `FindAnyObjectByType<TacticalNoiseRenderer>()` اختياريًّا.
- **متى وكيف يُستدعى:** لو وُجد في مشهد يعمل في `Awake()` و`Update()`؛ لكنه **لا يُضاف في أي مشهد أو عبر الكود**.
- **أثر تعطيله/حذفه:** لا يتأثر التشغيل الفعلي راهنًا لغيابه الكلي؛ وعند تفعيله يتيح رسم الحلقات (بشرط إصلاح شفافية `URP/Unlit` وتسرب الـ 16 مادة وتصفير `head` عند تغيير القرية).
- **حالة الاستخدام الفعلية:** **غير مضاف في أي مشهد أو مُنشأ برمجيًا (ميت في التشغيل الفعلي)**.

### 32. `Assets/_Project/Foundation/Runtime/SurvivorView.cs` (809 أسطر)
- **الهدف والمسؤولية الفعلية:** الممثل المرئي لكبسولة الساكن (`SurvivorState`): تحديث الموضع والدوران عبر استيفاء `MotionTrail` والملصق النصي (`2 Hz`)، إدارة التملك `PossessAvatar`، إدخال اللاعب (`WASD`/`Shift`/وضعيات `C`/`X`)، قيادة تشكيل المرافقين، وكشف التفاعل القريب `[E]` مع المهام ونهب المستودع والجنازة.
- **الأنواع المعرفة:** `public sealed class SurvivorView : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Profile`, `Village`, `Home`, `WaterAccess`, `FoodAccess`, `Body`, `BodyRenderer`, `Label`, `ResidentSlot`, `state`, وخصائص ساكنة `AllViews`, `PossessedAvatar`, `ActiveInteractionTarget*`, `HasActiveInteractionPrompt`؛ **يخالف الفصل بتعديل `state.Stamina`, `state.Posture`, `state.IsPossessed`, `state.X/Z` وبث ضجيج `EmitNoise` كل إطار عند الركض**.
- **الاعتماديات:** `WorldFoundationRunner`, `SurvivalSimulation`, `SurvivorProfile`, `VillageSceneDefinition`, `MotionTrail`, `VisionConeView`, `VillageCamera`, `SocialJournalHud`, `Unity.InputSystem`. **تعتمد عليه:** `VillageEnvironment`, `VisionConeView`, `SocialJournalHud`, `PlayerSquadHud`, `CharacterSelectionModal`, `VillageCamera`, `FactionTerritoryAuthoring`, `SurvivalEditors`, `WorldNavigationBaker`, `Tests`.
- **متى وكيف يُستدعى:** يُولّد في `VillageEnvironment.EnsureCohortSpawned()` (أو يُؤلّف بالمشهد)، ويحدّث حالته وإدخاله كل إطار في `Update()` ويشترك بـ `SurvivalSimulation.MotionSampled`.
- **أثر تعطيله/حذفه:** ينهار خط الكبسولات بأكمله وشاشات الاختيار والفرقة والتفاعل والكاميرا (`HasActiveInteractionPrompt`).
- **حالة الاستخدام الفعلية:** **عنصر محوري في خط المحاكاة** (لكن مثيلاته الحية `0` حاليًا في `Proto_01..10` بسبب فراغ `SurvivalExperiment.asset`؛ وفحصه للنهب يقيس لـ `MarketX/Z` بدل `WarehouseX/Z`).

### 33. `Assets/_Project/Foundation/Runtime/FactionTerritoryAuthoring.cs` (965 سطرًا)
- **الهدف والمسؤولية الفعلية:** أداة ومُصيّر مضلعات الأراضي والمسطحات المائية والحقول (`[ExecuteAlways]`) عبر تقطيع المضلعات `EarClipping`, وبناء `MeshFilter` و`LineRenderer`، وتوفير سجل ساكن `ActiveTerritoryZones` واستعلام ارتفاع الأرض `GetTerrainHeight`.
- **الأنواع المعرفة:** `public sealed class FactionTerritoryAuthoring : MonoBehaviour`, `public static class EarClipping`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك السجل الساكن `ActiveTerritoryZones`, `BoundaryMarkers`, `FillMesh`, `FillMaterial`, `OutlineMaterial`, `CouncilHall`, `FactionMarket`, `FactionWarehouse`, وهويات الفصيل والسيادة/الماء/المحصول؛ يعدّل شبكة المضلعات وارتفاع النقاط بالاعتماد على `Terrain` أو `Physics.RaycastAll` (مما يستهلك الـ CPU عند غياب `Terrain`).
- **الاعتماديات:** `SocialModels.cs`/`SurvivalModels.cs`, `SurvivorView`. **تعتمد عليه:** `FactionTerritoryView`, `SocialJournalHud`, `SurvivalEditors` (`FactionTerritoryAuthoringEditor`).
- **متى وكيف يُستدعى:** ينضاف ديناميكيًا من `FactionTerritoryView` أو يُؤلّف في Scene، ويعمل `Update()` تحت `[ExecuteAlways]`.
- **أثر تعطيله/حذفه:** يتوقف عرض حدود الفصائل والبحيرات والحقول ومضلعات السيادة و`SocialJournalHud`.
- **حالة الاستخدام الفعلية:** **يُنشأ ديناميكيًا عبر `FactionTerritoryView`** (خامل حاليًا لقلة/انعدام المناطق الحية، وشفافية URP فيه مكسورة).

### 34. `Assets/_Project/Foundation/Runtime/FactionTerritoryView.cs` (942 سطرًا)
- **الهدف والمسؤولية الفعلية:** مدير العرض البيئي والإقليمي في القرية النشطة: يزامن ديناميكيًا `Factions`, `Territories`, `WaterSources`, `AgriculturalPlots`، ويدير مجمع `32` مجسم حيوان (`faunaVisualPool`) مع زر تبديل واجهة واختصار `[T]`.
- **الأنواع المعرفة:** `public sealed class FactionTerritoryView : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, `Router`, `Hud`, `TerritoriesVisible`, `activeZones`, `faunaVisualPool[32]`, `faunaPoolRoot`, `faunaPropertyBlock`, `sharedFaunaMaterial`؛ يقرأ `SocialHabitatState` و`HabitatState` (وتفهرس خطأً `Profiles[]` بمؤشر الساكن)، ويُنشئ/يدمّر كائنات `FactionTerritoryAuthoring` عبر `DestroyImmediate`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneRouter`, `SocialJournalHud`, `FactionTerritoryAuthoring`, `CharacterSelectionModal`, `Unity.InputSystem`, `UnityEngine.UI`. **تعتمد عليه:** `WorldFoundationRunner.Start()`, `VillageEnvironment.EnsureBootstrap()` و`PurgeAllVisualEntities()`.
- **متى وكيف يُستدعى:** يُضاف ويبدأ تلقائيًا في `WorldFoundationRunner.Start()` أو `EnsureBootstrap()`, ويحدّث المضلعات والحيوانات كل إطار في `Update()`.
- **أثر تعطيله/حذفه:** تنكسر مزامنة المناطق والحيوانات و`WorldFoundationRunner` و`VillageEnvironment`.
- **حالة الاستخدام الفعلية:** **نشط ومُنشأ تلقائيًا في التشغيل** (ينتج 0 مناطق حيوية حاليًا؛ ودالة `PurgeAllDynamicZones()` تخطئ البادئة، وتستدعي `Physics.RaycastAll` عبر `GetTerrainHeight` كل إطار لغياب `Terrain`).

### 35. `Assets/_Project/Foundation/Runtime/ModularCharacterView.cs` (1,238 سطرًا)
- **الهدف والمسؤولية الفعلية:** مُصيّر الشخصيات البشرية ثلاثية الأبعاد (MPFB2 / AccuRIG): حفظ مراجع العظام (`BonePelvis`..`BoneRBreast`), إعادة ربط عظام الملابس الخارجية (`Remap*`), تطبيق `66` BlendShape عبر `CharacterDNA`, تبديل `8` خانات من `ModularWardrobeCatalog`, وحقن الألوان عبر `MaterialPropertyBlock`.
- **الأنواع المعرفة:** `CharacterArchetype`, `WeaponItem`, `ShieldItem`, `ModularCharacterView` (`[ExecuteAlways]`), وداخله `enum BlendShapeSlot` و`struct SkinnedTargetCache`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `DNA` (`CharacterDNA`), `Archetype`, مقابس اليد/الظهر، الألوان الـ 4 (`SkinTint`, `EyeColor`, `HairTint`, `ClothingTint`), `WardrobeCatalog`, `CharacterAnimator`, `UseAnimator`, `WardrobeRenderers`، ومصفوفات العظام ودورانات T-Pose الأولية؛ يعدّل أوزان `SkinnedMeshRenderer` وموضع العظام و`MaterialPropertyBlock`.
- **الاعتماديات:** `CharacterDNA.cs`, `ModularWardrobeCatalog`. **تعتمد عليه:** `PlayerCharacterController`, `VillageNPCController`, `ModularCharacterViewEditor`, `CharacterSetupBuilder`, `PrototypePlaygroundBuilder`.
- **متى وكيف يُستدعى:** في `[ExecuteAlways]` (`Awake`/`OnEnable`/`OnValidate`), وعند استدعاء `ApplyDNA()`, وكل إطار عبر `GetLocomotionSpeedMultiplier()` من المتحكمين.
- **أثر تعطيله/حذفه:** تنهار جميع الشخصيات البشرية المعيارية في `Proto_01..10`, `Sandyan`, `Greybox_Playground`, والـ Prefabs.
- **حالة الاستخدام الفعلية:** **نشط في `Proto_01..10.unity`, `Sandyan.unity`, و`Greybox_Playground.unity`** (منفصل تمامًا عن `SurvivalSimulation`؛ ونظام أقنعة التغطية ثنائية الأبعاد فيه غير مفعل؛ و`UseAnimator` يُداس بـ `ResetBonesToRestPose()`).

### 36. `Assets/_Project/Foundation/Runtime/PlayerCharacterController.cs` (112 سطرًا)
- **الهدف والمسؤولية الفعلية:** تحكم مباشر مستقل في اللاعب البشري (`WASD`/أسهم + `Shift`) عبر `InputSystem`، مع التصاق بـ `Terrain.activeTerrain`، ربط `VillageCamera`، وتحديث سرعة `Animator`.
- **الأنواع المعرفة:** `public class PlayerCharacterController : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `CharacterView` (`ModularCharacterView`), `CharacterAnimator`, `VisualRoot`, ومعدلات الحركة؛ يقرأ `Keyboard.current` و`Terrain.activeTerrain` ويعدّل `transform.position/rotation` وبارامترات `Animator`.
- **الاعتماديات:** `ModularCharacterView`, `VillageCamera`, `Unity.InputSystem`, `Terrain`. **تعتمد عليه:** `Prefab_PlayerCharacter`, `Prefab_Proto_Player`, `CharacterSetupBuilder`, `PrototypePlaygroundBuilder`.
- **متى وكيف يُستدعى:** `Start()` يربط الكاميرا والأنيميشن؛ `Update()` يحرّك اللاعب كل إطار في حال تفعيل الكائن (في `WorldFoundation.unity` يكون معطلًا حتى دخول القرية `0`).
- **أثر تعطيله/حذفه:** يتوقف التحكم الشخصي بـ `SinglePlayer` وتتعطل Prefabs اللاعب وبناة المشاهد.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity` (يُفعّل في القرية `0` عبر `Router`) و`Greybox_Playground` و`Sandyan`**؛ بلا تصادم أو `NavigationGrid`، وارتفاع Y مجمد لغياب `Terrain`.

### 37. `Assets/_Project/Foundation/Runtime/VillageNPCController.cs` (130 سطرًا)
- **الهدف والمسؤولية الفعلية:** دوريات آلية عشوائية بين نقاط عالمية ثابتة (`PatrolWaypoints`) لـ `ModularCharacterView` مع تكييف الـ `Animator` والتقاط ارتفاع الـ `Terrain`.
- **الأنواع المعرفة:** `public class VillageNPCController : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `NPCName`, `WalkSpeed`, `PatrolWaypoints` (`List<Vector3>`), `CharacterView`, `CharacterAnimator`, `VisualRoot`؛ يعدّل `transform` وحالة الدوريات وبارامترات `Animator` (مع خلل `return` مبكر يترك `IsMoving` عالقًا).
- **الاعتماديات:** `ModularCharacterView`, `Terrain`, `UnityEngine.Random`. **تعتمد عليه:** `Prefab_VillageNPC`, `Prefab_Proto_NPC`, `CharacterSetupBuilder`, `PrototypePlaygroundBuilder`.
- **متى وكيف يُستدعى:** `Start()` يهيئ النقاط (مخصصًا `List` حول نقطة الأصل رغم التزام `Sandyan` بـ `(500,0,500)`) و`Update()` كل إطار لكل NPC.
- **أثر تعطيله/حذفه:** تتوقف جميع الشخصيات السكانية المرئية في `Proto_01..10`, `Sandyan`, و`Greybox_Playground`.
- **حالة الاستخدام الفعلية:** **نشط بكثافة في `Proto_01..10.unity` (`10`/قرية)، `Greybox_Playground.unity` (`100`)، و`Sandyan.unity` (`259`)**؛ غير متصل نهائيًا بـ `SurvivalSimulation`.

### 38–40. المظللات (`Assets/_Project/Foundation/Shaders/*.shader` — 766 سطرًا)

#### 38. `Assets/_Project/Foundation/Shaders/CharacterBodyMaskURP.shader` (159 سطرًا)
- **الهدف والمسؤولية الفعلية:** مظلل URP مخصص بنمط `AlphaTest` لرسم جسم الشخصية (`Body_Human`) والشفاه عبر قنوات الإخفاء المجمعة أو القناع العلوي.
- **المعاملات والبنية:** يعرف خصائص `_BaseMap`, `_BaseColor`, `_HideMask`, `_UpperMaskTex`, `_UseUpperMask`, `_Cutoff`, ويعالج الإضاءة الأساسية دون تمرير الظلال أو مسارات العمق `DepthOnly` / `DepthNormals`.
- **الاعتماديات:** نواة إضاءة URP (`Universal Render Pipeline`)؛ **تعتمد عليه:** المواد `M_MPFB_Body.mat` و`M_MPFB_Lips.mat` (`2` مادتان).
- **متى وكيف يُستدعى:** تلقائيًا في طابور تصيير URP (`AlphaTest`) لكل شخصية `ModularCharacterView`؛ يتجاهل `_SkinTint` و`_EyeTint` و`_Smoothness`.
- **أثر تعطيله/حذفه:** يظهر جسم وشفاه شخصيات MPFB2 باللون الوردي الخاطئ (`Shader Error`)، دون أثر على `SurvivalSimulation`.
- **حالة الاستخدام الفعلية:** **نشط** (`2` مادتان فقط)، لكن غياب `DepthOnly`/`DepthNormals` يكسر التوافق مع `SSAO` المفعّل في `PC_Renderer.asset`.

#### 39. `Assets/_Project/Foundation/Shaders/CharacterWardrobeMaskURP.shader` (205 أسطر)
- **الهدف والمسؤولية الفعلية:** مظلل URP (`AlphaTest`) لرسم قطع الملابس والشعر والعيون مع دعم قناع التعتيم وعنونة التلوين `_BaseColor`.
- **المعاملات والبنية:** يفتقد ممرات `DepthOnly`/`DepthNormals` وإسقاط/استقبال الظلال وخصائص `_BumpMap`/`_Smoothness`.
- **الاعتماديات:** نواة URP؛ **تعتمد عليه:** `32` مادة ملابس/شعر/عيون `M_MPFB_*.mat` (بقية الـ `34` مادة `M_MPFB_*` بعد استبعاد الجسم والشفاه).
- **متى وكيف يُستدعى:** تلقائيًا في طابور تصيير URP (`AlphaTest`) عبر مواد `M_MPFB_*` المرتبطة بـ `Prefab_PlayerCharacter` و`Prefab_VillageNPC`.
- **أثر تعطيله/حذفه:** تفشل ملابس وشعر شخصيات MPFB2 بالعرض الوردي (`Shader Error`).
- **حالة الاستخدام الفعلية:** **نشط** في `32` مادة `M_MPFB_*.mat`؛ ونتيجة افتقاد `_NORMALMAP` و`AlphaTest` القياسي تحمل `19` مادة منها `m_InvalidKeywords` غير فارغة (`13` مادة نظيفة `[]`).

#### 40. `Assets/_Project/Foundation/Shaders/CharacterSkinEyeURP.shader` (402 سطرًا)
- **الهدف والمسؤولية الفعلية:** مظلل URP PBR متكامل لتلوين الجلد والقزحية وخشونة البشرة عبر خرائط `_MaskMap`, `_SkinTint`, `_EyeTint`, `_EyeTintStrength`.
- **المعاملات والبنية:** يدعم قنوات القناع المخصصة ومسارات URP المتقدمة مقارنة بالمظللين السابقين.
- **الاعتماديات:** نواة URP (`Universal Render Pipeline`)؛ **تعتمد عليه نظريًا:** `M_ManBase_Skin.mat` فقط وخصائص `ModularCharacterView.ApplyTint()`.
- **متى وكيف يُستدعى:** مهيأ للاستدعاء عبر `M_ManBase_Skin.mat` عند التصيير، لكنه غير مربوط بمواد الـ Prefabs النشطة.
- **أثر تعطيله/حذفه:** لا يتأثر العرض الفعلي الحالي في `Proto_01..10` أو `Sandyan` أو `WorldFoundation`.
- **حالة الاستخدام الفعلية:** **يتيم فعليًا** — مستخدم فقط في `M_ManBase_Skin.mat` غير المطبقة على الـ Prefabs النشطة، بينما `ModularCharacterView` يرسل له خصائص tint لا يقرؤها `CharacterBodyMaskURP`.

---

## المستوى 5: واجهات المستخدم (`Runtime HUDs & UI`)

### 41. `Assets/_Project/Foundation/Runtime/CharacterSelectionModal.cs` (498 سطرًا)
- **الهدف والمسؤولية الفعلية:** نافذة اختيار البطل الإلزامية عند بدء اللعب (`Tariq Al-Nakhl`, `v01_p01`)؛ تجمّد المحاكاة أثناء ظهورها، وتوفر أدوات واجهة مشتركة لباقي الـ HUDs.
- **الأنواع المعرفة:** `public sealed class CharacterSelectionModal : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Instance` وخاصية `IsAnyModalOpen` وعناصر البطاقة والمودال؛ يقرأ `runner.Experiment.Profiles` (وليس `runner.Survival.Profiles`) ويعرض نصوص إحصاءات ثابتة، ويعدّل `runner.Paused = true` كل إطار عند الفتح ويحاول استدعاء `SurvivorView.PossessAvatar("v01_p01")` و`cam.SetZoom`/`SetTrackingTarget`.
- **الاعتماديات:** `WorldFoundationRunner`, `SurvivalExperiment`, `SurvivorView`, `VillageCamera`, `UnityEngine.UI`, `InputSystemUIInputModule`. **تعتمد عليه:** `VillageEnvironment.EnsureCanvasAndEventSystem()`, `PlayerSquadHud`, `SocialJournalHud`, `WorldTravelersHud`, `FactionTerritoryView`.
- **متى وكيف يُستدعى:** يُنشأ برمجيًا عبر `VillageEnvironment.EnsureCanvasAndEventSystem()` في `WorldFoundationRunner.Start()`, ويفتح في `Start()` ويفحص `Update()` كل إطار، وتُطلق `SelectProtagonistAndPlay()` عند النقر على `SELECT & PLAY`.
- **أثر تعطيله/حذفه:** تفقد الـ HUDs المساعدات الساكنة (`GetDefaultFont`, `EnsureGlobalCanvas`, `IsAnyModalOpen`) وينهار `VillageEnvironment` والاختيار الأولي.
- **حالة الاستخدام الفعلية:** **نشط ومولّد تلقائيًا عند بدء التشغيل**؛ معطل عمليًا بالوضع الراهن (`AutoEnterFirstVillage = 0` + `Profiles: []` $\leftarrow$ `PossessAvatar("v01_p01")` يعيد `false`، و`SetZoom(25f)` يلغى بـ `SetTrackingTarget()`).

### 42. `Assets/_Project/Foundation/Runtime/FoundationHud.cs` (94 سطرًا)
- **الهدف والمسؤولية الفعلية:** شريط الواجهة الرئيسي أعلى الشاشة: عرض الساعة والتقويم والطقس والسرعة الفعلية، أزرار التحكم بالسرعة (`Pause`/`1x`/`10x`/`100x`)، وصف القرية المختارة، وبطاقات الدخول للقرى الـ 10 في الخريطة العامة.
- **الأنواع المعرفة:** `public sealed class FoundationHud : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك مراجع `Runner`, `Router`, `Persistence`, `ClockText`, `SelectedText`, `HintText`, `DetailText`, `VillageTexts[]`, `VillageButtons[]`, وذاكرة تغيّر الساعة؛ يقرأ `World`, `Survival`, `Router.CurrentVillage`, `Persistence.Status` كل `0.3s`، ويعدّل `Runner.Speed` أو يستدعي `Router.Enter(index)`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneRouter`, `FoundationPersistence`, `WorldClockClimate`, `SurvivalSimulation`, `UnityEngine.UI`. **تعتمد عليه:** أحداث أزرار `WorldFoundation.unity` فقط (`SelectVillage`, `SetSpeed`).
- **متى وكيف يُستدعى:** مدمج في مشهد `WorldFoundation.unity`؛ يتحدث كل `0.3s` عبر `Update()`، وتستجيب أزراره لنقرات المستخدم.
- **أثر تعطيله/حذفه:** يفقد اللاعب شريط الزمن وأزرار السرعة وبطاقات اختيار القرى الـ 10 من الخريطة.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`** (دالة `PopulationLine` تحسب `phase = actor.CurrentPhase` بالحلقة فتعرض طور آخر ساكن حي فقط).

### 43. `Assets/_Project/Foundation/Runtime/SurvivalComparisonHud.cs` (94 سطرًا)
- **الهدف والمسؤولية الفعلية:** جدول مقارنة 80 خلية (10 قرى × 8 أعمدة) لمتابعة حالة سمة شخصية واحدة عبر القرى الـ 10، مع مزامنة قسرية وتصدير CSV.
- **الأنواع المعرفة:** `public sealed class SurvivalComparisonHud : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, `Panel`, `Cells[]`, `Summary`, `selected`; يقرأ `Survival.Profiles` و`Habitats` و`World.Villages`، ويكسر الفصل باستدعاء `Runner.Survival.Update(false, 300)` و`Update(true)` في `Toggle()`/`Synchronize()`/`Export()` والكتابة على `survival-comparison.csv` في `Application.persistentDataPath`.
- **الاعتماديات:** `WorldFoundationRunner`, `SurvivalSimulation`, `WorldClockClimate`, `System.IO`, `UnityEngine.UI`. **تعتمد عليه:** أزرار `WorldFoundation.unity` فقط (`Toggle`, `SelectProfile`, `Synchronize`, `Export`).
- **متى وكيف يُستدعى:** مدمج في `WorldFoundation.unity`؛ يتحدث كل `0.4s` في `Update()` عند فتح `Panel`، وتُستدعى دواله عند نقر الأزرار.
- **أثر تعطيله/حذفه:** تفقد لوحة المقارنة وتصدير CSV في مشهد الأساس، دون أثر على المحاكاة.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`** (لكنه يخرج مبكرًا بلا أي رسم عندما `sim.Profiles.Count == 0` كما في الوضع الراهن).

### 44. `Assets/_Project/Foundation/Runtime/SocialJournalHud.cs` (1,216 سطرًا)
- **الهدف والمسؤولية الفعلية:** واجهة مركزية متعدّدة المسؤوليات في صنف واحد: عرض السجل الاجتماعي والمعرفة والمباني والفصائل، الانتقاء ثلاثي الأبعاد وحلقة التحديد (`selectionRing`), شريط حالة الـ Avatar، شريط المهارات `[1..6]` وتنفيذها، متتبع المهام السببية، ولافتة التفاعل `[E]`.
- **الأنواع المعرفة:** `public sealed class SocialJournalHud : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, `Router`, `Lexicon`, `Panel`, `Heading`, `Events`, `Knowledge`, `SelectedBuilding`, `SelectedFactionId`, `SelectedProfile`, `AllEvents`, عناصر شريط المهارات والمتتبع واللافتة وحلقة التحديد؛ يقرأ `SurvivalSimulation` و`DialogueLexicon.Compose()`، ويعدّل حالة النواة مباشرًة عبر استدعاء `ExecuteSkill`, `EnsureSkills`, `ExecuteProximityInteraction`, `ExecuteWarehouseLootInteraction`, `ExecuteWildForageInteraction`, `PossessAvatar`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneRouter`, `DialogueLexicon`, `SurvivorView`, `BuildingAuthoring`, `FactionTerritoryAuthoring`, `TacticalNoiseRenderer`, `CharacterSelectionModal`, `Unity.InputSystem`, `UnityEngine.UI`. **تعتمد عليه:** `WorldFoundation.unity`, `FactionTerritoryView`, `SurvivorView`, `SocialLiveChecks`, `SocialSceneAudit`.
- **متى وكيف يُستدعى:** مدمج في `WorldFoundation.unity` (ويُضاف بلا مراجع UI في `VillageEnvironment.EnsureBootstrap()`)؛ يحدّث كل إطار شريط الـ Avatar والمهارات والانتقاء في `Update()`, ويكتب نصوص UI مخصّصة كل إطار.
- **أثر تعطيله/حذفه:** ينهار الانتقاء وشريط المهارات والسجل الاجتماعي ومتتبع المهام ولافتة `[E]` والفحوصات الاجتماعية.
- **حالة الاستخدام الفعلية:** **نشط في `WorldFoundation.unity`**؛ يعاني تداخل مستطيلات UI وتصادم `[1..4]` مع `[Ctrl+1..4]`, وخطأ زر 6 (`"Smoke Bomb"` ينفذ `SprintBurst`), ومدى `SilentTakedown` (`2.5f` بالواجهة vs `2.0f` بالنواة), وعدم تطابق أسماء الكائنات مع `PurgeAllVisualEntities()`.

### 45. `Assets/_Project/Foundation/Runtime/PlayerSquadHud.cs` (484 سطرًا)
- **الهدف والمسؤولية الفعلية:** لوحة الفرقة الرباعية أعلى اليسار (`Tariq` + `3` رفقاء)، تبديل البطل الحي (`F1..F4`, `Ctrl+1..4`, `Tab`)، وتخطيط الظل المتزامن (`Z` لتبطيء `Time.timeScale = 0.2f`، شبح ثلاثي الأبعاد، خط مسار `LineRenderer`, `Enter` للتنفيذ).
- **الأنواع المعرفة:** `public sealed class PlayerSquadHud : MonoBehaviour`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Instance` و`memberCards[4]`, `cardBackgrounds[4]`, `cardTexts[4]`, `CompanionArchetypes` (أسماء صلبة)، `shadowGhostInstance`, `shadowTrajectoryLine`, `ghostMaterial` (مسرَّب)، ومصفوفات الكاش `cached*`؛ يقرأ `Survival.Squad` و`Habitats`， ويعدّل `Time.timeScale` مباشرةً وأوامر `ToggleShadowPlanning`/`QueueShadowAction`/`ExecuteSynchronizedShadowActions`/`SwitchControlledSquadMember` و`VillageCamera`.
- **الاعتماديات:** `VillageEnvironment`, `CharacterSelectionModal`, `WorldFoundationRunner`, `SurvivalSimulation`, `SurvivorView`, `VillageCamera`, `Unity.InputSystem`, `UnityEngine.UI`. **تعتمد عليه:** `VillageEnvironment.EnsureCanvasAndEventSystem()`.
- **متى وكيف يُستدعى:** يُنشأ برمجيًا في `VillageEnvironment.EnsureCanvasAndEventSystem()` في `Runner.Start()`؛ يلتقط الإدخال ويحدث البطاقات في `Update()`.
- **أثر تعطيله/حذفه:** تفقد لوحة الفرقة وتخطيط الظل؛ ويتوقف تجميع `VillageEnvironment`.
- **حالة الاستخدام الفعلية:** **نشط ومولّد تلقائيًا**؛ يعاني عطل `cachedActive` الذي يخفي نص `[+ RECRUITABLE]`، وتجاهل `ProfileId` الحقيقي بأسماء ثابتة، وتصادم مفاتيح `Ctrl+1..4` و`Tab` و`Esc`، وعدم قابلية التجنيد لخلو المشروع من أي مستدعٍ لـ `RecruitCompanion`.

### 46. `Assets/_Project/Foundation/Runtime/WorldTravelersHud.cs` (549 سطرًا)
- **الهدف والمسؤولية الفعلية:** شريط علوي مختصر ودرج تمرير لعرض القوافل والمسافرين النشطين في `WorldTransitState` مع صحة القافلة وشحنتها وزر `"Focus Dest"`.
- **الأنواع المعرفة:** `public sealed class WorldTravelersHud : MonoBehaviour` وداخله `private sealed class TravelerCardView`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Runner`, عناصر الـ UI (`TopBarPill`, `PillText`, `DrawerPanel`, `CardContainer`) ومجمع بطاقات `pooledCards[32]`؛ يقرأ `Runner.Survival.WorldTransit` و`Runner.World.Villages`، وعند نقر `"Focus Dest"` يعدّل `Runner.World.SelectVillage(...)` متجاوزًا `VillageSceneRouter`.
- **الاعتماديات:** `VillageEnvironment`, `CharacterSelectionModal`, `WorldFoundationRunner`, `SurvivalModels.cs` (`WorldTransitState`), `WorldClockClimate`, `UnityEngine.UI`. **تعتمد عليه:** `VillageEnvironment.EnsureCanvasAndEventSystem()`.
- **متى وكيف يُستدعى:** يُنشأ برمجيًا من `EnsureCanvasAndEventSystem()` في `Runner.Start()`, ويحدّث البطاقات دوريًا في `Update()` عند تغيّر العدد أو فتح الدرج.
- **أثر تعطيله/حذفه:** تفقد واجهة تتبع القوافل والمهاجرين وينكسر تجميع `VillageEnvironment`.
- **حالة الاستخدام الفعلية:** **نشط ومولّد تلقائيًا**؛ شريط التقدم `Image.Type.Filled` بلا `sprite` لا يعمل، وزر `"Focus Dest"` يتعارض مع `VillageEnvironment.Update` ويختلط مع شريط `Top Bar`.

---

## المستوى 6: طبقة المحرر (`WorldFoundation.Editor` — 11 سكربتًا)

### 47. `Assets/_Project/Foundation/Editor/WeatherPercentagesDrawer.cs` (24 سطرًا)
- **الهدف والمسؤولية الفعلية:** `PropertyDrawer` مخصص لـ `WeatherPercentages` لحساب وعرض مجموع النسب السبع وإظهار علامة `"INVALID"` إذا اختلف المجموع عن `100%`.
- **الأنواع المعرفة:** `public sealed class WeatherPercentagesDrawer : PropertyDrawer`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك `Names[]`؛ يقرأ ويعدّل قيم الخصائص الفرعية عبر `SerializedProperty` داخل Inspector.
- **الاعتماديات:** `WorldClockClimate.cs` (`WeatherPercentages`), `UnityEditor`. **تعتمد عليه:** نافذة Inspector لأي أصل يحوي `WeatherPercentages` (`WorldDefinition`).
- **متى وكيف يُستدعى:** تلقائيًا بواسطة Unity Inspector عبر `[CustomPropertyDrawer(typeof(WeatherPercentages))]`.
- **أثر تعطيله/حذفه:** يعود حقل الطقس للعرض الافتراضي دون تنبيه فوري للمجموع `100%`.
- **حالة الاستخدام الفعلية:** **نشط**.

### 48. `Assets/_Project/Foundation/Editor/WorldDefinitionEditor.cs` (19 سطرًا)
- **الهدف والمسؤولية الفعلية:** محرر مخصص لأصل `WorldDefinition` يعرض مربع التحقق من `WorldSettings.Validate()` وصلاحية نسب الطقس لكل قرية (`Weather.Valid`).
- **الأنواع المعرفة:** `public sealed class WorldDefinitionEditor : UnityEditor.Editor`.
- **البيانات المملوكة / المقروءة / المعدّلة:** لا يمتلك حالة خاصة؛ يقرأ `((WorldDefinition)target).Settings` ويعرض رسائل خطأ في Inspector.
- **الاعتماديات:** `WorldDefinition`, `WorldClockClimate.cs`, `UnityEditor`. **تعتمد عليه:** Inspector لأصل `WorldDefinition.asset`.
- **متى وكيف يُستدعى:** تلقائيًا عند اختيار أصل `WorldDefinition` عبر `[CustomEditor(typeof(WorldDefinition))]`.
- **أثر تعطيله/حذفه:** يختفي تنبيه صحة `WorldDefinition` بالـ Inspector.
- **حالة الاستخدام الفعلية:** **نشط**.

### 49. `Assets/_Project/Foundation/Editor/TerrainLayerSetup.cs` (95 سطرًا)
- **الهدف والمسؤولية الفعلية:** أداة مساعدة لتوليد وتحديث 6 أصول `.terrainlayer` واقعية وضبط إعدادات استيراد خرائط `NormalMap` من مجلد `Assets/_Project/Art/TerrainTextures`.
- **الأنواع المعرفة:** `public static class TerrainLayerSetup`.
- **البيانات المملوكة / المقروءة / المعدّلة:** لا يمتلك حقول مثيلة؛ يقرأ الخامات وينشئ/يحدّث `Layer_LushGrass`, `Layer_WildMeadow`, `Layer_FertileSoil`, `Layer_MountainRock`, `Layer_GravelPath`, `Layer_RiverSand` في `Assets/_Project/Art/TerrainLayers` و`TextureImporter`.
- **الاعتماديات:** `UnityEditor`, `System.IO`. **تعتمد عليه:** قائمة المحرر فقط (`0` مستدعين برمجيًا).
- **متى وكيف يُستدعى:** يدويًا عبر `[MenuItem("World Foundation/Generate Realistic Terrain Layers")]`.
- **أثر تعطيله/حذفه:** تتعطل فقط أداة إعادة توليد طبقات التضاريس الست في قائمة المحرر.
- **حالة الاستخدام الفعلية:** **أداة مساعدة يدوية** (موادها معزولة حاليًا لغياب `Terrain` عن المشاهد).

### 50. `Assets/_Project/Foundation/Editor/AuthoringPrefabGenerator.cs` (302 سطرًا)
- **الهدف والمسؤولية الفعلية:** توليد وتحديث `7` Prefabs تأليفية في `Assets/_Project/Prefabs/Authoring/` (`Prefab_WaterWell`, `Prefab_House`, `Prefab_CampTent`, `Prefab_CommunalWarehouse`, `Prefab_MarketBazaar`, `Prefab_FruitTree`, `Prefab_SurvivorAgent`) وربط مجسماتها بمكوني `BuildingAuthoring` / `ResourceSiteAuthoring` / `SurvivorView`.
- **الأنواع المعرفة:** `public static class AuthoringPrefabGenerator`.
- **البيانات المملوكة / المقروءة / المعدّلة:** ثوابت المسارات؛ يقرأ النماذج `.obj` و`M_Medieval_Shared.mat` وينشئ/يستبدل ملفات `.prefab` عبر `PrefabUtility.SaveAsPrefabAsset`.
- **الاعتماديات:** `ResourceSiteAuthoring`, `BuildingAuthoring`, `SurvivorView`, `SocialModels.cs`, `UnityEditor`. **تعتمد عليه:** `SandyanLevelBuilder.BuildMasterLevel()` (`L47`) وقائمة المحرر.
- **متى وكيف يُستدعى:** عبر `[MenuItem("World Foundation/Create or Update Authoring Prefabs")]` وداخل `SandyanLevelBuilder.BuildMasterLevel()`.
- **أثر تعطيله/حذفه:** ينهار تجميع `SandyanLevelBuilder` وتتوقف أداة إعادة بناء Prefabs التأليف.
- **حالة الاستخدام الفعلية:** **نشط كأداة بناء** (يعتمد عليها `SandyanLevelBuilder`، لكنها لا تغذي `Proto_01..10`).

### 51. `Assets/_Project/Foundation/Editor/ModularCharacterViewEditor.cs` (278 سطرًا)
- **الهدف والمسؤولية الفعلية:** استوديو معاينة وتحرير لـ `ModularCharacterView` في Edit Mode يوفّر 6 أنماط سريعة (`DefaultPlayer`, `DefaultNPC`, `Neutral`...) ومنزلقات الشكل التشريحي والملابس والألوان مع `Undo` و`SceneView.RepaintAll()`.
- **الأنواع المعرفة:** `public class ModularCharacterViewEditor : UnityEditor.Editor`.
- **البيانات المملوكة / المقروءة / المعدّلة:** يمتلك أعلام الطي (`showBuild`, `showFace360`, `showWardrobe`, `showTints`, `showPosture`)؛ يقرأ ويعدّل `ModularCharacterView.DNA` ويستدعي `ApplyDNA()`, `ResetBonesToRestPose()`, `ClearHeldProps()`.
- **الاعتماديات:** `ModularCharacterView`, `CharacterDNA.cs`, `ModularWardrobeCatalog`, `UnityEditor`. **تعتمد عليه:** Inspector لـ `ModularCharacterView`.
- **متى وكيف يُستدعى:** تلقائيًا في Inspector عند اختيار كائن يحوي `ModularCharacterView`.
- **أثر تعطيله/حذفه:** يختفي محرر المظهر التشريحي والملابس التفاعلي من الـ Inspector (دون أثر على التشغيل).
- **حالة الاستخدام الفعلية:** **نشط** (مع وجود منزلقات لميزات غير مفعّلة مثل `SlotLayerOrders`/أقنعة التغطية).

### 52. `Assets/_Project/Foundation/Editor/SurvivalEditors.cs` (386 سطرًا)
- **الهدف والمسؤولية الفعلية:** حزمة محررات الـ Inspector لستة أصناف تشغيلية، بالإضافة إلى أوامر قائمة تنظيف واستعادة الكبسولات وحقن اختبار `500` ساكن.
- **الأنواع المعرفة:** `ClothingProfileEditor`, `SurvivorProfileEditor`, `BuildingAuthoringEditor`, `RegionalEconomyAuthoringEditor`, `SurvivorViewEditor`, `FactionTerritoryAuthoringEditor` (ستة `[CustomEditor]`), و`public static class SurvivalBenchmarkMenu`.
- **البيانات المملوكة / المقروءة / المعدّلة:** `SerializedProperty` في `SurvivorProfileEditor`; يقرأ حالة المحاكاة الحية لـ `SurvivorViewEditor` (`SocialRelation`, `Knowledge`, الفيزيولوجيا)؛ وأمر `Apply500ResidentsBenchmark` يعدّل `SurvivalExperiment.asset` مباشرةً (`Apply500BenchmarkConfiguration`) ويستدعي `EnsureCohortSpawned()`.
- **الاعتماديات:** `ClothingProfile`, `SurvivorProfile`, `BuildingAuthoring`, `RegionalEconomyAuthoring`, `SurvivorView`, `FactionTerritoryAuthoring`, `WorldFoundationRunner`, `VillageEnvironment`, `SurvivalExperiment`, `UnityEditor`. **تعتمد عليه:** المحرر والمصممون في Inspector وقوائم `World Foundation/*`.
- **متى وكيف يُستدعى:** تلقائيًا عبر الـ Inspector (بـ `RequiresConstantRepaint` أثناء Play على `SurvivorView`) أو يدويًا عبر 3 `[MenuItem]`s: `Clean Canvas`, `Restore Simulation Visuals`, `Apply 500 Residents Benchmark`.
- **أثر تعطيله/حذفه:** تتعطل لوحات التحرير والمراقبة المخصصة والأوامر اليدوية فقط.
- **حالة الاستخدام الفعلية:** **نشط** (`Apply500ResidentsBenchmark` تفشل/تخرج فارغة لعدم تطابق `Habitats` مع `Proto_01..10`).

### 53. `Assets/_Project/Foundation/Editor/FoundationSceneEditors.cs` (129 سطرًا)
- **الهدف والمسؤولية الفعلية:** أتمتة دخول التشغيل للمحرر: فرض `WorldFoundation.unity` كمشهد بداية Play، حقن مشاهد `Villages/*.unity` ديناميكيًا في `EditorBuildSettings.scenes` بالذاكرة، تنظيف المساكن القديمة من المشاهد، ومحررا Inspector.
- **الأنواع المعرفة:** `public static class FoundationPlayEntry` (`[InitializeOnLoad]`), `public sealed class VillageSceneDefinitionEditor : UnityEditor.Editor`, `public sealed class WorldFoundationRunnerEditor : UnityEditor.Editor`.
- **البيانات المملوكة / المقروءة / المعدّلة:** لا يمتلك حالة دائمة؛ يعدّل `EditorSceneManager.playModeStartScene` و`EditorBuildSettings.scenes` (في الذاكرة فقط) عند التحميل وقبل الدخول في Play؛ ويعرض في Play Mode حالة LOD والنبضات الحية لـ `WorldFoundationRunner`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneDefinition`, `SurvivalSimulation`, `BuildingAuthoring`, `UnityEditor`. **تعتمد عليه:** بيئة Unity Editor بالكامل أثناء التشغيل في المحرر.
- **متى وكيف يُستدعى:** تلقائيًا عبر `[InitializeOnLoad]` و`[InitializeOnLoadMethod]` و`playModeStateChanged` وInspector، ويدويًا عبر 3 `[MenuItem]`s (`Sync Build Scenes & Villages`, `Open World Overview`, `Purge Pre-Authored Dwellings & Obsolete Zones`).
- **أثر تعطيله/حذفه:** يتوقف فتح `WorldFoundation.unity` تلقائيًا عند Play Mode ويفشل دخول مشاهد القرى في المحرر إذا لم تُضف المشاهد يدويًا إلى Build Settings.
- **حالة الاستخدام الفعلية:** **نشط يوميًا في المحرر** (بتاريخ `2026-12-01 21:56` تم حفظ الـ `12` مشهدًا على القرص داخل `ProjectSettings/EditorBuildSettings.asset`, فيما يظل `SyncBuildScenes` يعيد بناءها بالذاكرة عند تحميل المحرر).

### 54. `Assets/_Project/Foundation/Editor/WorldNavigationBaker.cs` (358 سطرًا)
- **الهدف والمسؤولية الفعلية:** خباز الملاحة والمواقع الموحد: فتح كل قرية في `VillageSceneRouter.Villages`, بناء `NavMeshSurface` (`Unity.AI.Navigation`), استخلاص شبكة 8-اتجاهات `NavigationGrid` reciprocal، محاذاة نقاط الوصول والموارد والمباني وبوابات القرى، وحفظ نتائج الخبز داخل `VillageNavigationData` و`SurvivalExperiment.Habitats`.
- **الأنواع المعرفة:** `public static class WorldNavigationBaker`, `public sealed class VillageNavigationAuthoringEditor : UnityEditor.Editor`.
- **البيانات المملوكة / المقروءة / المعدّلة:** لا يمتلك حالة دائمة؛ يقرأ `WorldFoundation.unity`, `VillageSceneRouter`, `VillageEnvironment`, `SurvivorView`, `ResourceSiteAuthoring`, `BuildingAuthoring`؛ يكتب أصول `.navmesh.asset` و`.asset` في `Population/Navigation/`، ويحدّث مواضع المشهد و`ResourceSiteDefinition.X/Z` و`SurvivalExperiment.Habitats`/`Navigation`.
- **الاعتماديات:** `WorldFoundationRunner`, `VillageSceneRouter`, `VillageEnvironment`, `VillageNavigationAuthoring`, `VillageNavigationData`, `SurvivalExperiment`, `SurvivorView`, `ResourceSiteAuthoring`, `BuildingAuthoring`, `NavigationGrid`, `Unity.AI.Navigation`, `UnityEditor`. **تعتمد عليه:** زر Inspector لـ `VillageNavigationAuthoring` وقائمة `World Foundation/Bake Navigation and Placements`.
- **متى وكيف يُستدعى:** يدويًا عبر `[MenuItem("World Foundation/Bake Navigation and Placements")]` أو زر المحرر على `VillageNavigationAuthoring`.
- **أثر تعطيله/حذفه:** تتوقف عملية خبز الملاحة وإحداثيات الموارد والمباني للنواة.
- **حالة الاستخدام الفعلية:** **مكتمل تقنيًا لكنه معطل مع الوضع الراهن** (يرمي `InvalidOperationException` لأن `Habitats` في `SurvivalExperiment.asset` لا تطابق `V_Proto_01..10`).

### 55. `Assets/_Project/Foundation/Editor/CharacterSetupBuilder.cs` (902 سطرًا)
- **الهدف والمسؤولية الفعلية:** مُنشئ خط الشخصيات المعيارية: ضبط استيراد `ManBase.fbx` وخاماته، معالجة أصول الملابس من `Wardrobe_Ddog` وإنشاء المواد `M_MPFB_*` و`ModularWardrobeCatalog.asset`، تجميع `Prefab_PlayerCharacter` و`Prefab_VillageNPC` (عبر نسخ مؤقت `tmpPath` بصيغة `.tmp.prefab` ثم `File.Copy` عند `L354-358`)، ووضع اللاعب و7 NPCs في `Sandyan.unity`.
- **الأنواع المعرفة:** `public static class CharacterSetupBuilder` (وداخله أصناف خاصة لفك Manifest: `WardrobeManifestRoot`, `WardrobeManifestEntry`).
- **البيانات المملوكة / المقروءة / المعدّلة:** ثوابت المسارات؛ يقرأ `ManBase.fbx`, JSON/FBX لـ `Wardrobe_Ddog`, الإكساءات، ويعدل استيراد FBX والمواد والـ Catalog والـ Prefabs ومشهد `Sandyan.unity` (يفتح `Sandyan.unity` عبر `OpenSceneMode.Single` في `PlaceCharactersInScene:821` مستعملًا `GameObject.Find`).
- **الاعتماديات:** `ModularCharacterView`, `ModularWardrobeCatalog`, `PlayerCharacterController`, `VillageNPCController`, `CharacterDNA`, `UnityEditor`. **تعتمد عليه:** `SandyanLevelBuilder.cs:99` وقائمة المحرر.
- **متى وكيف يُستدعى:** عبر `[MenuItem]` أو تلقائيًا داخل `SandyanLevelBuilder.BuildMasterLevel()` (`L99`).
- **أثر تعطيله/حذفه:** ينهار `SandyanLevelBuilder` وتتوقف أداة بناء Prefabs الشخصيات المعيارية.
- **حالة الاستخدام الفعلية:** **نشط لكنه السبب المباشر لعطل مسح التضاريس وتراكم `49` لاعبًا و`259` NPC داخل `Sandyan.unity`** (بينما الـ `.prefab` على القرص تحمل الآن `m_Name` نظيفًا بعد حفظ `2026-12-01 21:55–21:56`).

### 56. `Assets/_Project/Foundation/Editor/SandyanLevelBuilder.cs` (714 سطرًا)
- **الهدف والمسؤولية الفعلية:** منشئ المشهد التفصيلي `Sandyan.unity`: إنشاء `Assets/New Terrain.asset` (`300x30x300`)، نحتها وطلاؤها بـ 6 طبقات، بناء الساحة والمنازل والخيام والحقول والبساتين والغابات وبوابات الطرق، ثم استدعاء `CharacterSetupBuilder` وحفظ المشهد.
- **الأنواع المعرفة:** `public static class SandyanLevelBuilderInitializer` (`[InitializeOnLoad]`), `public static class SandyanLevelBuilder`.
- **البيانات المملوكة / المقروءة / المعدّلة:** ثوابت المسارات؛ يقرأ Prefabs التأليف و`Sandyan.asset`؛ يعدّل `Assets/New Terrain.asset` و`Sandyan.unity` (يستدعي `CharacterSetupBuilder.SetupPlayerAndNPC()` في `L99` **قبل** `SaveScene` في `L106` مما يضيع التضاريس والمباني!).
- **الاعتماديات:** `AuthoringPrefabGenerator`, `CharacterSetupBuilder`, `VillageEnvironment`, `VillageSceneDefinition`, `ResourceSiteAuthoring`, `BuildingAuthoring`, `UnityEditor`. **تعتمد عليه:** `SandyanLevelBuilderInitializer` (`EditorPrefs` `"Sandyan_Scale_Fix_Done_v2"`) وقائمة المحرر.
- **متى وكيف يُستدعى:** تلقائيًا عبر `[InitializeOnLoad]` إذا غاب مفتاح `EditorPrefs`، أو يدويًا عبر `[MenuItem("World Foundation/Build Sandyan Master Level")]`.
- **أثر تعطيله/حذفه:** يتعطل بناء مشهد `Sandyan.unity` الآلي فقط (المشهد معزول عن التشغيل حاليًا).
- **حالة الاستخدام الفعلية:** **مكسور التسلسل ومجاور لأصل يتيم** (`Sandyan.unity` متضخم إلى `49.7 MB` بـ `Flat_Ground_Fallback` و`0` Terrain، وغير مدرج في `WorldDefinition`).

### 57. `Assets/_Project/Foundation/Editor/PrototypePlaygroundBuilder.cs` (513 سطرًا)
- **الهدف والمسؤولية الفعلية:** منشئ الوضع الرمادي الراهن للمشروع: مسح كل مكونات `Terrain` و`TerrainData` (بما فيها `Sandyan.unity`)، ضبط `UAL1_Standard.fbx` وتوليد `Proto_Animator.controller`، بناء `Prefab_Proto_Player`/`Prefab_Proto_NPC`، توليد 10 مشاهد `Proto_01..10.unity` (+ `100` NPCs و`ProtoVillageProfile`)، وإعادة توجيه `WorldDefinition.asset` و`WorldFoundation.unity`.
- **الأنواع المعرفة:** `public static class PrototypePlaygroundBuilder` (وداخله `struct VillageSpec` الخاص).
- **البيانات المملوكة / المقروءة / المعدّلة:** جدول `VillageSpecs[10]` الصلب؛ يمسح التضاريس وأصول `TerrainData`، يعدّل `WorldDefinition.asset`، `Proto_01..10.unity/.asset`، `WorldFoundation.unity` (وعند `WireFoundationScene` يبحث بـ `GameObject.Find("Player_Proto")` فيترك `3` مثيلات مكررة معطلة!)؛ ويشير لـ `CatalogPath` غير موجود عند `L31`.
- **الاعتماديات:** `WorldDefinition`, `VillageSceneDefinition`, `VillageEnvironment`, `ProtoVillageProfile`, `ModularCharacterView`, `ModularWardrobeCatalog`, `PlayerCharacterController`, `VillageNPCController`, `CharacterDNA`, `VillageSceneRouter`, `UnityEditor`. **تعتمد عليه:** قائمة المحرر فقط.
- **متى وكيف يُستدعى:** يدويًا عبر `[MenuItem("World Foundation/Setup Greybox Prototype Playground")]` أو `[MenuItem("World Foundation/Purge All Terrains")]`.
- **أثر تعطيله/حذفه:** لا يتأثر التشغيل الحالي (`Proto_01..10` مبنية بالفعل على القرص)، وتختفي فقط أداة إعادة توليدها.
- **حالة الاستخدام الفعلية:** **الأداة الحاسمة التي شكّلت الحالة الراهنة للمشروع** (`WorldDefinition.asset` و`WorldFoundation.unity` و`Proto_01..10` هي مخرجاته المباشرة).

---

## المستوى 7: الاختبارات والفحوصات والأدوات المساعدة (`Tests/Foundation/` — 12 ملف `.cs` + 2 مساعدين)

> ليست سكربتات إنتاجية داخل `Assets/`، وإنما منظومة التحقق والمراجعة الخارجية والداخلية.

### أ. اختبارات النواة المستقلة (7 ملفات — تُشغّل عبر `RunKernelTests.ps1`)
تعتمد جميعها حصريًا على ملفات `WorldFoundation.Kernel` الـ `9` (دون `UnityEngine`) عبر مترجم Roslyn `csc.dll` ولا تتعدل حالة المشروع الدائمة عند تشغيلها (عدا نواتج بناء مؤقتة في `Temp/FoundationKernelTests/`).

| # | المسار الكامل | الصنف المعرف (`Main()`) | المسؤولية والبيانات المختبرة | الحالة |
|---|---|---|---|---|
| T1 | `Tests/Foundation/FoundationTests.cs` (`17` سطرًا) | `class FoundationTests` | اختبارات `WorldClockClimate`: التقويم، تغيّر الطقس، `0-byte GC`، الحفظ والاستعادة. | **مكتمل وقابل للتنفيذ** |
| T2 | `Tests/Foundation/VillageTests.cs` (`26` سطرًا) | `class VillageTests` | `SimulationLOD`, `VillageGeography`, القرى، التجزئة، الطرق المتبادلة، `0-byte GC`. | **مكتمل وقابل للتنفيذ** |
| T3 | `Tests/Foundation/SurvivalTests.cs` (`31` سطرًا) | `class SurvivalTests` | تكافؤ `LOD`, الوفيات الحرارية والجفاف، `CaptureSave`/`ValidateSave`/`RestoreSave`, `0-byte GC`. | **مكتمل وقابل للتنفيذ** |
| T4 | `Tests/Foundation/NavigationTests.cs` (`20` سطرًا) | `class NavigationTests` | `CrowdNavigation` A* تفادي الجدران وحركة الحشود `FreeSweep` و`0-byte GC`. | **مكتمل وقابل للتنفيذ** |
| T5 | `Tests/Foundation/SocialTests.cs` (`61` سطرًا) | `class SocialTests` | `SurvivalSocial`: المعرفة، الشائعات، حجب الرؤية `Visible`, حفظ الموارد، ثبات الهجرة، `0-byte GC`. | **مكتمل وقابل للتنفيذ** |
| T6 | `Tests/Foundation/SocialLivenessTests.cs` (`34` سطرًا) | `class SocialLivenessTests` | منع حلقات الموت وتكرار السؤال، تفادي الجمود، الاستيعاب والمراجعة الزمنية. | **مكتمل وقابل للتنفيذ** |
| T7 | `Tests/Foundation/SchedulingTests.cs` (`27` سطرًا) | `class SchedulingTests` | عدالة `UpdateRealtime`, عدم تجويع القرية الأخيرة، و`MotionTrail` (`0-byte GC`). | **مكتمل وقابل للتنفيذ** |

### ب. فحوصات Play Mode وEdit Mode (5 ملفات — تتعارض حاليًا مع وضع `Proto_*` و`Omar`)
| # | المسار الكامل | الصنف المعرف (`Main()`) | الاعتماديات والمجال | أثر الحذف والحالة الفعلية |
|---|---|---|---|---|
| T8 | `Tests/Foundation/PerformanceLiveChecks.cs` (`19` سطرًا) | `public static class FinalPerformanceProbe` | يعتمد على `WorldFoundation.Kernel` + `Runtime` (`WorldFoundationRunner`, `VillageSceneRouter`, `FoundationHud`, `SurvivorView`)؛ يغيّر السرعة إلى `100x` وينتقل بين 10 قرى. | حذفه يزيل فحص الأداء التلقائي فقط؛ **معطل حاليًا** (يتطلب قرى ومقيمين حيويين). |
| T9 | `Tests/Foundation/SocialLiveChecks.cs` (`18` سطرًا) | `public static class SocialLiveChecks` | يعتمد على `Kernel` + `Runtime` (`WorldFoundationRunner`, `SocialJournalHud`, `ResourceSiteAuthoring`, `FoundationPersistence`, `Newtonsoft.Json`)؛ يتحقق من 6 مواقع موارد مخفية بالقرية 0. | **فاشل مع الوضع الراهن** (0 مواقع موارد و0 `SurvivorView` في `Proto_01..10`). |
| T10 | `Tests/Foundation/SurvivalLiveChecks.cs` (`42` سطرًا) | `public static class SurvivalLiveChecks` | يعتمد على `Kernel` + `Runtime` (`WorldFoundationRunner`, `SurvivalComparisonHud`, `FoundationPersistence`, `UnityEngine.JsonUtility`)؛ يفحص `10` قرى × `50` `SurvivorView` (`500`) و`80` خلية. | **فاشل مع الوضع الراهن** (`Profiles: []`, و0 `SurvivorView`). |
| T11 | `Tests/Foundation/SocialSceneAudit.cs` (`3` أسطر — `1,614` حرفًا بالسطر 3) | `public static class SocialSceneAudit` | فحص Edit Mode يعتمد على `UnityEditor` (`EditorSceneManager`) و`Runtime`/`Kernel`؛ يفتح مشاهد `router.Villages` ويشترط `6` مواقع موارد/قرية و`100` `SurvivorView`. | **فاشل حتميًا** مع `Proto_01..10` (`0` موارد، `0` `SurvivorView`). |
| T12 | `Tests/Foundation/VillageSceneAudit.cs` (`29` سطرًا) | `public static class VillageSceneAudit` | فحص Edit Mode يعتمد على `UnityEditor` و`Runtime` (`WorldFoundationRunner`, `VillageSceneRouter`, `Collider`)؛ يشترط `>= 5` Colliders بكل قرية. | **فاشل حتميًا** لأن `Proto_01..10` تحوي `4` Colliders فقط (`3` Box + `1` Mesh). |

### ج. الملفات المساعدة (`Tests/Foundation/` — 2 ملفان)
- **H1. `Tests/Foundation/RunKernelTests.ps1` (`34` سطرًا):** سكريبت PowerShell يجمع ملفات `WorldFoundation.Kernel` الـ `9` مع كل اختبار (`T1..T7`) عبر Roslyn `csc.dll`، يولد `.rsp` و`.runtimeconfig.json` وينفّذ `T1..T7` داخل `Temp/FoundationKernelTests/` (لم يُشغّل في هذا التحليل التزامًا بقاعدة عدم الكتابة/التنفيذ).
- **H2. `Tests/Foundation/PerformanceNotes.md` (`29` سطرًا):** سجل توثيقي عربي من جلسة `2026-11-14` (`233` تحققًا ناجحًا، زمن انتقال القرى `0.085–0.304 s`, ونافذة `100x` بوسيط `17.87 ms`)؛ توثيق قياس سابق غير مطابق للحالة الفارغة الحالية.
