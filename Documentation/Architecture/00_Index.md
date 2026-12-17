# فهرس التوثيق المعماري — مشروع World Foundation (`big plan`)

> **مبدأ التوثيق:** يوثق هذا المرجع البنية **الفعلية كما هي الآن (As-Is Architecture)** استنادًا إلى الفحص الساكن المباشر للأكواد والمشاهد والـ Prefabs والأصول وملفات الإعدادات بتاريخ `2026-12-01`–`2026-12-02`، مع الفصل الصارم بين **الحقائق المؤكدة** (المسنودة بمسارات وأرقام أسطر) و**الاستنتاجات المعمارية**. لم يتم تعديل أي ملف برمجي أو إعداد أو مشهد.

---

## خريطة المستندات

| الرقم | المستند                                                  | الوصف ومحتواه الرئيسي                                                                                         |
| ----- | -------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------- |
| `00`  | [00_Index.md](00_Index.md)                               | فهرس التوثيق، دليل القراءة حسب الدور، والنظرة السريعة على الحالة الفعلية                                      |
| `01`  | [01_Project_Overview.md](01_Project_Overview.md)         | المحرك، الحزم، الإعدادات الفاعلة، نقاط الدخول، والتقنيات المستخدمة فعليًا مقابل الخاملة                       |
| `02`  | [02_Project_Structure.md](02_Project_Structure.md)       | بنية المجلدات الرئيسية، الـ Assemblies، المشاهد، الأصول، والملفات المهجورة/المؤقتة                            |
| `03`  | [03_System_Architecture.md](03_System_Architecture.md)   | الطبقات الفعلية، أنماط التصميم، إدارة الحالات والأحداث، وتداخل العرض مع المحاكاة                              |
| `04`  | [04_Dependency_Graph.md](04_Dependency_Graph.md)         | خريطة الاعتماديات المباشرة وغير المباشرة على مستوى الـ Assemblies والأنظمة والمشاهد                           |
| `05`  | [05_Execution_Flow.md](05_Execution_Flow.md)             | تتبع تدفق التنفيذ من إقلاع Unity والمشهد وحتى نبضة المحاكاة، العرض، والحفظ/الاستعادة                          |
| `06`  | [06_Data_Flow.md](06_Data_Flow.md)                       | دورة حياة البيانات، مصدر الحقيقة الأساسي (SSoT)، النسخ المكررة، وتعارضات الملكية                              |
| `07`  | [07_Script_Reference.md](07_Script_Reference.md)         | المرجع التفصيلي الشامل لجميع السكربتات (53 سكربت مشروع + 3 Shaders + `link.xml` + 12 اختبارًا) مرتبةً منطقيًا |
| `08`  | [08_Simulation_Systems.md](08_Simulation_Systems.md)     | فحص أنظمة المحاكاة السبعة عشر: الآلية، المدخلات، المخرجات، وحالة الاكتمال الفعلية                             |
| `09`  | [09_Performance_Analysis.md](09_Performance_Analysis.md) | تقييم قابلية التوسع والأداء: القياسات الموثقة، الاختناقات المثبتة ($O(N^2)$)، وتخصيصات GC                     |
| `10`  | [10_Technical_Debt.md](10_Technical_Debt.md)             | النقد المعماري الصارم والديون التقنية والعيوب المصنفة حسب الخطورة بالأدلة والأسطر                             |
| `11`  | [11_System_Status.md](11_System_Status.md)               | مصفوفة حالة الاكتمال الفعلية للأنظمة والمشاهد والأدوات (مكتمل / جزئي / معطل / ميت)                            |
| `12`  | [12_Knowledge_Gaps.md](12_Knowledge_Gaps.md)             | الملفات غير المحللة كليًا، حدود الفحص الساكن، والتناقضات والأسئلة المفتوحة                                    |
| `13`  | [13_Architecture_Summary.md](13_Architecture_Summary.md) | المرجع التنفيذي المختصر للوكلاء والمهندسين مستقبلًا (القواعد الحمراء ومناطق الخطر)                            |

---

## مسار القراءة الموصى به

```mermaid
flowchart LR
    IDX["00_Index"] --> OV["01_Project_Overview"]
    OV --> ST["02_Project_Structure"]
    ST --> ARCH["03_System_Architecture"]
    ARCH --> DEP["04_Dependency_Graph"]
    DEP --> EX["05_Execution_Flow"]
    EX --> DATA["06_Data_Flow"]
    DATA --> SIM["08_Simulation_Systems"]
    SIM --> PERF["09_Performance_Analysis"]
    PERF --> DEBT["10_Technical_Debt"]
    DEBT --> STAT["11_System_Status"]
    STAT --> GAPS["12_Knowledge_Gaps"]
    GAPS --> SUM["13_Architecture_Summary"]
    ARCH -. "تفصيل كل ملف" .-> REF["07_Script_Reference"]
```

- **لمطوّر يبدأ الآن ويريد تعديل نظام بأمان:** ابدأ بـ [13_Architecture_Summary.md](13_Architecture_Summary.md) ثم راجع [06_Data_Flow.md](06_Data_Flow.md) و[10_Technical_Debt.md](10_Technical_Debt.md) و[07_Script_Reference.md](07_Script_Reference.md).
- **لمهندس معماري يقيّم حالة المحاكاة والبيانات:** اقرأ [03_System_Architecture.md](03_System_Architecture.md)، [05_Execution_Flow.md](05_Execution_Flow.md)، [08_Simulation_Systems.md](08_Simulation_Systems.md)، و[11_System_Status.md](11_System_Status.md).
- **لتحسين الأداء أو توسيع عدد الشخصيات إلى 500:** راجع [09_Performance_Analysis.md](09_Performance_Analysis.md) و[04_Dependency_Graph.md](04_Dependency_Graph.md).

---

## ملخص تنفيذي لحالة المشروع الراهنة (حقائق مؤكدة)

1. **نواة محاكاة معزولة وغنية مقابل طبقة مشهد مجزأة:** يضم المشروع نواة C# خالصة (`WorldFoundation.Kernel`, ~8,952 سطرًا، 0 مراجع `UnityEngine`) تحتوي محرك وقت ومناخ وبقاء وملاحة جماعية وتفاعل اجتماعي وفصائل، لكن **طبقة التشغيل والأصول تعيش انقسامًا بين حقبتين غير موحّدتين**:
   - **منظومة المحاكاة/الكبسولات:** `WorldFoundationRunner` + `SurvivalExperiment` + `VillageEnvironment.EnsureCohortSpawned()` + `SurvivorView`.
   - **منظومة العرض المعياري/الرمادي (`Proto` & `Sandyan`):** `ModularCharacterView` + `PlayerCharacterController` + `VillageNPCController` + `Proto_01..10.unity`، وهي **منفصلة كليًا** عن `SurvivalSimulation`.
2. **الحالة الفعلية على القرص وقت التحليل:**
   - المشهد الرئيسي [WorldFoundation.unity](../../Assets/_Project/Foundation/WorldFoundation.unity) يشغّل `WorldDefinition.asset` (`V_Proto_01..V_Proto_10`) و`SurvivalExperiment.asset` الذي يحتوي حاليًا على قرية واحدة فقط (`VillageId: Omar`) بـ `Profiles: []` و`Resources: []` و`Placements: []`.
   - نتيجة لذلك، عند تشغيل `WorldFoundation.unity` حاليًا تنشئ `SurvivalExperiment.Create()` 10 مواطن فارغة (`0` مقيمين و`0` موارد وشبكات ملاحة مفتوحة `100x100`)، بينما تعرض مشاهد `Proto_01..10.unity` شخصيات `VillageNPCController` مستقلة.
   - المشهد المفصل [Sandyan.unity](../../Assets/_Project/Foundation/Villages/Sandyan.unity) (`49.7 MB`) يتيم خارج `WorldDefinition.asset` و`VillageSceneRouter`، وتعرّض لتضخم تكراري (`49` لاعبًا و`259` NPC) وفقد مكون `Terrain` بسبب خلل ترتيب الحفظ في `SandyanLevelBuilder.BuildMasterLevel()`.
   - ملف البناء `ProjectSettings/EditorBuildSettings.asset` على القرص يضم حاليًا `12` مشهدًا مفعّلًا (`WorldFoundation.unity`, `Proto_01..10.unity`, `Sandyan.unity`) بعد مزامنة `2026-12-01 21:56`، بينما يُعيد المحرر فرض حقن مشاهد `Villages/*.unity` عند التشغيل عبر `#if UNITY_EDITOR`.
