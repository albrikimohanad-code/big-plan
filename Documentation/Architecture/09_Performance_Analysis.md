# 09 — تحليل الأداء وقابلية التوسع (`Performance & Scalability Analysis`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [05_Execution_Flow.md](05_Execution_Flow.md) | [08_Simulation_Systems.md](08_Simulation_Systems.md) | [10_Technical_Debt.md](10_Technical_Debt.md)

**قاعدة التحقق:** يميّز هذا التقرير بصرامة بين **القياسات الموثقة** المنقولة من [PerformanceNotes.md](../../Tests/Foundation/PerformanceNotes.md) واختبارات GC في `Tests/Foundation/`، وبين **الاختناقات والمخاطر التحليلية** المستخلصة من قراءة الأكواد دون اختراع أرقام أداء غير مقاسة.

---

## 1. القياسات الموثقة في المستودع (حقائق مسجلة — لم تُعد قياساتها هنا)

من ملف [PerformanceNotes.md](../../Tests/Foundation/PerformanceNotes.md) (جلسة `2026-11-14` داخل Unity Editor على إعداد 10 قرى × 20 شخصية = 200 شخصية، وهي مرحلة سابقة للحالة الفارغة الراهنة):
- **زمن الإطار عند طلب 100X (نافذة 6 ثوانٍ، 331 إطارًا):** الوسيط `17.87 ms`، المئين 95 يساوي `22.46 ms`، أكبر كلفة تحديث محاكاة `14.23 ms`، وذروة إطار منفرد `112.77 ms`.
- **السرعة الفعلية تحت الميزانية:** عند طلب `100X` تقدمت المحاكاة `1.131` دقيقة في `6` ثوانٍ (`~0.19X` فعليًا عند إعداد دقيقة/ثانية)، لأن الميزانية (`6 ms` لكل إطار) تحمي معدل الإطارات بتأخير الساعة عبر `MaxVillageLagTicks`.
- **زمن انتقال القرى التسع:** `0.085–0.304` ثانية (بعد إزالة `UnloadUnusedAssets` وجدولة الخلفية).
- **اختبارات عدم تخصيص الذاكرة (GC = 0 bytes في الحالة المستقرة لنواة C#):** تؤكد اختبارات الوحدة `FoundationTests`, `VillageTests`, `SurvivalTests`, `NavigationTests`, `SocialTests`, و`SchedulingTests` أن الحلقات الدافئة في `WorldClockClimate`, `CrowdNavigation`, `SurvivalSimulation.Update`, و`MotionTrail` تخصّص `0 bytes` عند تشغيلها خارج السيناريوهات المحفّزة للـ GC الموضحة أدناه.

---

## 2. العمليات التي تتكرر كل إطار في `Runtime` (تكلفة ثابتة ومتكررة)

| المكون والدالة | ما يتكرر كل إطار (`Update`/`LateUpdate`) | الأثر المثبت |
|---|---|---|
| `VillageEnvironment.Update()` (`L43-72`) | 1. يستدعي `EnsureCohortSpawned()` (`GetComponentsInChildren<SurvivorView>(true)` + `FindAnyObjectByType<WorldFoundationRunner>`)<br>2. يستدعي `SynchronizeExpandedCohort()` (مكررًا نفس البحثين!)<br>3. يستدعي `FindAnyObjectByType<WorldFoundationRunner>()` للمرة **الثالثة**<br>4. يستدعي `Present(...)` | **3×** `FindAnyObjectByType`, **2×** تخصيص مصفوفة `SurvivorView[]`، وتكرار حسابات الطقس |
| `VillageSceneRouter.Update()` (`L180`) | يستدعي `Environment.Present(Runner.World, CurrentVillage, ViewCamera)` | **تنفيذ `Present()` مرتين كل إطار** (مع `VillageEnvironment.Update`) |
| `FactionTerritoryView.Update()` (`L199-413`) | لكل فصيل نشط يستدعي `EnsureInternalFocalStructures` $\rightarrow$ `3 × GetTerrainHeight()`؛ ولكل حيوان (`Fauna.Y == 0`) يستدعي `GetTerrainHeight()`؛ وبناء سلاسل نصية لـ `TerritoryName`؛ وإذا غاب الـ Canvas يستدعي `GameObject.Find` + `FindAnyObjectByType<Canvas>()` | **كارثي عند غياب `Terrain.activeTerrain`** (الوضع الحالي!) لأن `GetTerrainHeight()` يشغّل `Physics.RaycastAll` + `GetComponentInParent` في حلقات كل إطار |
| `FactionTerritoryAuthoring.Update()` (`L118-124`) | `[ExecuteAlways]` يفحص تغير مواقع كل `BoundaryMarkers` لكل منطقة نشطة | فحوصات Transform كل إطار لكل منطقة |
| `SurvivorView.Update()` (`L148-452`) | لكل ساكن مرئي: يستدعي `EnsureVisionCone()` (`GetComponentInChildren<VisionConeView>` كل إطار)، و`GetComponent<Collider>()` عند الموت/الاستيقاظ، و`Array.Find` مع closure في `CheckProximityInteractions`، ومع الركض يطلق `EmitNoise` كل إطار | عند 500 شخصية: `500 × GetComponentInChildren` + `500 × MaterialPropertyBlock` + حتى `500` draw call لـ `TextMesh` |
| `SocialJournalHud.Update()` (`L883-933`) | يحدث نص `TacticalAvatarBar` و6 أزرار مهارات (`HandleSkillHotbar`) بسلاسل نصية مخصصة كل إطار، ويشغّل `UpdateSelectionRing()` (`Terrain.SampleHeight`) كل إطار أثناء فتح اللوحة | تخصيصات GC متواصلة كل إطار عند تملك الشخصية أو فتح اللوحة |
| `VisionConeView.Update/LateUpdate()` | يشغل 64 `RaycastCommand` في Job System ثم يرفع 65 رأسًا + **189 فهرس مثلثات ثابتة** + `RecalculateBounds()` لـ `coneMesh` كل إطار لكل مخروط نشط | رفع مثلثات زائدة كل إطار + استطلاع `Keyboard.current` لكل نسخة |

---

## 3. الاختناقات الخوارزمية عند زيادة عدد الشخصيات ($O(N^2)$)

تشير `SurvivalExperiment.Enable500Benchmark` إلى طموح دعم **500 ساكن في القرية الواحدة** (أو 500 في 10 قرى = 50/قرية في `SurvivalLiveChecks`). في النواة الحالية، تتحول عدة خوارزميات إلى تعقيد **تربيعي $O(N^2)$** عند زيادة $N$ في القرية الواحدة:

1. **التصادم الكاسح `CrowdNavigation.FreeSweep` (`CrowdNavigation.cs:132-153`):**
   - بدون شبكة مكانية (`Spatial Hash`)، يمسح `FreeSweep` جميع `states.Length` ($N$) لكل خطوة حركة.
   - بما أن `MoveResidents` ينفذ `10` خطوات فرعية (`0.1s`) في النبضة الواحدة، فإن **نبضة 1-ثانية واحدة لـ 500 ساكن تُجري $\ge 10 \times 500 \times 500 = 2,500,000$ فحصًا ثنائيًا** (وقد يتضاعف عند إعادة التخطيط في `Occupancy` والـ `Yielding` التربيعي).
2. **مسح الإدراك في `SocialTick` (`SurvivalSocial.cs:665-806`):**
   - كل `3` ثوانٍ، يفحص كل مقيم حي الرؤية `Visible()` (مشي على خلايا `NavigationGrid`) نحو كل مواقع الموارد **وكل المقيمين الآخرين $N-1$**. عند $N=500$: ما يصل إلى **~250,000 فحص خط رؤية على الشبكة** في نبضة الإدراك الواحدة، إضافة لحلقات عمل تعاوني $O(N^2)$ لكل مورد (`L475-499`).
3. **اتخاذ القرار في `DecideSocial` و`ChooseContact` (`SurvivalSocialDecisions.cs`):**
   - تمسح `ChooseContact` (`110-122`)، وكشف الجثث (`257-315`)، و`DecideMarket` (`1325-1331`)، و`RestClearOfResources` (`200-207`) مصفوفة المقيمين خطيًا $O(N)$ **لكل مقيم في كل نبضة** $\leftarrow$ $O(N^2)$ في النبضة الواحدة!
4. **حلقة رؤية التخفي `UpdateTacticalPerception` (`SurvivalSimulation.cs:1106-1301`):**
   - عند وجود أي جثة غير مدفونة (`!r.Alive && !r.Buried`) أو ثائر (`Revolting`) في القرية، يدخل **جميع** السكان حلقة فحص `HasLineOfSight` (Bresenham) ضد جميع السكان الآخرين ($O(N^2)$ في كل نبضة!).
   - كذلك في `SurvivorView.HandlePossessedInput` (`L512`), الركض يبث ضجيجًا كل إطار يقلب السكان إلى `AlertState.Yellow` (`isGuard` يصبح `true` في `L1195`)، فيفعل الحلقة التربيعية فورًا.
5. **مسح الجار `UpdateFactions` (`SurvivalSocial.cs:1582, 1774`):**
   - فحوصات $O(N^2)$ للتحقق من وجود حراس أو متعاونين قرب كل مقيم بعد الدقيقة `1440`.

---

## 4. استهلاك الذاكرة وتخصيصات جمع القمامة (`Memory & GC`)

### أ. استهلاك الذاكرة الكامن ($O(N^2)$ Memory)
- **`SocialAgentState.Relations[cohort]` و`SharedRumours` (`SocialModels.cs:223`, `SurvivalSocial.cs:44, 2336`):**
  - لقرية فيها `N=500`: يخصّص `Relations` عدد `250,000` كائن `SocialRelation` على الـ Heap + `250,000` مصفوفة `int[sites.Length]` + (عند انتشار الشائعات لأول مرة في `Gossip:2336`) مصفوفات `new int[500]` لكل زوج! إذا انتشرت الشائعات بين الجميع، سيستهلك `SharedRumours` وحده مئات الميغابايت في القرية الواحدة.
- **`HabitatState` Pre-allocation (`SurvivalModels.cs:578-606`):** يخصص `16` موقع ماء + `24` حقلًا + `32` حيوانًا + `16` ضوضاء + `16` مهمة + `6` كائنات ملكية لكل قرية حتى لو كانت غير مستخدمة.

### ب. تخصيصات GC المؤكدة
1. **في النواة (خارج المسار الساخن المعتاد، أو عند تحفيزها):**
   - `Gossip` (`SurvivalSocial.cs:2336`): يخصص `new int[cohort]` عند أول شائعة بين أي زوج.
   - النبضة الأولى في `UpdateTacticalPerception` (`SurvivalSimulation.cs:1128`): يستدعي `EnsureSkills()` مخصصًا `TacticalSkillRecord[7]` لكل مقيم حي.
   - `ValidateSave` (`SurvivalSimulation.cs:708`) و`ValidateSocial` (`SurvivalSocial.cs:2713-2716`): يخصص 4 مصفوفات `double[]` مؤقتة **لكل مقيم** عند التحقق.
   - `WorldClockClimate.ConfigurationHash()` (`WorldFoundationSystems.cs:120-137`): غير مخبأ ويعيد بناء `StringBuilder` وقوائم عند كل حفظ/تحقق.
   - `ExpandVillageSlot` / `ExpandSocialAgent`: `Array.Resize` + إعادة تخصيص `Relations` لكل السكان عند هجرة تزيد السعة.
2. **في `Runtime` والواجهات (تخصيصات متكررة):**
   - `DialogueLexicon.Compose` (`L113,121,130,165,187`): يخصص `new string[]` و`Substring` مع كل حدث منسق.
   - `SocialJournalHud`, `FoundationHud` (`PopulationLine`), `SurvivalComparisonHud`, `WorldTravelersHud` (عند فتح الدرج), `ResourceSiteAuthoring`, `BuildingAuthoring`, `SurvivorView` (تسميات 2Hz): سلاسل نصية مُستكملة `$"..."` بشكل متكرر.
   - `FactionTerritoryAuthoring`: `Physics.RaycastAll` + مصفوفات الـ Mesh (`ToArray()`, `Triangulate` `new int[n]`) عند إعادة البناء.
   - **تسريب مواد GPU/Materials (بلا `Destroy`):** `VisionConeView` (`L66-68`, يعيد الإنشاء عند كل تبديل تملك), `TacticalNoiseRenderer` (`16` مادة غير مشتركة), `PlayerSquadHud` (`ghostMaterial` غير محرر في `OnDestroy`), `ModularCharacterView.ApplyMergedMaskToRenderer` (`Texture2D` لو فُعّل).
   - **إنشاء/إتلاف الكائنات:** استخدام `DestroyImmediate` أثناء التشغيل في `FactionTerritoryAuthoring`, `FactionTerritoryView`, و`VillageEnvironment.PurgeAllVisualEntities()`; وإعادة تدوير تدمير وإنشاء `VisionCone` عند كل `Possess`/`Unpossess`.

---

## 5. تقييم فصل المحاكاة وتوزيع التحديثات (`Time-Slicing & Decoupling`)

- **إمكانية فصل المحاكاة عن التمثيل المرئي:**
  - **ممتازة في طبقة النواة للقرى الـ 9 الخلفية:** المحاكاة المنطقية تعمل دون أي `GameObject` أو `Scene` محمّل (مؤكد).
  - **مقيّدة في القرية النشطة:** بسبب اعتماد `SurvivorView` التفاعلي على كتابة الحالة مباشرةً، واعتماد `VillageSceneRouter` على تصريف نبضات القرية المختارة قبل الدخول، وعودة `SurvivalComparisonHud`/`FoundationPersistence` لطلب `Update(true)` الحاجز للخيط الرئيسي.
- **توزيع التحديثات على فترات زمنية (`Time-Slicing`):**
  - `WorldFoundationRunner` + `UpdateRealtime(maxTicks, milliseconds)` يطبقان **توزيعًا فعليًا بميزانية زمنية (`6 ms`)** مع بوابة ضغط إرجاعي (`MaxVillageLagTicks = 2`) لمنع تراكم الدين في القرى الخلفية.
  - **محدوديتان حرجتان مثبتتان:**
    1. **النبضة الواحدة غير قابلة للتجزئة (`indivisible tick`):** في قرية فيها 500 ساكن (أو حتى 10 قرى مزدحمة بالمسارات وتفاعلات $O(N^2)$)، قد تتجاوز نبضة واحدة من `CatchUp` حاجز `6 ms` بكثير قبل فحص الوقت في `L321`!
    2. **`TickWorldTransit` غير مقيدة بالميزانية (`SurvivalSimulation.cs:308-313`):** تنفذ جميع نبضات القوافل دفعة واحدة قبل حلقة `Stopwatch`؛ و`UpdateRealtime` تتجاهل `SimulationLOD` (`Nearby`/`Distant` intervals) محوّلةً العمل إلى دورة متساوية بين كل القرى.
- **ملاحظة خاصة بالـ Shaders والشخصيات المعيارية:** `ModularCharacterView` يستخدم `SetPropertyBlock` مما يكسر `SRP Batcher`؛ و`CharacterBodyMaskURP` / `CharacterWardrobeMaskURP` يفتقران لـ `DepthOnly`/`DepthNormals` (ما يعيق `SSAO` المفعّل في `PC_Renderer.asset`) ويدفعان ملابس غير شفافة لطابور `AlphaTest` ويمارسان `clip()` معطلًا لـ Early-Z.
