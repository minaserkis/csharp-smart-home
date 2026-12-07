# Smart Home Automation & Energy Management - مشروع البيت الذكي

مشروع مادة **Software Design Principles**. مكتوب بـ **C# / .NET 8**، وشغال كصفحة ويب بسيطة على `localhost:5080` (الـ GUI صفحة واحدة، والـ API كله تحت `/api`).

المشروع فيه **5 modules** و**7 GoF patterns** بالظبط، والشغل متقسم على **شخصين**، كل واحد ليه ملف.

---

## التشغيل / Run

1. يكون عندك **.NET 8 SDK**.
2. من فولدر المشروع (اللي فيه `SmartHome.csproj`):

```
dotnet run
```

3. افتح المتصفح على: **http://localhost:5080**

المشروع بيبدأ ومعاه شوية أجهزة (Seed) علشان الصفحة تبقى مليانة: لمبة وترموستات في Living Room، وكيت **Aurora** كامل (لمبة + ترموستات + كاميرا + قفل) في Bedroom.

---

## تقسيم الشغل / Team split

| الشخص | الملف | الـ Modules | الـ Patterns |
|---|---|---|---|
| Person A | `PersonA_Core_Devices_Security.cs` | 1) Core، 2) Devices، 3) Security | Singleton, Factory Method, Abstract Factory, Proxy |
| Person B | `PersonB_Automation_UI.cs` | 4) Automation، 5) App / UI | Strategy, Observer, Facade |

**نقطة الربط بين الملفين (shared interface):** Person A هو اللي معرّف `IDeviceAccess` و`IDeviceObserver` و`Device` و`SmartHomeHub`. Person B بيستخدمهم بس ومش بيلمس أي جهاز غير من خلال `IDeviceAccess` (يعني كل تحكم بيعدي على الـ `DeviceAccessProxy`)، وبيسجّل الـ observers وبيكتب السياسات. يعني الملفين بيتقابلوا في 4 تعريفات بس، ومحدش فيهم بيعرف تفاصيل التاني.

---

## الـ Modules الخمسة

1. **Core** - الأجهزة (`Device`)، الحدث (`DeviceEvent`)، الـ hub المركزي (`SmartHomeHub` - Singleton)، التحكم الأساسي (`DeviceControl`) والواجهات المشتركة.
2. **Devices** - أنواع الأجهزة الأربعة (`Light`, `Thermostat`, `Camera`, `DoorLock`) + **Factory Method** (`DeviceFactory` وأولاده) + **Abstract Factory** (عائلات `Aurora` و`Nova`).
3. **Security** - `DeviceAccessProxy` بيمنع الـ **Guest** من الكاميرا والقفل، ويسجل كل محاولة ممنوعة في الـ activity log.
4. **Automation** - سياسات الطاقة (`Comfort`, `Eco`, `Away`) + محرك القواعد (`RuleEngine` + `AutomationRule`) + الـ Observers (`ActivityLogObserver`, `DashboardObserver`).
5. **App / UI** - `SmartHomeFacade` (الواجهة الوحيدة اللي الـ UI بيكلمها)، `Program` (الـ HTTP endpoints)، `DashboardPage` (الـ HTML).

---

## جدول الـ Patterns / Pattern matrix

| # | Pattern | المشكلة / Problem | الـ Classes | السيناريو في المشروع / Scenario | المقايضة / Trade-off | الملف |
|---|---|---|---|---|---|---|
| 1 | **Singleton** | محتاجين نسخة واحدة فيها الأجهزة والـ observers والـ role والـ policy، وكل الأجزاء تشوفها | `SmartHomeHub` | كل جزء بياخد `SmartHomeHub.Instance`، مفيش أكتر من hub | global state، وصعب تعمله mock في الـ unit test | A |
| 2 | **Factory Method** | إنشاء جهاز حسب نوعه من غير `new` و`switch` مكرر في كل مكان | `DeviceFactory` (abstract) و`LightFactory`, `ThermostatFactory`, `CameraFactory`, `LockFactory` | زرار **Add device**: بيختار الـ factory حسب النوع | كلاس زيادة لكل نوع جهاز | A |
| 3 | **Abstract Factory** | لما نركّب أجهزة شركة معينة في أوضة، لازم يكونوا نفس العائلة ومتوافقين | `IVendorFactory` و`AuroraFactory`, `NovaFactory` | زرار **Install kit**: بيركّب 4 أجهزة من نفس الـ vendor مرة واحدة | إضافة vendor جديد = كلاس جديد، وإضافة نوع جهاز = تعديل الواجهة وكل الـ factories | A |
| 4 | **Proxy** | الـ Guest مش مسموح له يتحكم في الكاميرا والقفل، وعايزين نسجل المحاولة | `IDeviceAccess` و`DeviceAccessProxy` و`DeviceControl` | Role = Guest ثم Switch على Door Lock: الطلب بيترفض (403) والتسجيل بيظهر في اللوج | كل تحكم بيعدي على فحص إضافي (طبقة صغيرة) | A |
| 5 | **Facade** | الـ UI مش المفروض يعرف أجهزة ولا proxy ولا policies، عايز ميثود واحدة لكل زرار | `SmartHomeFacade` | كل زرار في الصفحة بينادي ميثود واحدة بس (`AddDevice`, `ApplyScene`, `Undo`, `SwitchPolicy`...) | لو الـ facade كبر أوي بيبقى God object | B |
| 6 | **Strategy** | سياسة الطاقة بتتغير وقت التشغيل (مريح / اقتصادي / البيت فاضي) من غير `if` متشعبة | `IEnergyPolicy` و`ComfortPolicy`, `EcoPolicy`, `AwayPolicy` و`EnergyManager` | **Switch policy** لـ Eco: اللمبات على 40% والترموستات 26 والكاميرا شغالة | كلاس لكل سياسة، والمستخدم لازم يعرف الفرق بينهم | B |
| 7 | **Observer** | تغيير أي جهاز لازم يوصل فورًا للـ UI وللـ activity log من غير ما الجهاز يعرف مين بيتابع | `IDeviceObserver` و`ActivityLogObserver`, `DashboardObserver` (الـ subject: `SmartHomeHub`) | أي تشغيل/إطفاء/منع بيظهر في اللوج على الصفحة على طول | الترتيب مش مضمون، وممكن تنسى تسجّل observer فمشوفش الحدث | B |

---

## تجربة المشروع في 7 خطوات (كل خطوة بتوري pattern)

1. **Add device** - اكتب اسم وأوضة واضغط Add: بيتعمل جهاز جديد عن طريق **Factory Method**.
2. **Install kit** - اختار `Nova` وأوضة Study واضغط Install kit: بتتركب عائلة أجهزة كاملة عن طريق **Abstract Factory**.
3. **Group action** - اختار أوضة و`Off` أو `Dim` واضغط Apply to room: أمر واحد على كل أجهزة الأوضة عن طريق الـ **Facade**.
4. **Scene + Undo** - اختار `Good Night` واضغط Apply scene، بعدين Undo: الـ scene بيغيّر كل الأجهزة، والـ Undo بيرجّعها زي ما كانت (snapshot).
5. **Energy policy** - اختار `Eco` واضغط Switch policy: الأجهزة بتتغير حسب السياسة الجديدة (**Strategy**).
6. **Automation** - اكتب 30 في Simulated temperature واضغط Run rules: قاعدة "الحرارة 31 أو أكتر" بتشتغل، وكل التغييرات بتظهر في اللوج (**Observer**).
7. **Guest denial** - غيّر Current user لـ `Guest` واضغط Set role، بعدين دوس Switch على أي Door Lock أو Camera: بيترفض عن طريق **Proxy**، والرفض بيتسجل.

---

## الملفات

| الملف | إيه ده |
|---|---|
| `PersonA_Core_Devices_Security.cs` | شغل Person A (Core + Devices + Security) |
| `PersonB_Automation_UI.cs` | شغل Person B (Automation + App/UI + صفحة الواجهة) |
| `SmartHome.csproj` | ملف المشروع (.NET 8 Web) |
| `UML_Class_Diagram.png` | الـ UML class diagram (صورة واحدة، 5 modules و7 patterns) |
| `GUI_Screenshot.png` | صورة الواجهة بعد التجربة |
| `GUI_Guest_Denied.png` | صورة الرفض للـ Guest (Proxy) |

---

## ملاحظات

- **مفيش أي comments في الكود**، ومكان كل pattern مكتوب في الجدول اللي فوق.
- الواجهة صفحة واحدة (HTML + JS) جوّه `DashboardPage`، وبتكلم الـ C# من خلال الـ endpoints: `/api/add`, `/api/kit`, `/api/toggle`, `/api/group`, `/api/scene`, `/api/undo`, `/api/policy`, `/api/role`, `/api/automation`, و`/api/events` (Server-Sent Events للـ Observer).
- مفيش database ولا packages خارجية، كل حاجة في الذاكرة علشان المشروع يبقى بسيط.
