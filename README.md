<div dir="rtl">

# لقطة — Laqta

أداة خفيفة لتصوير الشاشة على ويندوز، تشتغل في الخلفية دائماً. اضغط زر واحد، وصوّر نافذة أو حدد منطقة، أو انسخ أي نص يطلع على شاشتك.

<p align="center"><img src="docs/screenshot.png" width="720" alt="واجهة لقطة"></p>

## المميزات

- **تصوير نافذة أو منطقة:** اضغط زر التصوير، ثم مرّر الماوس على أي نافذة واضغط كليك لتصويرها، أو اسحب بالماوس لتحديد منطقة.
- **حفظ ونسخ تلقائي:** الصورة تنحفظ في المجلد اللي تختاره (PNG أو JPG) وتنسخ للحافظة بنفس الوقت.
- **معاينة سريعة:** بعد كل لقطة تطلع صورة صغيرة تحت يمين الشاشة عشان تتأكد وش صوّرت.
- **نسخ النص من الشاشة (OCR):** اضغط زر نسخ النص وحدد أي جزء من مقال أو صورة، والنص ينسخ لك مباشرة. يدعم العربي والإنجليزي، ويشتغل بدون إنترنت باستخدام محرك ويندوز نفسه.
- **سجل النصوص المنسوخة:** كل نص تنسخه ينحفظ في تبويب "النصوص"، وتقدر تنسخه مرة ثانية بضغطة.
- **معرض لآخر اللقطات:** تفتح أي صورة أو تحذفها أو تنسخ النص اللي فيها.
- **أزرار تختارها بنفسك:** لزر التصوير ولزر نسخ النص.
- **خفيف جداً:** حجمه أقل من 100 KB، ويستهلك تقريباً 30 MB رام وهو في الخلفية.

## التحميل والتشغيل

1. حمّل `Laqta.exe` من صفحة [Releases](../../releases).
2. شغّله، وبيطلع له أيقونة جنب الساعة.
3. أول مرة ممكن يطلع تحذير ويندوز الأزرق (**Windows protected your PC**)، لأن البرنامج ما عليه توقيع شركة. اضغط **More info** ثم **Run anyway**.

> **ملاحظة:** في ويندوز 11، زر PrintScreen يفتح أداة القص (Snipping Tool) بعد. الأفضل تغيّر زر التصوير من واجهة البرنامج لزر ثاني.

## المتطلبات

- ويندوز 10 أو 11.
- لقراءة النص العربي: حزمة اللغة العربية في ويندوز. لو ما كانت موجودة، تقدر تضيفها من **Settings ← Time & language ← Language**، أو بهذا الأمر في PowerShell كمسؤول:

</div>

```powershell
Add-WindowsCapability -Online -Name "Language.OCR~~~ar-SA~0.0.1.0"
```

<div dir="rtl">

## البناء من الكود

ما يحتاج تثبيت أي شي، المترجم موجود أصلاً في ويندوز:

</div>

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

<div dir="rtl">

## أين تنحفظ البيانات

- الصور: المجلد اللي تختاره (الافتراضي `Pictures\Laqta`).
- الإعدادات وسجل النصوص: `%APPDATA%\Laqta`.

## الرخصة

[MIT](LICENSE)

</div>

---

**English:** Laqta is a lightweight Windows screenshot tool that lives in the tray. Press a hotkey, then click a window or drag a region to capture it. A second hotkey copies text from any part of the screen using the built-in Windows OCR engine (Arabic and English, works offline). Written in C# / WinForms with no dependencies; build with `build.ps1`.
