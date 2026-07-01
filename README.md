# AI Chat Token Streaming — محاكاة بث ردود الذكاء الاصطناعي

مشروع تعليمي مبني بـ **ASP.NET Core MVC** يحاكي عملية بث ردود نماذج الذكاء
الاصطناعي "كلمة بكلمة" (Token-by-Token) إلى واجهة المستخدم في الوقت الفعلي،
باستخدام تقنية **Server-Sent Events (SSE)**.

## 🎥 رابط الفيديو التوضيحي
> ضع هنا رابط الفيديو الذي يشرح تشغيل المشروع (YouTube / Drive / إلخ)
> https://youtu.be/XXXXXXXXXXX

## 🧱 التقنية المستخدمة

| العنصر | التقنية |
|---|---|
| الإطار (Framework) | ASP.NET Core MVC (.NET 8) |
| تقنية البث | Server-Sent Events (SSE) عبر `Response.WriteAsync` + `Content-Type: text/event-stream` |
| واجهة المستخدم | Razor View (`Index.cshtml`) + JavaScript خالص (`EventSource` API) |
| الإلغاء (Cancellation) | `HttpContext.RequestAborted` (CancellationToken) المرتبط تلقائياً بحالة اتصال HTTP |
| التخزين المؤقت للسرعة | `ConcurrentDictionary<string,int>` في الخادم (In-Memory) |

لا يحتاج المشروع لأي مكتبات NuGet خارجية؛ كل الاعتماديات مدمجة ضمن
`Microsoft.AspNetCore.App`.

## 💡 الفكرة الذكية (Smart Streaming Idea)

1. **إيقاف البث فورياً (Stop Mid-Stream):**
   عند الضغط على زر "إيقاف"، يقوم الجافاسكربت باستدعاء `eventSource.close()`
   لإغلاق الاتصال من جهة المتصفح. بما أن ASP.NET Core يربط
   `HttpContext.RequestAborted` مباشرة بحالة اتصال HTTP، فإن الخادم يكتشف
   الإغلاق فوراً ويتوقف عن توليد/إرسال أي كلمات إضافية — دون الحاجة لأي
   Polling أو طلب إضافي.

2. **التحكم الديناميكي في سرعة البث (Adjustable Throttle):**
   يحتوي الخادم على قاموس `ConcurrentDictionary` يربط كل جلسة بث
   (`clientId`) بسرعتها الحالية بالمللي ثانية. عند تحريك شريط السرعة في
   الواجهة أثناء بث جارٍ، يُرسل الجافاسكربت طلب `POST /Chat/UpdateSpeed`
   يُحدّث هذه القيمة في الخادم، وحلقة البث (`foreach` على الكلمات) تقرأ
   القيمة المحدثة قبل كل `Task.Delay`، مما يجعل تغيير السرعة يؤثر **فوراً**
   على البث الجاري دون الحاجة لإعادة إرساله من الصفر.

## 📁 هيكل المشروع

```
ChatStreamingDemo/
│
├── ChatStreamingDemo.csproj      # ملف المشروع (.NET 8، لا مكتبات إضافية)
├── Program.cs                    # نقطة الدخول وإعداد الـ Middleware
├── .gitignore
├── README.md
│
├── Controllers/
│   └── ChatController.cs         # Index / StreamResponse (SSE) / UpdateSpeed
│
├── Views/
│   ├── _ViewImports.cshtml
│   ├── _ViewStart.cshtml
│   ├── Shared/
│   │   └── _Layout.cshtml
│   └── Chat/
│       └── Index.cshtml          # واجهة الدردشة الرئيسية
│
└── wwwroot/
    ├── css/
    │   └── site.css              # تنسيق الواجهة
    └── js/
        └── chat.js                # منطق EventSource + الإيقاف + السرعة
```

## ▶️ طريقة التشغيل

1. تأكد من تثبيت **.NET 8 SDK**.
2. من داخل مجلد المشروع نفّذ:
   ```bash
   dotnet restore
   dotnet run
   ```
3. افتح المتصفح على الرابط الذي يظهر في الطرفية (عادة
   `https://localhost:5001` أو `http://localhost:5000`).
4. اكتب رسالة واضغط "إرسال" لمشاهدة الرد يظهر كلمة بكلمة، وجرّب زر
   "إيقاف" وشريط السرعة أثناء البث.

## 🔧 نقاط النهاية (Endpoints)

| Method | Route | الوصف |
|---|---|---|
| GET | `/Chat/Index` | الصفحة الرئيسية |
| GET | `/Chat/StreamResponse?message=...&clientId=...&speed=150` | بدء بث SSE للرد |
| POST | `/Chat/UpdateSpeed` (form: `clientId`, `speed`) | تحديث سرعة البث الجاري |

## ⚠️ ملاحظات تقنية مهمة

- تم تعطيل التخزين المؤقت الوسيط (`X-Accel-Buffering: no`) لضمان وصول كل
  كلمة فور إرسالها وعدم تجميعها بواسطة أي Reverse Proxy.
- في بيئة استضافة حقيقية خلف Nginx، تأكد من إضافة
  `proxy_buffering off;` في إعدادات الموقع لنفس السبب.
- الرد الحالي وهمي (`GenerateFakeAIResponse`)؛ لاستبداله برد حقيقي من
  نموذج ذكاء اصطناعي فعلي (مثل Anthropic API)، يكفي استبدال هذه الدالة
  باستدعاء stream فعلي وإرسال كل جزء يصل عبر نفس آلية `Response.WriteAsync`.
