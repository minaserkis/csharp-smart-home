# Smart Home Automation & Energy Management - مشروع البيت الذكي

مشروع مادة **Software Design Principles**. مكتوب بـ **C# / .NET 8**، وشغال كصفحة ويب بسيطة على `localhost:5080` (الـ GUI صفحة واحدة، والـ API كله تحت `/api`).

المشروع فيه **5 modules** و**7 GoF patterns** بالظبط، والشغل متقسم على **5 أشخاص**، كل واحد ليه ملف واحد و module واحد.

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

| الشخص | الملف | الـ Module | الـ Classes | الـ Patterns |
|---|---|---|---|---|
| Person 1 | `Person1_Core.cs` | 1) Core | `Device`, `DeviceEvent`, `SmartHomeHub`, `IDeviceAccess`, `DeviceControl`, `IDeviceObserver`, `AccessDeniedException` | Singleton |
| Person 2 | `Person2_Devices.cs` | 2) Devices | `Light`, `Thermostat`, `Camera`, `DoorLock`, `DeviceFactory` + الـ 4 factories، `IVendorFactory` + `AuroraFactory` + `NovaFactory` | Factory Method، Abstract Factory |
| Person 3 | `Person3_Security.cs` | 3) Security | `DeviceAccessProxy` | Proxy |
| Person 4 | `Person4_Automation.cs` | 4) Automation | `IEnergyPolicy` + `ComfortPolicy` / `EcoPolicy` / `AwayPolicy` + `EnergyManager`، `ActivityLogObserver`، `DashboardObserver`، `AutomationRule`، `RuleEngine` | Strategy، Observer |
| Person 5 | `Person5_App_UI.cs` | 5) App / UI | `SmartHomeFacade`، `Program` (الـ minimal API)، `DashboardPage` | Facade |

**نقطة الربط بين الخمس ملفات (shared definitions):** كل التعريفات المشتركة موجودة في `Person1_Core.cs` بس - `Device` و`DeviceEvent` و`SmartHomeHub` و`IDeviceAccess` و`IDeviceObserver`. الأربع ملفات التانية بتستخدمهم بس، ومحدش فيهم بيعمل `new` على جهاز أو بيتحكم فيه غير من خلال `IDeviceAccess` (يعني كل تحكم بيعدي على الـ `DeviceAccessProxy`). يعني الخمس ملفات بيتقابلوا في 5 تعريفات بس، وكل module بيشتغل لوحده.

**ترتيب الشغل (مهم):** Person 1 يخلص الأول لأنه أساس كل حاجة، بعده Person 2 و Person 3 (بيعتمدوا على الـ Core)، وبعدهم Person 4، وأخيرًا Person 5 اللي بيركّب كل حاجة على بعض.

---

## الـ Modules الخمسة

1. **Core (Person 1)** - الأجهزة (`Device`)، الحدث (`DeviceEvent`)، الـ hub المركزي (`SmartHomeHub` - Singleton)، التحكم الأساسي (`DeviceControl`) والواجهات المشتركة (`IDeviceAccess`, `IDeviceObserver`).
2. **Devices (Person 2)** - أنواع الأجهزة الأربعة (`Light`, `Thermostat`, `Camera`, `DoorLock`) + **Factory Method** (`DeviceFactory` وأولاده) + **Abstract Factory** (عائلات `Aurora` و`Nova`).
3. **Security (Person 3)** - `DeviceAccessProxy` بيمنع الـ **Guest** من الكاميرا والقفل، ويسجل كل محاولة ممنوعة في الـ activity log.
4. **Automation (Person 4)** - سياسات الطاقة (`Comfort`, `Eco`, `Away`) + محرك القواعد (`RuleEngine` + `AutomationRule`) + الـ Observers (`ActivityLogObserver`, `DashboardObserver`).
5. **App / UI (Person 5)** - `SmartHomeFacade` (الواجهة الوحيدة اللي الـ UI بيكلمها)، `Program` (الـ HTTP endpoints)، `DashboardPage` (الـ HTML).

---

## جدول الـ Patterns / Pattern matrix

| # | Pattern | المشكلة / Problem | الـ Classes | السيناريو في المشروع | المقايضة / Trade-off | الملف |
|---|---|---|---|---|---|---|
| 1 | **Singleton** | محتاجين نسخة واحدة فيها الأجهزة والـ observers والـ role والـ policy، وكل الأجزاء تشوفها | `SmartHomeHub` | كل جزء بياخد `SmartHomeHub.Instance`، مفيش أكتر من hub | global state، وصعب تعمله mock في الـ unit test | Person 1 |
| 2 | **Factory Method** | إنشاء جهاز حسب نوعه من غير `new` و`switch` مكرر في كل مكان | `DeviceFactory` (abstract) و`LightFactory`, `ThermostatFactory`, `CameraFactory`, `LockFactory` | زرار **Add device**: بيختار الـ factory حسب النوع | كلاس زيادة لكل نوع جهاز | Person 2 |
| 3 | **Abstract Factory** | لما نركّب أجهزة شركة معينة في أوضة، لازم يكونوا نفس العائلة ومتوافقين | `IVendorFactory` و`AuroraFactory`, `NovaFactory` | زرار **Install kit**: بيركّب 4 أجهزة من نفس الـ vendor مرة واحدة | إضافة vendor جديد = كلاس جديد، وإضافة نوع جهاز = تعديل الواجهة وكل الـ factories | Person 2 |
| 4 | **Proxy** | الـ Guest مش مسموح له يتحكم في الكاميرا والقفل، وعايزين نسجل المحاولة | `IDeviceAccess` و`DeviceAccessProxy` و`DeviceControl` | Role = Guest ثم Switch على Door Lock: الطلب بيترفض (403) والتسجيل بيظهر في اللوج | كل تحكم بيعدي على فحص إضافي (طبقة صغيرة) | Person 3 |
| 5 | **Strategy** | سياسة الطاقة بتتغير وقت التشغيل (مريح / اقتصادي / البيت فاضي) من غير `if` متشعبة | `IEnergyPolicy` و`ComfortPolicy`, `EcoPolicy`, `AwayPolicy` و`EnergyManager` | **Switch policy** لـ Eco: اللمبات على 40% والترموستات 26 والكاميرا شغالة | كلاس لكل سياسة، والمستخدم لازم يعرف الفرق بينهم | Person 4 |
| 6 | **Observer** | تغيير أي جهاز لازم يوصل فورًا للـ UI وللـ activity log من غير ما الجهاز يعرف مين بيتابع | `IDeviceObserver` و`ActivityLogObserver`, `DashboardObserver` (الـ subject: `SmartHomeHub`) | أي تشغيل/إطفاء/منع بيظهر في اللوج على الصفحة على طول | الترتيب مش مضمون، وممكن تنسى تسجّل observer فمشوفش الحدث | Person 4 |
| 7 | **Facade** | الـ UI مش المفروض يعرف أجهزة ولا proxy ولا policies، عايز ميثود واحدة لكل زرار | `SmartHomeFacade` | كل زرار في الصفحة بينادي ميثود واحدة بس (`AddDevice`, `ApplyScene`, `Undo`, `SwitchPolicy`...) | لو الـ facade كبر أوي بيبقى God object | Person 5 |

---

## تجربة المشروع في 7 خطوات (كل خطوة بتوري pattern)

1. **Add device** - اكتب اسم وأوضة واضغط Add: بيتعمل جهاز جديد عن طريق **Factory Method**.
2. **Install kit** - اختار `Nova` وأوضة Study واضغط Install kit: بتتركب عائلة أجهزة كاملة عن طريق **Abstract Factory**.
3. **Group action** - اختار أوضة و`Off` أو `Dim` واضغط Apply to room: أمر واحد على كل أجهزة الأوضة عن طريق الـ **Facade**.
4. **Energy policy** - اختار `Eco` واضغط Switch policy: الأجهزة بتتغير حسب السياسة الجديدة (**Strategy**).
5. **Scene + Undo** - اختار `Good Night` واضغط Apply scene، بعدين Undo: الـ scene بيغيّر كل الأجهزة، والـ Undo بيرجّعها زي ما كانت (snapshot).
6. **Automation** - اكتب 31 في Simulated temperature واضغط Run rules: القاعدة "Night saving من 31" بتشتغل، وكل التغييرات بتظهر في اللوج (**Observer**).
7. **Guest denial** - غيّر Current user لـ `Guest` واضغط Set role، بعدين دوس Switch على أي Door Lock أو Camera: بيترفض عن طريق **Proxy**، والرفض بيتسجل.

---

## الملفات

| الملف | إيه ده |
|---|---|
| `Person1_Core.cs` | Module 1 - Core (Person 1) |
| `Person2_Devices.cs` | Module 2 - Devices (Person 2) |
| `Person3_Security.cs` | Module 3 - Security (Person 3) |
| `Person4_Automation.cs` | Module 4 - Automation (Person 4) |
| `Person5_App_UI.cs` | Module 5 - App / UI (Person 5) |
| `SmartHome.csproj` | ملف المشروع (.NET 8 Web) |
| `UML_Class_Diagram.png` | الـ UML class diagram (صورة واحدة، 5 modules و7 patterns) |
| `GUI_Screenshot.png` | صورة الواجهة بعد التجربة |
| `GUI_Guest_Denied.png` | صورة الرفض للـ Guest (Proxy) |

---

## ملاحظات

- **مفيش أي comments في الكود**، ومكان كل pattern مكتوب في الجدول اللي فوق.
- الواجهة صفحة واحدة (HTML + JS) جوّه `DashboardPage`، وبتكلم الـ C# من خلال الـ endpoints: `/api/add`, `/api/kit`, `/api/toggle`, `/api/group`, `/api/scene`, `/api/undo`, `/api/policy`, `/api/role`, `/api/automation`، و`/api/events` (Server-Sent Events للـ Observer).
- مفيش database ولا packages خارجية، كل حاجة في الذاكرة علشان المشروع يبقى بسيط.
