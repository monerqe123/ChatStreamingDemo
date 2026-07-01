// =====================================================================
// chat.js
// مسؤول عن:
//   1) إرسال رسالة المستخدم وفتح اتصال SSE لاستقبال الرد كلمة بكلمة
//   2) عرض الكلمات في الواجهة فور وصولها (بدون إعادة تحميل الصفحة)
//   3) التعامل مع زر "إيقاف" لقطع البث فوراً
//   4) التعامل مع شريط السرعة لتعديل سرعة الظهور أثناء البث الجاري
// =====================================================================

// عناصر الواجهة
const chatBox = document.getElementById("chatBox");
const messageInput = document.getElementById("messageInput");
const sendBtn = document.getElementById("sendBtn");
const stopBtn = document.getElementById("stopBtn");
const speedRange = document.getElementById("speedRange");
const speedValue = document.getElementById("speedValue");

// EventSource الحالي (اتصال SSE المفتوح)، null إن لم يوجد بث جارٍ
let currentEventSource = null;

// معرف فريد لكل "جلسة بث" يُستخدم لربط شريط السرعة بالبث الجاري في الخادم
let currentClientId = null;

// ---------------------------------------------------------------------
// توليد معرف فريد بسيط (لا حاجة لمكتبة خارجية)
// ---------------------------------------------------------------------
function generateClientId() {
    return "client-" + Date.now() + "-" + Math.random().toString(36).slice(2, 9);
}

// ---------------------------------------------------------------------
// إضافة فقاعة رسالة جديدة إلى منطقة الدردشة وإرجاع عنصرها
// ---------------------------------------------------------------------
function appendMessage(text, sender) {
    const bubble = document.createElement("div");
    bubble.className = `message ${sender}`;
    bubble.textContent = text;
    chatBox.appendChild(bubble);
    chatBox.scrollTop = chatBox.scrollHeight; // تمرير تلقائي للأسفل
    return bubble;
}

// ---------------------------------------------------------------------
// تحديث حالة الأزرار حسب كون البث جارياً أم لا
// ---------------------------------------------------------------------
function setStreamingState(isStreaming) {
    sendBtn.disabled = isStreaming;
    stopBtn.disabled = !isStreaming;
    messageInput.disabled = isStreaming;
}

// ---------------------------------------------------------------------
// إرسال الرسالة وبدء استقبال البث عبر EventSource
// ---------------------------------------------------------------------
function sendMessage() {
    const text = messageInput.value.trim();
    if (!text) return;

    // إغلاق أي اتصال بث سابق لم يُغلق بعد (احتياطياً)
    if (currentEventSource) {
        currentEventSource.close();
    }

    // عرض رسالة المستخدم في الواجهة
    appendMessage(text, "user");
    messageInput.value = "";

    // إنشاء فقاعة فارغة لرد الذكاء الاصطناعي، ستُملأ تدريجياً
    const aiBubble = appendMessage("", "ai");
    aiBubble.classList.add("streaming");

    // معرف جديد لهذه الجلسة (يُستخدم في UpdateSpeed لاحقاً)
    currentClientId = generateClientId();
    const initialSpeed = speedRange.value;

    // بناء رابط البث مع تمرير الرسالة والمعرف والسرعة كـ Query Parameters
    const url =
        `/Chat/StreamResponse?message=${encodeURIComponent(text)}` +
        `&clientId=${encodeURIComponent(currentClientId)}` +
        `&speed=${encodeURIComponent(initialSpeed)}`;

    // فتح اتصال Server-Sent Events
    // المتصفح يتكفل تلقائياً بالحفاظ على الاتصال مفتوحاً واستقبال الأحداث
    currentEventSource = new EventSource(url);

    // كل رسالة عادية (data: ...) تصل هنا وتمثل كلمة واحدة من الرد
    currentEventSource.onmessage = function (event) {
        // نضيف الكلمة إلى الفقاعة الحالية مع مسافة فاصلة
        aiBubble.textContent += (aiBubble.textContent ? " " : "") + event.data;
        chatBox.scrollTop = chatBox.scrollHeight;
    };

    // حدث مخصص "done" يرسله الخادم عند اكتمال الرد بالكامل بنجاح
    currentEventSource.addEventListener("done", function () {
        finishStreaming(aiBubble);
    });

    // في حال حدوث خطأ في الاتصال (أو إغلاقه من طرف الخادم/الشبكة)
    currentEventSource.onerror = function () {
        finishStreaming(aiBubble);
    };

    setStreamingState(true);
}

// ---------------------------------------------------------------------
// إنهاء حالة البث (سواء انتهى بنجاح أو تم إيقافه أو حدث خطأ)
// ---------------------------------------------------------------------
function finishStreaming(aiBubble) {
    if (currentEventSource) {
        currentEventSource.close(); // إغلاق الاتصال فعلياً من جهة العميل
        currentEventSource = null;
    }
    aiBubble.classList.remove("streaming");
    currentClientId = null;
    setStreamingState(false);
}

// ---------------------------------------------------------------------
// زر الإيقاف: يغلق اتصال SSE فوراً من جهة المتصفح.
// بما أن الخادم يعتمد على HttpContext.RequestAborted (المرتبط مباشرة
// بحالة الاتصال HTTP)، فإن إغلاق الاتصال هنا يوقف الخادم عن توليد/إرسال
// أي كلمات إضافية على الفور، دون الحاجة لأي طلب إضافي.
// ---------------------------------------------------------------------
stopBtn.addEventListener("click", function () {
    if (currentEventSource) {
        const lastBubble = chatBox.querySelector(".message.ai.streaming");
        currentEventSource.close();
        currentEventSource = null;
        if (lastBubble) {
            lastBubble.classList.remove("streaming");
            lastBubble.textContent += " [تم إيقاف البث بواسطة المستخدم]";
        }
    }
    currentClientId = null;
    setStreamingState(false);
});

// ---------------------------------------------------------------------
// شريط السرعة: عند تحريكه أثناء بث جارٍ، نرسل القيمة الجديدة إلى الخادم
// عبر طلب POST منفصل (UpdateSpeed)، والذي يقوم بتحديث قاموس السرعات
// في الخادم فيقرأه حلقة البث في الطلب التالي لكل كلمة (Task.Delay).
// ---------------------------------------------------------------------
speedRange.addEventListener("input", function () {
    speedValue.textContent = speedRange.value;

    if (currentClientId) {
        fetch("/Chat/UpdateSpeed", {
            method: "POST",
            headers: { "Content-Type": "application/x-www-form-urlencoded" },
            body: `clientId=${encodeURIComponent(currentClientId)}&speed=${encodeURIComponent(speedRange.value)}`
        }).catch(() => {
            // تجاهل أخطاء الشبكة البسيطة هنا، ليست حرجة لتجربة المستخدم
        });
    }
});

// ---------------------------------------------------------------------
// ربط الأحداث بعناصر الواجهة
// ---------------------------------------------------------------------
sendBtn.addEventListener("click", sendMessage);

messageInput.addEventListener("keydown", function (e) {
    // إرسال بالضغط على Enter (بدون Shift، للسماح بأسطر جديدة عبر Shift+Enter)
    if (e.key === "Enter" && !e.shiftKey) {
        e.preventDefault();
        sendMessage();
    }
});
