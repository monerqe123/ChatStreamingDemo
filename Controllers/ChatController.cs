using System.Collections.Concurrent;
using System.Diagnostics;
using ChatStreamingDemo.Models;
using Microsoft.AspNetCore.Mvc;

namespace ChatStreamingDemo.Controllers
{
    public class ChatController : Controller
    {
        // =====================================================================
        // تخزين مؤقت (In-Memory) لسرعة البث الخاصة بكل عميل (clientId)
        // يسمح هذا بتحديث السرعة "لحظياً" أثناء البث الجاري (الفكرة الذكية المتقدمة)
        // ملاحظة: هذا مناسب لمشروع تجريبي/جامعي. في مشروع إنتاجي حقيقي
        // يفضل استخدام Cache موزع (Distributed Cache) أو SignalR بدلاً من Static Dictionary.
        // =====================================================================
        private static readonly ConcurrentDictionary<string, int> _clientSpeeds = new();

        // GET: /Chat  أو  /Chat/Index
        public IActionResult Index()
        {
            return View();
        }

        // =====================================================================
        // نقطة النهاية الرئيسية للبث عبر Server-Sent Events (SSE)
        // GET: /Chat/StreamResponse?message=...&clientId=...&speed=150
        // =====================================================================
        [HttpGet]
        public async Task StreamResponse(string message, string clientId, int speed = 150)
        {
            // 1) إعداد رؤوس (Headers) خاصة بـ SSE
            //    text/event-stream هو نوع المحتوى الإلزامي لبروتوكول SSE
            Response.Headers["Content-Type"] = "text/event-stream";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["Connection"] = "keep-alive";
            // يمنع أي Proxy (مثل Nginx) من تجميع البيانات قبل إرسالها للعميل
            Response.Headers["X-Accel-Buffering"] = "no";

            // تخزين السرعة الابتدائية لهذا العميل حتى يمكن تعديلها لاحقاً
            if (!string.IsNullOrWhiteSpace(clientId))
            {
                _clientSpeeds[clientId] = speed;
            }

            // 2) CancellationToken الخاص بالطلب: يتم تفعيله تلقائياً من ASP.NET Core
            //    عندما يغلق المتصفح الاتصال (مثلاً عبر eventSource.close())
            //    وهذا هو أساس ميزة "إيقاف البث" بدون أي كود إضافي من جهة الخادم
            var cancellationToken = HttpContext.RequestAborted;

            try
            {
                var fullResponse = GenerateFakeAIResponse(message);
                var tokens = fullResponse.Split(' ', StringSplitOptions.RemoveEmptyEntries);

                foreach (var token in tokens)
                {
                    // فحص الإلغاء قبل كل كلمة (طبقة حماية إضافية صريحة)
                    if (cancellationToken.IsCancellationRequested)
                    {
                        break;
                    }

                    // قراءة السرعة الحالية من القاموس (قد تكون تغيّرت أثناء البث
                    // عبر استدعاء UpdateSpeed من شريط التحكم في الواجهة)
                    var currentSpeed = speed;
                    if (!string.IsNullOrWhiteSpace(clientId) && _clientSpeeds.TryGetValue(clientId, out var storedSpeed))
                    {
                        currentSpeed = storedSpeed;
                    }

                    // تنسيق كل رسالة وفق بروتوكول SSE: "data: <النص>\n\n"
                    var safeToken = token.Replace("\n", " ").Replace("\r", " ");
                    await Response.WriteAsync($"data: {safeToken}\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken); // إرسال فوري بدون تجميع

                    // محاكاة زمن توليد "الكلمة" من نموذج الذكاء الاصطناعي
                    await Task.Delay(currentSpeed, cancellationToken);
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    // حدث خاص يُعلم الواجهة الأمامية أن البث انتهى بنجاح
                    await Response.WriteAsync("event: done\ndata: [DONE]\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                // هذا الاستثناء متوقع تماماً عند ضغط المستخدم على زر "إيقاف"
                // أو إغلاقه للصفحة؛ لا داعي لأي معالجة إضافية أو تسجيل خطأ
            }
            finally
            {
                // تنظيف الذاكرة بعد انتهاء/إلغاء البث
                if (!string.IsNullOrWhiteSpace(clientId))
                {
                    _clientSpeeds.TryRemove(clientId, out _);
                }
            }
        }

        // =====================================================================
        // نقطة نهاية لتحديث سرعة البث أثناء تشغيله (شريط التمرير)
        // POST: /Chat/UpdateSpeed
        // =====================================================================
        [HttpPost]
        public IActionResult UpdateSpeed(string clientId, int speed)
        {
            if (string.IsNullOrWhiteSpace(clientId) || speed < 10 || speed > 2000)
            {
                return BadRequest(new { message = "بيانات غير صالحة" });
            }

            _clientSpeeds[clientId] = speed;
            return Ok(new { message = "تم تحديث السرعة", speed });
        }

        public IActionResult Error()
        {
            // عرض صفحة خطأ ودّية مع رقم تعريفي للطلب (مفيد للتشخيص/الدعم الفني)
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }

        // =====================================================================
        // دالة مساعدة تولّد نصاً تجريبياً يحاكي رد نموذج ذكاء اصطناعي حقيقي
        // في مشروع حقيقي يمكن استبدال هذه الدالة باستدعاء فعلي لـ API خارجي
        // (مثل OpenAI أو Anthropic) مع بث النتائج تدريجياً بنفس الطريقة
        // =====================================================================
        private string GenerateFakeAIResponse(string userMessage)
        {
            if (string.IsNullOrWhiteSpace(userMessage))
            {
                userMessage = "سؤالك";
            }

            return $"شكراً لسؤالك حول \"{userMessage}\". " +
                   "هذا رد تجريبي يحاكي عملية توليد النصوص من نماذج الذكاء الاصطناعي الكبيرة، " +
                   "حيث يتم إرسال كل كلمة على حدة عبر تقنية Server-Sent Events فور توليدها، " +
                   "بدلاً من انتظار اكتمال الرد بالكامل ثم إرساله دفعة واحدة. " +
                   "يمكنك ملاحظة أن الكلمات تظهر تباعاً بشكل مشابه لتجربة الدردشة الحقيقية. " +
                   "يمكنك أيضاً إيقاف هذا البث في أي لحظة باستخدام زر الإيقاف، " +
                   "أو تعديل سرعة ظهور الكلمات باستخدام شريط التحكم في السرعة الموجود أسفل الصفحة. " +
                   "نأمل أن يكون هذا المثال مفيداً لفهم آلية عمل الـ Streaming في تطبيقات الذكاء الاصطناعي الحديثة.";
        }
    }
}
