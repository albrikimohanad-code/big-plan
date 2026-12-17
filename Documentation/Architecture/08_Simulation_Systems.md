# 08 — أنظمة المحاكاة (`Simulation Systems`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [05_Execution_Flow.md](05_Execution_Flow.md) | [06_Data_Flow.md](06_Data_Flow.md) | [11_System_Status.md](11_System_Status.md)

فيما يلي فحص دقيق لجميع أنظمة المحاكاة المطلوبة، دون افتراض وجود أي نظام مسبقًا، وبالاستناد الحصري إلى التنفيذ الفعلي في الكود والأصول.

---

## 1. الشخصيات وخصائصها (`Character Profiles & Traits`)
- **الآلية:** تُعرّف في `SurvivorTraits` (`SurvivalModels.cs:357-369`) عبر `SurvivorProfile` (`ClothingProfile` يزود `Insulation` و`Waterproofing` في `OnValidate()`). تشمل السمات البيولوجية (`MaxHealth`, `Metabolism`, `ColdTolerance`, `HeatTolerance`, `Insulation`, `Waterproofing`, `FoodCarryCapacity`, `WaterCarryCapacity`), النفسية (`Prudence`, `Frugality`, `Endurance`, `Sociability`, `Cooperation`, `Generosity`, `Secrecy`, `Envy`, `Gossip`), والروتين (`IsNightGuard`, `AssignedShelter`, `InitialCoins`). أما `CharacterDNA` (`49` بايت) فينتمي للعرض فقط في `ModularCharacterView`.
- **المدخلات / المخرجات:** تدخل إلى `SurvivalSimulation` وتُخزن في `profiles[]` و`villageProfiles[][]`.
- **الحالة:** **مكتمل برمجيًا في النواة، لكنه غير مزود بالبيانات في المشروع الحالي** (`Profiles: []` في `SurvivalExperiment.asset` ومجلد `Population/Profiles/` فارغ؛ و`InitialCoins == 0` يُستبدل قسرًا بـ `12.0` في `SurvivalSimulation.cs:90`).

## 2. السكان (`Population & Dynamic Slots`)
- **الآلية:** لكل قرية مصفوفة `HabitatState.Residents[]` تُبنى من `HabitatDefinition.Placements[]`. يمكن توسعتها ديناميكيًا عبر `ExpandVillageSlot()` (`SurvivalSimulation.cs:2570`) + `ExpandSocialAgent()` (`SurvivalSocial.cs:2724`) بمقدار `MaxVisitors = 8` محجوز في `CrowdNavigation` (`MaxVillagePopulation = 64` معرف ولا يُفرض). كما توجد تهيئة اختبارية لـ 500 ساكن للقرية في `SurvivalExperiment.Apply500BenchmarkConfiguration()`.
- **الحالة:** **مكتمل برمجيًا مع خلل خطير عند التحميل** (`RestoreSave:803` يترك `Placements` بـ `null` بعد التوسيع؛ و`ValidateSocial:2674` يرفض التوسيع).

## 3. الاحتياجات والدوافع (`Needs, Metabolism & Physiology`)
- **الآلية (`SurvivalSimulation.Step`, `555-621`):** تحسب النبضة الثابتة (`1s` افتراضيًا) تراكم `Hunger` (`3/hr`) و`Thirst` (`5/hr`) و`Fatigue` (متناسبًا مع المشي/العمل)، وتتحلل `PlantNutrition`, `AnimalNutrition`, `WaterToxicity`, وتتحكم `BodyTemperature` استجابةً لدرجة حرارة المناخ والبلل `Wetness` والعزل (`Insulation` + المأوى)، وتراكم ساعات المجاعة والجفاف (`StarvingHours`, `DehydratedHours`)، وتطبق 5 قنوات ضرر و`RecoveryPerHour` و`MortalityCause` دقيق عند نفاد `Health`. أما اجتماعيًا فتتصاعد أو تنحسر `Desperation` في `SocialTick` (`SurvivalSocial.cs:646-661`)، بينما تتحدث `BetrayalReadiness` من الاستياء والثقة في `SurvivalSocialDecisions.cs:430, 524` (وتتناقص مع `DefenseLeague` في `SurvivalSocial.cs:1294`).
- **الحالة:** **مكتمل ومختبر جيدًا** (مع عيوب: النوم في العراء يتجاهل شرط `!atHome` عند `Step:577-586` فيمنح عزل المأوى المعين للشخصية — بما فيه عزل `House` الكامل `1.2` لمن سكنه بيت؛ وسوء التغذية يُصنَّف موتُه `ColdExposure` عند `Step:572, 614`).

## 4. اتخاذ القرارات (`Decision-Making & AI`)
- **الآلية:** مساران في `CatchUp`:
  1. إذا `DiscoveryEnabled == false`: `SurvivalSimulation.Decide` (`417-432`) البسيط (اشرب/كل/نم بناءً على إحداثيات ثابتة).
  2. إذا `DiscoveryEnabled == true`: `DecideCircadian` (`SurvivalSocialDecisions.cs:752-1008`) — هجين من أولوية طوارئ حادة (`Hunger/Thirst > 75` أو `Critical >= 80`)، وحسابات منفعة (`uRevolt`, `uMigrate`, `uWater`, `uFood`, `uPatrol`, `uSleep`)، ثم تحويل إلى معالجات فترات اليوم (`NightSleep`, `Breakfast`, `MorningWork`, `Lunch`, `AfternoonWork`, `Market`, `EveningSocial`) مع شلال الأولويات التفاعلي في `DecideSocial` (`244-718`).
- **الحالة:** **مكتمل تشغيليًا للبقاء والتفاعل الأساسي، لكن طبقة المنافع في `DecideCircadian` جزئية** (معظم `DayPhase` ثابتة، و`uWork` يُحسب ولا يُختار أبدًا خارج نوبات العمل).

## 5. المهام والوظائف (`Jobs, Labor Contracts & Patrols`)
- **الآلية:** يتناوب العمال على `Working` (توليد موارد تعاونية في `SocialTick:424-500`) ثم `Gathering`. تدعم عقود العمل (`LaborContractKind`: `ExploitedLabor` 20/80، `FairCooperation` 50/50، `CharitableRelief` 100% للعامل، `WageLabor` أجر `0.5` عملة) مع قدرة العامل المستغَل على التمرد في `DecideWorkShift` (`Decisions:1212-1240`). الحرس الليلي (`IsNightGuard`) يدورون بين `PatrolFrom` و`PatrolTo`.
- **الحالة:** **مكتمل للعقود والتعاون والحراسة الليلية** (مع ثغرة أن تمرد الاستغلال لا يمسح `OwnedResource` من رب العمل السابق، وفرض عقود `MerchantGuild` لا يحدّث قائمة الموظفين؛ كما أن مهام الزراعة/الصيد/الطبخ `TendingCrop`/`HuntingFauna`/`CookingMeal`/`BoilingWater` ميتة).

## 6. العلاقات الاجتماعية (`Social Relations, Epistemology & Rumours`)
- **الآلية:** مصفوفة علاقات ثنائية `Relations[cohort]` تحتوي `Trust`, `Affinity`, `Resentment`, `Suspicion`, `Credibility`, وتاريخ آخر لقاء وتحديثات الموارد/الشائعات لمنع التكرار (`SharedResources`, `SharedRumours`). يتم التواصل في `Meet` (`SurvivalSocial.cs:2004-2093`)، تبادل مواقع الموارد مع تتبع المصدر والموثوقية والقفزات (`Witnessed`/`Hearsay`/`Inference`), مواثيق البحث المشترك (`SearchPacts`)، وإطلاق الشائعات (`Gossip:2315-2366`).
- **الحالة:** **مكتمل ومختبر بقوة** في `SocialTests` و`SocialLivenessTests` (ملاحظة: `Credibility` تزداد فقط ولا تنقص أبدًا).

## 7. الاقتصاد والموارد (`Economy, Resources, Trade & Public Warehouse`)
- **الآلية:**
  - **مواقع الموارد (`ResourceSiteDefinition` / `SocialHabitatState.Stock[]`):** محدودة السعة، تتجدد يوميًا وتتأثر بصعوبة التضاريس/المناخ (`VillageGeography.ResourceDifficulty`).
  - **التجارة (`TryTrade`, `SurvivalSocial.cs:2195-2314`):** مقايضة سلع متبادلة أو شراء بـ `Coins` بسعر ديناميكي (`FoodCoinPrice`/`WaterCoinPrice` عبر `2 * (Capacity+1)/(Stock+1)` محصورًا بـ `0.5..5.0`).
  - **الفصائل والمستودع العام:** `FactionState` تملك مخزنًا وتجمع ضرائب حماية (`SyndicateGang`) أو توزع حصصًا؛ والمستودع العام `HasPublicWarehouse` يدعم الإيداع الخيري لكن ثورة احتكار المستودع معطلة لأن `WarehouseKeeper` دائمًا `-1`.
- **الحالة:** **جزئي:** التجارة الثنائية والموارد تعمل، لكن `CurrencyMode.MetallicCoin`/`VillageCredit`، `CalculateDynamicPrice`، `RegionalEconomyAuthoring`، وبناء المرافق (`BuildingOwnershipState.AddContribution`) غير متصلة/ميتة.

## 8. المخزون (`Inventory`)
- **الآلية:** يحمل كل ساكن `SurvivorState.Food`, `Water`, `Coins`, `HomeStoredFood`, `HomeStoredWater`, `QuestItem`, و`QuestInventory[8]`. هناك أيضًا `PlayerSquadInventory` (`Food`, `Water`, `Coins`, `Lockpicks`, `Medicine` في `SurvivalModels.cs:268-276`) داخل `PlayerSquadState.SharedInventory`.
- **الحالة:** **مخزون الفرد نشط**؛ **مخزون الفرقة المشترك `SharedInventory` غير مستخدم نهائيًا** (`ExecuteSkill` يتجاهل `Lockpicks` و`Medicine`).

## 9. الزمن (`Time & Calendar`)
- **الآلية:** `WorldClockClimate` يدير `Minutes` خطيًا (`1440` دقيقة/يوم، `4` مواسم × `DaysPerSeason=30`) مع حتمية دقيقة عند حواف الساعات (`HourPassed`) والأيام (`DayPassed`) وفترات الطقس (`WeatherIntervalMinutes=180`). يدعم `WorldFoundationRunner` سرعة `0..100x` عبر مقبولية زمنية مضبوطة بميزانية `6ms` و`MaxVillageLagTicks = 2`.
- **الحالة:** **مكتمل ودقيق حتميًا** (بشرط بقاء استهلاك القرى ضمن ميزانية الإطار).

## 10. المناطق والمواقع (`Regions, Buildings & Territories`)
- **الآلية:** جغرافيا عالمية (`VillageGeography`: إحداثيات بالكيلومترات، ارتفاع، مياه عذبة، `RoadConnections`)؛ ومناطق داخلية (`TerritoryNodeRecord[64]`، ملكية خلايا `NavigationGrid.CellOwnerResident`، و`FactionState[8]` بمراكز ونصف قطر ديناميكي). المبانى في المشهد (`BuildingAuthoring`) تحسب عدد المنازل/الخيام الشاغرة وإحداثيات السوق/المستودع وقت الخبز فقط.
- **الحالة:** **مناطق الفصائل والعشب المنزلي نشطة؛ أما واجهات السيادة والتبعية والعمل السري الـ `6` (`ConfederateTerritory`, `SubjugateTerritory`, `CollectVassalTribute`, `CreateClandestineCell`, `TryGetTerritoryForObserver`, `EvaluatePursuitKinematics` في `SurvivalSocial.cs:171-384`) فمخطط لها فقط بلا مستدعين** (بينما `CascadeLiberation` تُستدعى داخليًا عند حل فصيل في `L865`).

## 11. الحركة والملاحة (`Movement & Navigation`)
- **الآلية:** شبكة خلايا ثمانية الاتجاهات `NavigationGrid` + A* ثنائي الكومة في `CrowdNavigation` + حجز `Occupancy` لـ 3 خلايا للأمام + تفادي تصادم مستمر `FreeSweep` (`AgentRadius*2 + 0.02`) + بوابات تنقل `WorldTransitState` بين القرى (`3.42 km/h`).
- **الحالة:** **مكتمل داخل النواة** (`CrowdNavigation`)، **لكنه معزول عن متحكمي الشخصيات المعيارية** (`PlayerCharacterController`, `VillageNPCController` يتحركان عبر `Transform` مباشرة دون `NavigationGrid`).

## 12. التفاعل والصراعات (`Interactions, Stealth & Combat`)
- **الآلية:**
  - تفاعلات اجتماعية/اقتصادية: تحذيرات السيطرة على الموارد (`Threatened`)، استغلال، تمرد عمالي، تسريب مخابئ (`SecretLeaked`)، سرقة الجثث ودفنها.
  - تفاعل تكتيكي وتسلل (`SurvivalSimulation.cs:894-1419`): 3 وضعيات (`Stand`, `Crouch`, `Prone`)، انبعاث ضجيج (`NoiseEvents[16]`)، مخاريط رؤية بزاوية `80°` ومدى `16m` عبر `HasLineOfSight` (Bresenham)، عداد ارتياب (`Green`/`Yellow`/`Red`), شهود الجرائم، و6 مهارات (`Whistle`, `Lockpick`, `SilentTakedown`, `FirstAid`, `ThrowingKnife`, `SprintBurst`).
- **الحالة:** **جزئي:** الضوضاء والرؤية والمهارات تعمل أرقامها، لكن الحرس المرتاب لا يذهب أبدًا لتفقد `InvestigateX/Z`، و`SprintBurst` لا يزيد السرعة، و`TacticalNoiseRenderer` غير موجود بالمشهد.

## 13. التجنيد والتحكم بالشخصيات (`Recruitment & Player Control`)
- **الآلية:** يملك نظام الفرقة `PlayerSquadState` (حتى 4 أعضاء)، تبديل التحكم (`SwitchControlledSquadMember`), وتخطيط الظل الموقّت (`QueueShadowAction` + `ExecuteSynchronizedShadowActions`). التملك عبر `SurvivorView.PossessAvatar` و`CharacterSelectionModal` (`v01_p01`).
- **الحالة:** **جزئي/مكسور في التشغيل:**
  - `RecruitCompanion` و`DismissCompanion` **بلا أي مستدعٍ** (لا يمكن تجنيد الأعضاء `1..3` في اللعب).
  - تخطيط الظل يفقد `SquadControlled` عند الوصول إذا كانت `DiscoveryEnabled=true` (`SurvivalSimulation.cs:549`).
  - وجود نظام تحكم موازٍ منفصل تمامًا في `PlayerCharacterController` (`SinglePlayer` في `WorldFoundation.unity`).

## 14. القصص والأحداث (`Stories, Quests & Event Logging`)
- **الآلية:** مصفوفة `CausalQuestNode[16]` تنفذ قصة واحدة مبرمجة نصيًا (`"Save Sick Mother"` — أم مريضة في القرية 0 تحتاج `"MountainHerb"` قبل مهلة بيولوجية). الأحداث اليومية تُسجل كسجلات رقمية في `Journal[256]` وتُحوّل إلى جمل في `DialogueLexicon`.
- **الحالة:** **أولي صلب (`Prototype`) للمهام** (`EnableStoryQuests: 0` في المشهد الرئيسي حاليًا)، و**كامل لتسجيل الأحداث** (عدا نقص 12 نمطًا في `DialogueLexicon.asset`).

## 15. مستويات تفاصيل المحاكاة (`Simulation LOD`)
- **الآلية:** ثلاثة مستويات (`Active`, `Nearby`, `Distant`) يحددها البعد عن القرية المختارة (`NearbyRadiusKm = 18`).
  - **في `WorldClockClimate.AdvanceTo`:** يحسب الطقس والحرارة بتواتر `0` / `15` / `60` دقيقة (مع التحقق عند كل فترة طقس للأحداث).
  - **في `SurvivalSimulation.Update` (غير المتصل):** يجمّع نبضات القرى الخلفية حتى بلوغ `15` / `60` دقيقة دون تغيير المعادلات.
  - **في `SurvivalSimulation.UpdateRealtime` (التشغيل الحي):** **لا يستخدم `SimulationLOD` إطلاقًا** — ينفّذ Round-Robin مستمرًا بميزانية `6ms` لكل القرى.
- **الحالة:** **مكتمل للمناخ وللتحديث غير المتصل؛ مستبدَل بالجدولة الدوارة الحية في `UpdateRealtime`**.

## 16. الحفظ والاسترجاع (`Save & Restore`)
- **الآلية:** حفظ JSON كامل عبر `FoundationPersistence` (`PopulationWorldSave v5` + `FoundationSave v1` + `SurvivalSnapshot v7`) مع تحقق مزدوج قبل أي تعديل (`ValidateSave`) وتبديل ذري (`.tmp`/`.bak`).
- **الحالة:** **مكتمل على مستوى النواة (للقرى الثابتة)، لكنه هش مع القرى المتوسعة (`ExpandVillageSlot`)، وغير مربوط بتحديث واجهة المشهد بعد التحميل، ويفتقد 17+ نوعًا في `link.xml`**.

## 17. إدارة الشخصيات غير النشطة (`Inactive, Dead, Departed & Unloaded`)
- **الآلية:**
  - **القرى غير المعروضة (مشاهد مفرغة):** تُحاكى فيزيولوجيًا واجتماعيًا وملاحيًا بالكامل في النواة ضمن دورة `UpdateRealtime` بدون أي كائنات `GameObject`.
  - **الموتى (`!Alive`):** يتوقفون عن الحركة والاستهلاك؛ تبقى جثثهم قابلة للملاحظة والنهب والدفن (`Buried`), وقد يُعاد استخدام خاناتهم في `CompleteTransitArrival`.
  - **المغادرون والمسافرون (`Departed` / `WorldTransitState`):** ينفصلون فورًا إلى لقطة `StateSnapshot` ويُحدَّث جوعهم وعطشهم وصحتهم حتى الوصول أو الموت في الطريق (مسار `TransferMigrant` البديل في `SocialTick` ميت).
- **الحالة:** **مكتمل مبدئيًا، لكن مسار الوصول (`CompleteTransitArrival`) يعاني أعطال تنظيف متقدمة** (لا يصفّر `SocialAgentState` ولا `Buried`، ويلوّث `profiles[]`).
