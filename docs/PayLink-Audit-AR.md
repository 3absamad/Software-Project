# PayLink | تقرير تصحيح الشغل الموجود

13 ديسمبر 2026 · مراجعة قبل وبعد · Advanced Software Engineering

## ١. الخلاصة التنفيذية

**ملفات البداية اتصلحت، ولسه ما عندناش دليل كافي نقفل Phase 1.** أهم تغيير إن التشغيل من نسخة جديدة بقى متجهز يولّد كلمة مرور SQL تلقائيًا، وإن فحص التشغيل بيراجع محتوى الرد. كمان اتصلحت مسارات تكرار الـcallback وحجز الفلوس، واتحدّث الربط بين الـUser Stories والـHard Cases. تشغيل الـstack نفسه والـpipeline لسه محتاجين إثبات على بيئة فيها الأدوات.

استخدمت أقسام 2.4–2.7 و3 و4 و5 و6 و7 من Student Brief. خط الأساس هو النسخة اللي اتراجعت قبل طلب التصحيح، `PayLink-Start.zip` إصدار 1، وبداخلها 60 ملف. النسخة الأقدم في `Software-Project` كانت فيها أجزاء مش موجودة في الـZIP، فاحتفظت بالـWeatherForecast الأصلي ونقلت تصحيحات البداية إلى جذر المشروع الفعلي. ماحسبتش إصلاحات الجولة السابقة مرة تانية.

**حدود الشغل.** المقصود بـPhase 2 هنا جولة التصحيح اللي طلبتها. تنفيذ PayLink بالكامل لسه مرحلة مستقلة. مفيش نظام دفع جديد اتضاف ولا اتعمل commit أو push أو تعديل لأي tag. نسخة المشروع المتاحة مفيهاش Git history صالح للمراجعة. أي شغل على GitHub بعد تاريخ التسليم مايثبتش حالة النسخة اللي اتقيّمت في نوفمبر.

## ٢. نسبة الإنجاز قبل وبعد

الرد السابق ماحددش نسبة رقمية. عشان المقارنة تبقى قابلة للمراجعة، طبقت نفس القائمة بأثر رجعي على النسختين. كل بند بياخد نقطة واحدة لو استوفى الدليل المكتوب قصاده، وصفر لو ناقص أو محجوب أو غير متحقق. الفحص المكتبي يثبت وجود وتصميم الملف بس. البنود اللي بتطلب تشغيل لازم يكون لها نتيجة تشغيل فعلية.

| النطاق | قبل | بعد | التغيير |
|---|---|---|---|
| قائمة تحقق Phase 1 | 11 من 20 = 55% | 15 من 20 = 75% | 20 نقطة مئوية |
| تسليمات Phase 2 العشرة كاملة | 0 من 10 | 0 من 10 | مفيش تسليمة كاملة اتثبتت |
| القائمتان مع بعض | 11 من 30 = 36.7% | 15 من 30 = 50% | 13.3 نقطة مئوية |

**دي نسبة البنود المتحقق منها في قائمة المراجعة.** توزيع الدرجات الرسمي مختلف. متستخدمش النسبة كتقدير لدرجتك أو لنسبة الكود المكتوب. المناقشة الفردية مستبعدة لأنها اختبار منفصل. معايير Phase 1 عليها 30 درجة، والتسليم النهائي 60، والمناقشة 10.

| رقم | الدليل المطلوب | قبل | بعد |
|---|---|---|---|
| 01 | وجود requirements.md وPDF قابل للقراءة | 1 | 1 |
| 02 | المشكلة وأصحاب المصلحة وأدوارهم | 1 | 1 |
| 03 | 28 قصة بأولويات التكليف و84 سيناريو Given/When/Then | 1 | 1 |
| 04 | ستة أهداف NFR قابلة للقياس وطرق قياسها | 1 | 1 |
| 05 | ست نتائج مقاسة فعلًا وفق §3.3 | 0 | 0 |
| 06 | 14 قرار وتفسير متطابقين مع سجل القرارات | 1 | 1 |
| 07 | Use cases فيها حدود النظام والأدوار البشرية والخارجية | 1 | 1 |
| 08 | Domain class متوافق مع ERD في ربط الـquote بالوكيل والـhistory بالفاعل | 0 | 1 |
| 09 | Pay a bill بيفصل تكرار الـcallback عن قبول نتيجة جديدة قبل تسجيلها | 0 | 1 |
| 10 | Refund sequence بتقفل المعاملة صراحة في كل الفروع | 0 | 1 |
| 11 | Payment state فيه 8 حالات و9 انتقالات و3 نهايات صحيحة | 1 | 1 |
| 12 | ERD بيفرض تحديد الفاعل في الـaudit ومفيش حد مالي افتراضي غير مسند للوكيل | 0 | 1 |
| 13 | توثيق أخطاء التصميم وتصحيحاتها ومصادر قابلة للتعديل | 1 | 1 |
| 14 | إقلاع API وSQL من clean clone ونجاح فحصهما فعليًا | 0 | 0 |
| 15 | تعريف workflow على كل push فيه build وفحص تنسيق واختبارات | 1 | 1 |
| 16 | إثبات private repo وصلاحيات المدرسين وحماية main ومراجعة الـPR | 0 | 0 |
| 17 | إثبات وجود tag باسم phase-1 ونجاح تشغيل CI لنفس الـcommit | 0 | 0 |
| 18 | إثبات رفع الـPDF الأصلي على صفحة المقرر | 0 | 0 |
| 19 | 5 مدخلات AI على الأقل بالحقول المطلوبة | 1 | 1 |
| 20 | تصحيح إجابتين غلط على الأقل بمحاولات لاحقة مختلفة | 1 | 1 |

## ٣. جدول حل المشكلات

الأولوية P0 تخص بدء التشغيل ومنع النتيجة المضللة وسلامة الفلوس. P1 تخص توافق التصميم ودليل التسليم. P2 تخص توحيد الإرشادات. الحالة تخص المشكلة المحددة في نفس الصف فقط.

| Issue ID | Original Problem | Root Cause | Applied Correction | Modified Files | Validation Result | Final Status |
|---|---|---|---|---|---|---|
| P0-01 | النسخة المحلية أقدم من الـZIP وفيها إعدادات متعارضة واختبار فاضي | الكود والـdocs كانوا منفصلين، والتطبيق net8 والاختبارات net10 | توحيد المشروع على net8 ونقل DbContext لمساره الصحيح واستبدال الاختبار الفاضي والحفاظ على مثال الطقس | PayLink/، tests/، Dockerfile وملفات الجذر | تعريف واحد للـcontext ومراجع المشروع سليمة. البناء الفعلي في P0-05 | RESOLVED |
| P0-02 | أمر compose من نسخة جديدة كان محتاج .env مُسبقًا، والنسخة المحلية القديمة فيها كلمة مرور ثابتة | الإعداد كان متعلق بخطوة host يدوية | نفس سكريبت التهيئة بيشتغل أولًا في حاوية مؤقتة، وبيحفظ كلمة عشوائية في volume مستقل. الـAPI وSQL بيقروا الملف فقط | compose.yaml، scripts/init-env.sh، PayLink/Program.cs | 8 اختبارات محلية للسكريبت نجحوا. التكامل بين صور Docker وصلاحيات الـvolume غير متحقق | PARTIALLY RESOLVED |
| P0-03 | فحص التشغيل كان بيقبل redirect وJSON خطأ | curl كان بيتأكد من غياب خطأ HTTP بس | اشتراط 200 وقيم health وready ومساري GET في OpenAPI | scripts/smoke.sh | رد صحيح اتقبل و6 ردود خاطئة اترفضت بالمحاكاة | RESOLVED |
| P0-04 | الـcallback المتكرر كان ممكن يكمل لنفس خطوة تسجيل النتيجة، وفرع التحقيق في الـrefund مفيهوش نهاية معاملة واضحة | خطوات متتالية من غير فروع حصرية | فصل first delivery عن duplicate، وإعادة فحص الحالة تحت lock وإقفال transaction التحقيق | sequence-pay-bill.puml وsequence-refund-failed-payment.puml والمعاينات | مراجعة الفروع ونجاح PlantUML. الإثبات هنا للتصميم | RESOLVED |
| P0-05 | مفيش دليل تشغيل لـbuild وxUnit والـstack | الـSDK وCompose غير متاحين والوصول للـdaemon مرفوض | تجهيز تنفيذ الأوامر في CI مع توثيق فحص التشغيل | .github/workflows/ci.yml وREADME.md | محاولات التشغيل المحلية وقفت قبل تنفيذ الاختبارات. مفيش أي نتيجة xUnit محسوبة | BLOCKED |
| P1-01 | فحص CI ممكن يقبل عدم اكتشاف اختبارات أو ملف coverage فارغ | مفيش اشتراط لنتائج TRX أو أسطر مقاسة، والـlint كان whitespace فقط | إضافة analyzer checks واشتراط اختبار ناجح وcoverage بأسطر فعلية | .github/workflows/ci.yml | أربع حالات XML تجريبية نجحت. تشغيل GitHub نفسه لسه غير متحقق | PARTIALLY RESOLVED |
| P1-02 | فحص المستندات كان بيفوّت تعارضات | مقارنة الأعداد بس بتفوّت تغيير معنى الصف أو إضافة انتقال من غير رقم | مقارنة Word بالأولويات وفحص كل سيناريو ومطابقة RTM والقرارات والـenum والرسومات | scripts/check-phase1.py | نفس الـ11 تغيير متعمّد، الكشف زاد من 3 إلى 11 | RESOLVED |
| P1-03 | اختلافات بين Class وERD والـaudit | حقول الربط ناقصة في الـclass، وفاعل الـaudit اختياري بالكامل، وحد افتراضي 50,000 غير وارد في التكليف | توضيح inquiryId وagentAccountId وpaymentId والفاعل. جعل الرصيد الاختياري للوكيل من غير قيمة مفروضة، وإلزام هوية الفاعل أو دور النظام | domain-class.puml وer-diagram.puml ومعايناتهم وملفات المراجعة | مطابقة الحقول و23 كيان تصميم ونجاح render، من غير ادعاء وجود الجداول في SQL | RESOLVED |
| P1-04 | الـRTM كان بيوضح التغطية التصميمية من غير مالك أو دليل تشغيل | مفيش فصل بين المواصفة والـruntime | إضافة مالك وحالة لكل FR وتبعيات القياس الستة ومسؤولي الحالات الثمانية | docs/requirements-traceability.md | 28 صف مرتبطين، منهم 26 منتظرين التنفيذ و2 اختياريين | RESOLVED |
| P1-05 | مفيش قياسات فعلية للـNFRs | الـledger والـpayment engine والـmocks وdomain tests لسه مش موجودين | توثيق الدليل المطلوب والمسؤول لكل مقياس من غير اختلاق أرقام | docs/requirements-traceability.md | صفر من ست قياسات متاحة. ده عدد القياسات، مش قيمة الأداء | BLOCKED |
| P1-06 | إعدادات GitHub وphase-1 ونتيجة الشغل القديم ورفع المقرر | مفيش remote أو history أو إيصال تسليم في النسخة المتاحة | تسجيل الدليل المطلوب من غير تغيير صلاحيات أو tags | docs/phase1-review.md | لازم مراجعة الريبو الأصلي وسجل المقرر | UNVERIFIED |
| P1-07 | 3 مدخلات DevOps مبنية على استنتاجات | ملفات قديمة من غير المحادثات الأصلية | استمرار فصلها عن الـ7 مدخلات المحتسبة | لا تغيير في prompt-log.md أو phase1-devops-notes.md | النصوص الأصلية للثلاثة غير متاحة. السبع مدخلات فيها 3 أزواج تصحيح | UNVERIFIED |
| P2-01 | إرشادات الفريق بتفترض خطوة إعداد قديمة | تغيير طريقة تشغيل SQL | توحيد أوامر التشغيل والفحص في README وملفات الأعضاء | README.md وdocs/team/ وdocs/phase1-review.md | مراجعة المسارات والأوامر في الملفات الأربعة | RESOLVED |

## ٤. الاختبارات والمراجعة المستقلة

- قارنت الأولويات وانتقالات الدفع بجداول الـWord نفسه، باستخدام فحص مستقل عن السكريبت الموجود في المشروع. الأرقام مطابقة في النسختين. 19 Must و7 Should و2 Could. الـPDF والـMarkdown الخاصين بالمتطلبات فضلوا مطابقين للنسخة السابقة. مفيش داعي لإعادة تنسيقهم.
- شغّلت `python3 scripts/check-phase1.py` على الملفات السليمة. في نسخ مؤقتة منفصلة غيّرت اسم سيناريو في الـRTM، وبدّلت أو زوّدت عناصر Given/When/Then في 3 حالات، وأضفت انتقال من Completed إلى Failed، وشلت HC1 من ربط FR-9، وغيّرت مدة الاحتفاظ بالمفتاح، وإلزام الـhold، وقيد المفتاح، وميعاد الاستعلام الأخير، وتصنيف تصحيح في سجل AI. نفس التغييرات اتجربت على النسختين. مفيش أي نسخة متعمدة الخطأ ضمن التسليم.
- شغّلت PlantUML بوضع checkonly وأعدت توليد الرسومات الستة في مجلد مستقل. كل ملفات SVG الناتجة طابقت النسخ المحفوظة byte-for-byte. ده بيثبت إن المصدر قابل للرسم وإن المعاينات متزامنة معاه.
- قرأت YAML وJSON وXML ومراجع csproj، وشغّلت Bash syntax checks على السكريبتات وخطوات الـworkflow. اختبار كلمة المرور شمل التوليد والثبات والتعارض والقيمة المقدمة وإعادة استخدامها والملف الفاضي والسطر الجديد والـsymlink. الاختبار المحلي استخدم GID المستخدم بدل مجموعة Docker رقم 20001، فصلاحيات الحاويات الفعلية لسه محتاجة تشغيل.
- اختبرت smoke.sh بمحاكاة curl لأن فتح socket محلي مرفوض. النسخة القديمة قبلت رد سليم وخمسة ردود خاطئة. الجديدة رفضت health غير سليم وSQL غير جاهز وOpenAPI ناقص و302 وHTML و503. اختبار الـCI قبل TRX ناجح مع coverage، ورفض صفر اختبارات ناجحة وغياب coverage وصفر أسطر قابلة للقياس. التجارب دي بتختبر منطق الفحص فقط.
- `dotnet test tests/PayLink.Tests/PayLink.Tests.csproj -c Release` وقف لأن dotnet مش موجود. `docker compose config --quiet` و`docker compose up -d --build` ما اشتغلوش لغياب Compose. `docker info` رجّع رفض وصول. عشان كده مفيش تأكيد لـbuild أو restore أو lint الفعلي أو runtime أو GitHub Actions.
- الـ4 اختبارات الموجودة بتراجع الحالات المسموحة كأسماء وحساب الـQuote. ما بتختبرش حركات فلوس أو state transitions فعلية. مسار /ready حاليًا بيعمل SELECT 1 على master، فنجاحه بعد التشغيل هيثبت اتصال السيرفر بس. فحص PayLinkDB بعد الـmigrations متوقف على تنفيذها.

## ٥. الـTraceability Matrix بعد التعديل

الملف الكامل داخل المشروع في `docs/requirements-traceability.md`. كل صف فيه اسم السيناريوهات الثلاثة بالتفصيل. الجدول التالي ملخص لكل الـFRs. عمود الحالة يخص تنفيذ السلوك. كلمة Deferred بتحدد إن المتطلب اختياري ومؤجّل.

| FR | Priority | Story | Module | Hard cases | Owner | Runtime |
|---|---|---|---|---|---|---|
| FR-1 | Must | US-01 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-2 | Should | US-02 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-3 | Must | US-03 | Accounts and Wallet | HC4 | M1 | BLOCKED |
| FR-4 | Must | US-04 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-5 | Must | US-05 | Accounts and Wallet | HC4 | M1 | BLOCKED |
| FR-6 | Must | US-06 | Biller Catalog | HC8 | M3 | BLOCKED |
| FR-7 | Must | US-07 | Biller Catalog | — | M3 | BLOCKED |
| FR-8 | Must | US-08 | Payment Processing | — | M2 + M3 | BLOCKED |
| FR-9 | Must | US-09 | Payment Processing | HC1, HC4 | M2 + M1 | BLOCKED |
| FR-10 | Must | US-10 | Payment Processing | HC1 | M2 | BLOCKED |
| FR-11 | Must | US-11 | Payment Processing | HC2, HC3, HC6 | M2 | BLOCKED |
| FR-12 | Must | US-12 | Payment Processing | HC2, HC3, HC4 | M2 + M1 | BLOCKED |
| FR-13 | Must | US-13 | Payment Processing | HC2 | M2 + M3 | BLOCKED |
| FR-14 | Must | US-14 | Biller Integration | HC6 | M3 + M2 | BLOCKED |
| FR-15 | Must | US-15 | Biller Integration | HC3, HC8 | M3 | BLOCKED |
| FR-16 | Must | US-16 | Fees and Commissions | — | M2 | BLOCKED |
| FR-17 | Should | US-17 | Fees and Commissions | HC6 | M2 + M1 | BLOCKED |
| FR-18 | Must | US-18 | Fraud Checks | — | M1 + M2 | BLOCKED |
| FR-19 | Should | US-19 | Fraud Checks | — | M1 | BLOCKED |
| FR-20 | Must | US-20 | Payment Processing | — | M2 | BLOCKED |
| FR-21 | Should | US-21 | Accounts and Wallet | — | M1 | BLOCKED |
| FR-22 | Must | US-22 | Notifications | HC3, HC5 | M4 | BLOCKED |
| FR-23 | Should | US-23 | Notifications | HC5 | M4 | BLOCKED |
| FR-24 | Should | US-24 | Fees and Fraud Checks | — | M2 + M1 | BLOCKED |
| FR-25 | Must | US-25 | Accounts and Wallet | HC7 | M1 + all | BLOCKED |
| FR-26 | Should | US-26 | Reconciliation | HC7 | M4 + M2 | BLOCKED |
| FR-27 | Could | US-27 | Payment Processing | — | Optional | Deferred |
| FR-28 | Could | US-28 | Payment Processing | — | Optional | Deferred |

## ٦. المتبقي بالترتيب

1. **P0 — M4 ومسؤول الريبو.** شغّلوا نسخة نظيفة من الجذر اللي فيه compose.yaml على جهاز فيه Docker Compose و.NET 8. راجعوا إعدادات GitHub والـPR وتاريخ phase-1 وإيصال الـPDF الأصلي. ما تنقلوش الـtag القديم. غيّروا كلمة المرور القديمة لو كانت مستخدمة فعليًا، لأن تغيير ملف المشروع مابيلغيش أي بيانات دخول قديمة.
2. **P0 — M1 وM2 وM3.** نفّذوا الحسابات والـledger والـholds والـfraud والرسوم والدفع والكتالوج و3 mock billers. M1 يجمع الـmigrations بعد دمج الـmappings. ابدأوا TDD لثلاث ميزات على الأقل مع فصل red وgreen وrefactor في تاريخ Git الحقيقي. هاتوا دليل التشغيل قبل أي تغيير معماري.
3. **P1 — الفريق كله.** شغّلوا ست وحدات على الأقل، 10 جداول migrated، 20 عملية REST موثقة، والـCLI البسيط. M2 مسؤول عن HC1/2/3، وM1 عن HC4، وM4 عن HC5/7، وM3 عن HC6/8. قيسوا الـNFRs الستة بنتائج تشغيل حقيقية وأثبتوا domain line coverage أكبر من 70% للتسليم النهائي.
4. **P1 — M4 وM3.** بعد تشغيل الـmonolith، انقلوا Notifications وReconciliation للـbroker. اعزلوا تغيير ElectroCo v2 في integration واكتبوا قائمة الملفات الفعلية. كمّلوا النشر المحلي من main والـhealth check والـrollback.
5. **P2 — التوثيق والتسليم.** كل عضو يجمع أدلته أول بأول. اجمعوا الخمس patterns مع أمثلة قبل وبعد ونقد AI و3 ADRs وتحليل الجودة ومقارنة النشر. كمّلوا prompt log جديد فيه 5 entries و5 اقتراحات حقيقية تم رفضها أو تصحيحها. راجعوا تدوير المسؤوليات واختبروا README على clone جديد. جهّزوا التقرير النهائي بحد 15 صفحة وفيديو 8 دقايق وtag اسمه final بعد المراجعة. التسليم 18 ديسمبر والمناقشة من 19 ديسمبر.

تسليمات §4 النهائية العشرة اللي لسه مش مكتملة هي النظام العامل، الاختبارات وTDD، الخمس patterns، تطور المعمارية، تغيير v2، النشر، مقارنة النشر، التقرير النهائي، الفيديو، وسجل Phase 2 مع README متحقق منه. التقرير ده خاص بالتصحيح ومش بديل عن تقرير المقرر. NetCo batch وFR-27 وFR-28 اختيارية.

## ٧. الملفات اللي اتغيّرت

المقارنة على مستوى محتوى الملفات. المسارات نسبية لجذر المشروع. عمود ZIP بيقارن مع نسخة البداية، وعمود Workspace بيقارن مع مجلد Software-Project القديم اللي كان عندك قبل التطبيق. الملفات اللي اتنقلت من نسخة البداية من غير تعديل باينة عشان ما تتحسبش كشغل جديد. مجلد docs الأصلي خارج جذر المشروع كان نسخة أقدم منفصلة. اتزامنت ملفاته الـ12 مع النسخة المصححة، مع توجيه روابطها للمشروع. النسخة المضغوطة بتضم جذر واحد بس.

مقارنة بالـZIP فيه 26 ملف اتعدلوا، 4 إضافات و34 ملف من غير تغيير. الإجمالي 64 ملف.

| File | ZIP | Workspace |
|---|---|---|
| `.config/dotnet-tools.json` | Same | Added |
| `.dockerignore` | Same | Added |
| `.editorconfig` | Same | Added |
| `.gitattributes` | Same | Added |
| `.github/pull_request_template.md` | Same | Added |
| `.github/workflows/ci.yml` | Changed | Changed |
| `.gitignore` | Same | Changed |
| `Dockerfile` | Same | Changed |
| `PayLink/Contracts/Ports.cs` | Same | Added |
| `PayLink/Controllers/WeatherForecastController.cs` | Added | Same |
| `PayLink/Data/PayLinkDbContext.cs` | Same | Added |
| `PayLink/Modules/Accounts/Registration.cs` | Same | Added |
| `PayLink/Modules/Billers/Registration.cs` | Same | Added |
| `PayLink/Modules/Checkout/Registration.cs` | Same | Added |
| `PayLink/Modules/Messaging/Registration.cs` | Same | Added |
| `PayLink/PayLink.csproj` | Same | Changed |
| `PayLink/PayLink.http` | Changed | Changed |
| `PayLink/Program.cs` | Changed | Changed |
| `PayLink/Properties/launchSettings.json` | Same | Changed |
| `PayLink/WeatherForecast.cs` | Added | Same |
| `PayLink/data/PayLinkContent.cs` | — | Moved |
| `README.md` | Changed | Added |
| `compose.yaml` | Changed | Changed |
| `docs/PayLink-Audit-AR.md` | Added | Added |
| `docs/adr/README.md` | Same | Added |
| `docs/brief/PayLink Year Work Project - Student Brief.docx` | Same | Added |
| `docs/design/README.md` | Changed | Added |
| `docs/design/diagram-review.md` | Changed | Added |
| `docs/design/domain-class.puml` | Changed | Added |
| `docs/design/er-diagram.puml` | Changed | Added |
| `docs/design/payment-state.puml` | Same | Added |
| `docs/design/preview/domain-class.svg` | Changed | Added |
| `docs/design/preview/er-diagram.svg` | Changed | Added |
| `docs/design/preview/payment-state.svg` | Same | Added |
| `docs/design/preview/sequence-pay-bill.svg` | Changed | Added |
| `docs/design/preview/sequence-refund-failed-payment.svg` | Changed | Added |
| `docs/design/preview/use-case.svg` | Same | Added |
| `docs/design/sequence-pay-bill.puml` | Changed | Added |
| `docs/design/sequence-refund-failed-payment.puml` | Changed | Added |
| `docs/design/use-case.puml` | Same | Added |
| `docs/evidence/M1.md` | Same | Added |
| `docs/evidence/M2.md` | Same | Added |
| `docs/evidence/M3.md` | Same | Added |
| `docs/evidence/M4.md` | Same | Added |
| `docs/phase1-devops-notes.md` | Same | Added |
| `docs/phase1-review.md` | Changed | Added |
| `docs/prompt-log.md` | Same | Added |
| `docs/requirements-decisions.md` | Same | Added |
| `docs/requirements-traceability.md` | Changed | Added |
| `docs/requirements.md` | Same | Added |
| `docs/requirements.pdf` | Same | Added |
| `docs/team/EVIDENCE.md` | Same | Added |
| `docs/team/M1-Wallet.md` | Changed | Added |
| `docs/team/M2-Payments.md` | Changed | Added |
| `docs/team/M3-Billers.md` | Changed | Added |
| `docs/team/M4-DevOps.md` | Changed | Added |
| `docs/team/START-HERE-AR.md` | Changed | Added |
| `scripts/check-phase1.py` | Changed | Added |
| `scripts/init-env.sh` | Changed | Added |
| `scripts/smoke.sh` | Changed | Added |
| `tests/PayLink.Tests/PayLink.Tests.csproj` | Same | Changed |
| `tests/PayLink.Tests/QuoteTests.cs` | Added | Added |
| `tests/PayLink.Tests/StarterTests.cs` | Changed | Added |
| `tests/PayLink.Tests/UnitTest1.cs` | — | Moved |

المسارين القديمين `PayLink/data/PayLinkContent.cs` و`tests/PayLink.Tests/UnitTest1.cs` اتنقلوا إلى `PayLink/Data/PayLinkDbContext.cs` و`tests/PayLink.Tests/QuoteTests.cs` بالترتيب. مفيش حذف من الـ60 ملف بتوع نسخة البداية. ملفا WeatherForecast كانوا موجودين في مجلد المشروع الأصلي واتحافظ عليهم زي ما هم.

نسخة العرض المنفصلة للتقرير اسمها `PayLink-Audit-AR.html`. نسخة الـMatrix المنفصلة مطابقة للملف الموجود في المشروع.

نسخة الأساس SHA-256

`9f63db529b21fe40f95f3624fac99700a7692389be8c272a8f711a533c425885`
