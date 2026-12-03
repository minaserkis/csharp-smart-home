# Smart Home (C#) - مشروع البيت الذكي

مشروع C# صغير لشخصين. بيشتغل كموقع بسيط على `localhost:5080`.
A small C# smart home app for a team of 2. It runs as a simple web page.

## تقسيم الشغل / Team split

| الشخص / Person | الملف / File | الـ Modules | الـ Patterns |
|---|---|---|---|
| Person A | `PersonA_Accounts_Devices.cs` | 1) Accounts/Roles, 2) Devices, Rooms & Group Actions | Factory Method, Adapter, Composite, Proxy |
| Person B | `PersonB_Scenes_Monitoring_Energy.cs` | 3) Scenes, Rules & Scheduling, 4) Monitoring, Alerts & Status, 5) Energy Policies & Reports (+ الصفحة والـ API) | Command, Observer, Strategy |

نقطة الربط بين الملفين / How the files connect: `IControl` و `IDeviceObserver` و `Device` معرّفين في ملف A، وملف B بيستخدمهم (Commands بتتنفذ عن طريق الـ Proxy، والـ Observers بتتسجل على الـ Devices).

## جدول الـ Patterns / Pattern matrix

| Pattern | المشكلة / Problem | الـ Classes | السيناريو / Scenario | المقايضة / Trade-off | الملف |
|---|---|---|---|---|---|
| Factory Method | إنشاء جهاز حسب نوعه من غير `new` في كل مكان | `DeviceCreator`, `LightCreator`, `AcCreator`, `HeaterCreator` | زرار Add device بيعمل Light أو AC أو Heater | كلاسات أكتر مقابل إضافة نوع جديد بسهولة | A |
| Adapter | سخان قديم بواجهة مختلفة (`SetPowerLevel`) | `OldHeater`, `HeaterAdapter`, `Device` | تشغيل Bedroom Heater زي أي جهاز | طبقة زيادة صغيرة | A |
| Composite | التعامل مع غرفة أو دور كامل بنفس الطريقة | `IRoomPart`, `Room`, `RoomGroup` | "All off" على Ground Floor يطفي كل أجهزته | الشجرة بتتعمل يدوي، التعامل مع الأطفال في كل مستوى | A |
| Proxy | منع حد من التحكم في جهاز | `IControl`, `DeviceProxy` | الـ Guest يقدر يشغل Lights بس، AC بيتمنع | كل تحكم بيمر على فحص إضافي | A |
| Command | تشغيل مجموعة أوامر والرجوع فيها | `ICommand`, `SwitchCommand`, `Scene`, `SceneManager` | Scene "Good Night" وبعدها Undo | كلاس لكل نوع أمر | B |
| Observer | إبلاغ أكتر من جهة لما جهاز يتغير | `IDeviceObserver`, `AlertObserver`, `LogObserver` (الـ subject هو `Device`) | تشغيل AC يطلع Alert ويتسجل في Activity | الترتيب مش مضمون، وممكن تنسى تسجل Observer | B |
| Strategy | تغيير سياسة الطاقة وقت التشغيل | `IEnergyPolicy`, `ComfortPolicy`, `EcoPolicy`, `NightPolicy`, `EnergyManager` | اختيار Eco يطفي الأجهزة فوق 1500W | كلاس لكل سياسة | B |

## ملاحظات على الـ Modules

1. Accounts/Roles: Owner و Member يتحكموا في كل حاجة، Guest في الـ Lights بس.
2. Devices, Rooms & Group Actions: أجهزة جوه غرف جوه أدوار، وزرار All on / All off.
3. Scenes, Rules & Scheduling: Scenes، وقاعدة "الحرارة 28 أو أكتر تشغل Cool Down"، وتغيير الوقت لـ 22:00 يشغل Good Night.
4. Monitoring, Alerts & Status: Alerts للأجهزة العالية الاستهلاك وسجل آخر الأحداث.
5. Energy Policies & Reports: السياسات والاستهلاك الحالي بالواط وتقدير kWh لليوم.

## التشغيل / Run

1. حط الملفات الثلاثة في فولدر واحد: `SmartHome.csproj` و `PersonA_Accounts_Devices.cs` و `PersonB_Scenes_Monitoring_Energy.cs`.
2. افتح terminal في الفولدر وشغّل `dotnet run` (محتاج .NET 8).
3. افتح `http://localhost:5080`.

الصور: `UML_Patterns.svg` (رسم الـ patterns) و `GUI_Screenshot.svg` (شكل الصفحة).

![UML](UML_Patterns.svg)

![GUI](GUI_Screenshot.svg)
