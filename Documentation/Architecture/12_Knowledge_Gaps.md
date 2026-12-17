# 12 — المعلومات غير المؤكدة والناقصة (`Knowledge Gaps & Unverified Areas`)

> **الروابط المرتبطة:** [00_Index.md](00_Index.md) | [10_Technical_Debt.md](10_Technical_Debt.md) | [11_System_Status.md](11_System_Status.md)

التزامًا بقواعد الدقة والشفافية في الفصل بين الحقائق المرصودة وما لم يُفحص أو لم يثبت عمليًا، يوثق هذا الملف كل الحدود التي واجهت التحليل.

---

## 1. الملفات والمحتويات التي لم تُحلل تفصيليًا وأسباب ذلك

| المسار / الفئة | سبب عدم التحليل التفصيلي | الأثر على الفهم المعماري |
|---|---|---|
| الأصول الفنية الخام في `Assets/_Project/Art/` (مجسمات `.obj`, `.mtl`, `.fbx`, إكساءات `.png`, `.jpg`, `.webp`, ومواد `.mat` باستثناء عينات `M_MPFB_*` و`M_ManBase_Skin.mat`) | ملفات فنية/ثنائية خارج نطاق الكود البرمجي أو كبيرة الحجم (`ManBase.fbx` 21MB، `UAL1_Standard.fbx` 25MB، مئات مجسمات `NatureKit` و`MedievalVillage`) | لم يُفحص هيكل العظام داخل ملفات FBX أو خرائط UV/Vertex Color فيها ثنائيًا (تم الاعتماد على كيف يستهلكها `CharacterSetupBuilder` و`ModularCharacterView` و`Shaders`) |
| `Assets/_Project/Art/Characters/Wardrobe_Ddog/*.json` و`.fbx` ومقاطع `Proto_Walk.anim` / `Proto_Animator.controller` | بيانات تصدير Blender/Ddog ثنائية وملفات Animation YAML | لم تُفحص كل حالة انتقال في `Proto_Animator.controller` سطرًا بسطر |
| المحتوى الكامل لـ `Sandyan.unity` (`49.7 MB`, `1,437,852` سطرًا) و`Greybox_Playground.unity` (`9.15 MB`, `185,790` سطرًا) | الحجم الهائل للملفين؛ فُحصا عبر استعلامات موجهة للـ `m_Script`, `m_SourcePrefab`, `VillageEnvironment`, `ResourceSiteAuthoring`, وغياب `Terrain` (`!u!218`) | أسماء كل مجسم بيئي أو prop فردي داخل هذين المشهدين لم تُسرد، لكن تم التحقق من جميع السكربتات والمكونات المربوطة |
| كل كتل `RectTransform` لخلايا الجدول الـ 80 في `WorldFoundation.unity` (`17,105` سطرًا) | عناصر UI بصرية متكررة (`Row X cell Y`)؛ تم التحقق من كل مكون `WorldFoundation.*` وروابط أزرارها ومواصفات `CanvasScaler` | لا يوجد نقص وظيفي في فهم البنية؛ فقط لم تُدقق الإحداثيات البصرية لكل خلية واجهة على الشاشة |
| `Assets/TerrainSampleAssets/`, `Assets/HDRPDefaultResources/`, `Packages/` (شفرة حزم Unity الداخلية) | مكتبات وحزم خارجية، وتأكد من البحث أن `_Project` لا يستورد `TerrainSampleAssets` أو `HDRPDefaultResources` | مستبعدة عمدًا وفق قاعدة التحليل |
| `scratch/` (أدوات Blender وملفات MPFB2 المضغوطة والصور التجريبية) | ملفات مساعدة ومؤقتة خارج خط التشغيل | لم تُحلل لأنها لا تدخل في تجميع أو تشغيل Unity |
| `Tests/Foundation/RunKernelTests.ps1` — **عدم التنفيذ الفعلي** | الالتزام بقاعدة عدم تعديل المشروع أو إنشاء ملفات في `Temp/FoundationKernelTests` خلال مرحلة التحليل الساكن | لم تُرصد نتائج تشغيل حية حديثة للاختبارات؛ الأرقام المذكورة في [09_Performance_Analysis.md](09_Performance_Analysis.md) منقولة نصيًا من `PerformanceNotes.md` المؤرخ `2026-11-14` |
| **تشغيل Unity Editor Play Mode / Profiler الفعلي** | التحليل ساكن بالكامل دون تشغيل المحرر أو قياس CPU/Memory Profiler حي | لا توجد قياسات زمن إطارات فعلية لـ 500 شخصية مع `SocialRules.Enabled = true` أو مع `Proto_01..10` الحالية |

---

## 2. التناقضات المكتشفة في التوثيق والملفات وحسمها

1. **التناقض بين `README.md` والوضع الراهن على القرص:**
   - `README.md` يذكر `Population/Profiles`, `100` مقيمًا، و`SimulationLOD` التي تجمّع القرى البعيدة.
   - **الحسم المؤكد:** الواقع الحالي على القرص هو `SurvivalExperiment.asset` بقرية واحدة (`Omar`) و`Profiles: []`، ومجلدا `Profiles/` و`Navigation/` فارغان، ودالة التشغيل الحي `UpdateRealtime()` لا تستخدم `SimulationLOD` بل تدير Round-Robin مستمرًا كما يوضح `PerformanceNotes.md` وتعليق `SurvivalSimulation.cs:358`.
2. **التناقض الظاهري في `SocialSceneAudit.cs` (3 أسطر):**
   - طول الملف 3 أسطر لا يعني أنه فارغ؛ السطر الثالث مضغوط بـ `1,614` حرفًا يمثل تدقيق Edit Mode كاملًا لكنه يفشل أمام الحالة الحالية للأصول.
3. **التناقض حول `CharacterDNA` (25 بايت vs 49 حقلًا) و`ModularCharacterView` (7 slots vs 8 و49 blendshapes vs 66):**
   - **الحسم المؤكد:** التعليقات قديمة؛ الأعداد الفعلية في الكود هي `49` حقلًا في `CharacterDNA`، و`8` خانات في `CharacterWardrobeSlot`، و`66` وزنًا في `BlendShapeSlot`.
4. **التناقض حول التضاريس في `Sandyan.unity`:**
   - وجود `Assets/New Terrain.asset` محدّثًا بتاريخ `2026-12-01` مقابل غياب `Terrain` داخل `Sandyan.unity` ووجود `Flat_Ground_Fallback`.
   - **الحسم المؤكد:** `SandyanLevelBuilder.cs:99` يستدعي `CharacterSetupBuilder` الذي يفتح `Sandyan.unity` عبر `OpenSceneMode.Single` قبل `SaveScene` (`L106`)، فيضيع ربط `New Terrain.asset` من المشهد في الذاكرة.

---

## 3. أسئلة معمارية وتصميمية مفتوحة (لا يمكن الجزم بها من المشروع وحده)

1. **ما المعمارية المستهدفة للقرى والشخصيات؟**
   - هل القرى المعتمدة مستقبلًا هي `Proto_01..10` أم `Sandyan` أم عالم يجمعها؟ وهل سيُستبدل `SurvivorView` (الكبسولات) بـ `ModularCharacterView` (الشخصيات البشرية المتحركة) أم سيبقى أحدهما؟
2. **ما هو طور اللعب الأساسي المقصود عند التشغيل؟**
   - هل تبدأ اللعبة في خريطة العالم (`WorldFoundation.unity` مع `AutoEnterFirstVillage = 0`) أم مباشرةً في قرية البطل `v01_p01` مع `CharacterSelectionModal`؟ وهل البطل يتحكم به عبر `SurvivorView.PossessAvatar` أم `PlayerCharacterController`؟
3. **ما السعة السكانية الحقيقية المستهدفة؟**
   - تتضارب الإشارات بين `10` مقيمين للقرية (`ProtoVillageProfile`, `SurvivalExperiment.asset.bak` = `100` بالإجمالي)، و`50` للقرية (`SurvivalLiveChecks` = `500` بالإجمالي)، و`500` للقرية الواحدة (`SurvivalExperiment.Apply500BenchmarkConfiguration()`). تحديد السعة المستهدفة يحسم أولوية إعادة هندسة الخوارزميات التربيعية $O(N^2)$ ومصفوفات `Relations`/`SharedRumours`.
4. **هل البناء المستقل (`Standalone Build` للويندوز أم للموبايل) مطلوب قريبًا؟**
   - وجود `Mobile_RPAsset` و`PC_RPAsset` و`Windows.asset` يشير لتوجه متعدد، بينما `EditorBuildSettings.asset`, `Assets/Resources/`, و`link.xml` غير جاهزة لأي build حاليًا.
5. **ما مصير الأنظمة الخاملة؟**
   - هل المقصود إكمال وتوصيل `EnsureDefaultEcosystem` (الزراعة/الحيوانات/المرافق)، وواجهات السيادة الإقليمية (`Confederate`/`Subjugate`/عمل سري)، وتجنيد الفرقة (`RecruitCompanion`)، و`RegionalEconomyAuthoring`، و`TacticalNoiseRenderer`، أم تنظيفها وإزالتها لتبسيط النواة؟
