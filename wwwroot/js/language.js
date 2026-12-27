(() => {
    "use strict";
    if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", start, {once:true});
    else start();
    function start() {
        if (document.querySelector(".teamly-language")) return;
        const key = "teamly.language";
        const html = document.documentElement;
        const original = new WeakMap();
        const ignored = 'script,style,svg,code,pre,template,[translate="no"],[contenteditable],#teamly-work-assistant .wa-msg:not([data-greeting]),#messages-area :is(.message-bubble,.sender-name),.chat-messages .message:not([data-greeting]),.message-text,.message-content:not([data-greeting] *),.review-text,.review-comment,.about-description:not([data-empty]),.profile-tagline,#welcomeName,.portfolio-item-copy,.experience-list,.review-item,.instructions,#profileName,#providerSidebarName,.sidebar-profile-info h3,.project-name,.client-name,.provider-name,.user-name,.profile-name,.signature,[data-user-content]';
        const attrs = ["placeholder", "aria-label", "title", "alt", "data-label"];
        let language = "en", catalog, loading;
        const normalize = value => value.replace(/\s+/g," ").trim().replace(/’/g,"'").toLowerCase();
        const say = text => translate(text.trim());
        // Sentences that carry a name, number or date. Each captured part is translated on its own.
        const sentences = [
            [/^Matched (\d+) of (\d+) .+?(?: · (\d+) followed)?$/i, (_,a,b,c) => `النتائج: ${a} من ${b}` + (c ? ` · تتابع: ${c}` : "")],
            [/^Showing (\d+)[–-](\d+) of (\d+)$/i, (_,a,b,c) => `عرض ${a}–${b} من ${c}`],
            [/^Step (\d+) of (\d+)$/i, "الخطوة $1 من $2"],
            [/^View details for (.+)$/i, (_,x) => `عرض تفاصيل ${say(x)}`],
            [/^Details for (.+)$/i, (_,x) => `تفاصيل ${say(x)}`],
            [/^Edit (.+)$/i, (_,x) => `تعديل ${say(x)}`],
            [/^Report #(\d+) · (.+)$/i, (_,n,x) => `بلاغ #${n} · ${say(x)}`],
            [/^More actions for (.+)$/i, (_,x) => `خيارات أخرى لـ ${say(x)}`],
            [/^Browse (.+) providers$/i, (_,x) => `تصفّح مزوّدي ${say(x)}`],
            [/^Open (.+)'s account$/i, (_,x) => `فتح حساب ${x}`],
            [/^Log out (.+)$/i, (_,x) => `تسجيل خروج ${x}`],
            [/^(\d+) unread notifications?$/i, "إشعارات غير مقروءة: $1"],
            [/^(\d+) total requests?$/i, "إجمالي الطلبات: $1"],
            [/^(\d+) providers? selected$/i, "المزوّدون المختارون: $1"],
            [/^(\d+) files? saved$/i, "الملفات المحفوظة: $1"],
            [/^(\d+) individual · (\d+) compan(?:y|ies)$/i, "أفراد: $1 · شركات: $2"],
            [/^([+-]\d+) this period$/i, "$1 خلال هذه الفترة"],
            [/^(\d+) successful transactions?$/i, "معاملات ناجحة: $1"],
            [/^([\d,.]+) JOD over the last (\d+) months( · .+)?$/i, (_,a,b,c) => `${a} د.أ خلال آخر ${b} أشهر${c ? " · " + say(c.slice(3)) : ""}`],
            [/^New request: (.+?) · (.+)$/i, (_,x,rest) => `طلب جديد: ${x} · ${say(rest)}`],
            [/^(\d+) requests? needs? your response\.$/i, "طلبات بانتظار ردك: $1"],
            [/^Hi, I'm Sara! (.+)$/i, (_,x) => `مرحبًا، أنا سارة! ${say(x)}`],
            [/^Instructions for (.+)$/i, "تعليمات لـ $1"],
            [/^Received (.+)$/i, (_,x) => `تم الاستلام ${say(x)}`],
            [/^Reference · (.+)$/i, "المرجع · $1"],
            [/^View (booking|project|request) #(\d+)( →)?$/i, (_,x,n,a) => `عرض ${say(x)} #${n}${a || ""}`],
            [/^Choose (\d{1,2}:\d{2} [AP]M)$/i, (_,x) => `اختيار ${say(x)}`],
            [/^(\d{1,2}:\d{2} [AP]M), booked$/i, (_,x) => `${say(x)}، محجوز`],
            [/^You have an overdue compensation of ([\d,.]+) JOD for booking #(\d+)\. Pay it from the Payments page before making a new booking\.$/i, "عليك تعويض متأخر بقيمة $1 د.أ للحجز #$2. ادفعه من صفحة الدفعات قبل إجراء حجز جديد."],
            [/^Confirm this only if the client paid you ([\d,.]+) JOD in cash\. The claim will be recorded as paid\.$/i, "أكّد فقط إذا دفع لك العميل $1 د.أ نقدًا. ستُسجّل المطالبة كمدفوعة."],
            [/^Review & pay ([\d,.]+) JOD$/i, "مراجعة ودفع $1 د.أ"],
            [/^Starts at (\d.+)$/i, (_,x) => `يبدأ الساعة ${say(x)}`],
            [/^Due on acceptance: ([\d.]+) JOD \(deposit ([\d.]+) \+ TEAMLY fee 15% ([\d.]+)\)\. Remaining service balance: ([\d.]+) JOD\.$/i, "المستحق عند القبول: $1 د.أ (عربون $2 + رسوم TEAMLY ‏15% $3). المتبقي من سعر الخدمة: $4 د.أ."],
            [/^Until (\d.+)$/i, (_,x) => `حتى ${say(x)}`],
            [/^(\d+) messages?$/i, "الرسائل: $1"],
            [/^Delete chat: (.+)$/i, (_,x) => `حذف المحادثة: ${say(x)}`],
            [/^([\d,.]+) JOD per unit \(max (\d+)\)$/i, "$1 د.أ للوحدة (الحد الأقصى $2)"],
            [/^· ([\d,.]+) JOD per unit \(max (\d+)\)$/i, "· $1 د.أ للوحدة (الحد الأقصى $2)"],
            [/^(\d+) \/ (\d+) filled$/i, "اكتمل $1 / $2"],
            [/^Successful (?:payments|transactions) total ([\d,.]+) JOD\.(?: Other statuses remain listed in the table\.)?$/i, "مجموع الدفعات الناجحة $1 د.أ."],
            [/^Enter the 6-digit code for (.+?)\.$/i, "أدخل الرمز المكوّن من 6 أرقام الخاص بـ $1."],
            [/^Enter the 6-digit verification code sent to (.+?)\.?$/i, "أدخل رمز التحقق المكوّن من 6 أرقام المرسل إلى $1."],
            [/^(\d+) free messages? left$/i, "الرسائل المجانية المتبقية: $1"],
            [/^(.+\d{4}), (\d+) hours? blocked$/i, (_,x,h) => `${say(x)}، ساعات محجوبة: ${h}`],
            [/^(\d+) hours? blocked$/i, "ساعات محجوبة: $1"],
            [/^Duration:? (.+)$/i, (_,x) => `المدة: ${say(x)}`],
            [/^Contact message #(\d+) from (.+?): (.+)$/i, (_,n,who,x) => `رسالة تواصل رقم ${n} من ${who}: ${say(x)}`],
            [/^Includes (?:sandbox transactions|test payments)$/i, "يشمل دفعات تجريبية"],
            [/^Project summary\. Total listed budget ([\d,.]+) JOD\.?$/i, "ملخص المشاريع. إجمالي الميزانيات $1 د.أ."],
            [/^([\d.]+) out of 5 stars$/i, "$1 من 5 نجوم"],
            [/^(.+) \((\d+(?:\.\d+)?%)\)$/, (all,x,p) => say(x) === x.trim() ? all : `${say(x)} (${p})`],
            [/^(Business name|Service category|Service location|Starting price|Portfolio|Description) (complete|missing)$/i, (_,x,s) => `${say(x)}: ${s.toLowerCase() === "complete" ? "مكتمل" : "ناقص"}`],
            [/^Respond by (.+)$/i, (_,x) => `الرد قبل ${say(x)}`],
            [/^Please respond by (.+?)\.$/i, (_,x) => `يرجى الرد قبل ${say(x)}.`],
            [/^A video meeting started for (.+)\. Join from the project chat\.$/i, "بدأ اجتماع فيديو لمشروع $1. انضم من محادثة المشروع."],
            [/^(\d+) min$/i, "$1 دقيقة"],
            [/^New message about (.+)\.$/i, "رسالة جديدة بخصوص $1."],
            [/^Your request for (.+) was (accepted|declined)\. Project #(\d+)\.$/i, (_,x,s,p) => `${s.toLowerCase() === "accepted" ? "تم قبول" : "تم رفض"} طلبك لمشروع ${x}. المشروع #${p}.`],
            [/^Your request for (.+) was declined\. Project #(\d+)\.\s+Reason: ([\s\S]+)$/i, (_,x,p,why) => `تم رفض طلبك لمشروع ${x}. المشروع #${p}.\nالسبب: ${why}`],
            [/^The request for (.+) was withdrawn\. No reply is needed\.$/i, "سُحب الطلب الخاص بمشروع $1. لا يلزم الرد."],
            [/^The request for (.+) expired without a response\..*$/i, "انتهت صلاحية الطلب الخاص بمشروع $1 دون رد. يمكنك اختيار مزوّد آخر."],
            [/^A client requested (.+) for (\d.+?)\. Respond within 48 hours\.$/i, (_,x,d) => `طلب أحد العملاء خدمتك لمشروع ${x} بتاريخ ${say(d)}. الرد خلال 48 ساعة.`],
            [/^Your request for (.+) could not be accepted because (.+) confirmed another booking at the same time\. Choose another day or time and send it again\.$/i, "تعذّر قبول طلبك لمشروع $1 لأن $2 أكّد حجزًا آخر في الوقت نفسه. اختر يومًا أو وقتًا آخر وأرسل طلبك من جديد."],
            [/^(.+) exceeds the limit \((\d+) MB\)\.$/i, "$1 أكبر من الحد المسموح ($2 ميغابايت)."],
            [/^(.+) has an unsupported file type\. Choose JPG, PNG, WEBP, MP4, MOV, or WEBM\.$/i, "نوع الملف $1 غير مدعوم. اختر JPG أو PNG أو WEBP أو MP4 أو MOV أو WEBM."],
            [/^Task email sent to (.+?)\.$/i, "تم إرسال مهمة بالبريد إلى $1."],
            [/^Unsupported or oversized file: (.+)\. Use JPG, PNG, WEBP up to 10 MB or MP4, MOV, WEBM up to 50 MB\.$/i, "ملف غير مدعوم أو أكبر من المسموح: $1. استخدم JPG أو PNG أو WEBP حتى 10 ميغابايت، أو MP4 أو MOV أو WEBM حتى 50 ميغابايت."],
            [/^(.+) responded to a project$/i, "ردّ $1 على أحد المشاريع"],
            [/^Hello (.+?)\. (.+) invited you to review this client request\.$/i, "مرحبًا $1. دعاك $2 لمراجعة طلب هذا العميل."],
            [/^Your response has already been recorded: (.+?)\.$/i, (_,x) => `تم تسجيل ردّك مسبقًا: ${say(x)}.`],
            [/^Your response is saved as (.+?)\. The company owner has been notified\.$/i, (_,x) => `تم حفظ ردّك: ${say(x)}. تم إشعار صاحب الشركة.`],
            [/^Review your (.+) subscription before testing CliQ in JOD\.$/i, (_,x) => `راجع اشتراك خطة ${say(x)} قبل تجربة الدفع عبر CliQ بالدينار.`],
            [/^(\d+) of (\d+) accepted requests used this month$/i, "الطلبات المقبولة هذا الشهر: $1 من $2"],
            [/^Your (Professional|Business) plan ends on (.+?)\. After that your account returns to Free\.$/i, (_,x,d) => `تنتهي خطة ${say(x)} في ${say(d)}. بعدها يعود حسابك إلى المجانية.`],
            [/^Your (Professional|Business) plan ends on (.+?)\. Renew it to keep its features\.$/i, (_,x,d) => `تنتهي خطة ${say(x)} في ${say(d)}. جدّدها للاحتفاظ بميزاتها.`],
            [/^Your (Professional|Business) plan ended and your account is now on Free\.$/i, (_,x) => `انتهت خطة ${say(x)} وأصبح حسابك على الخطة المجانية.`],
            [/^Your (Professional|Business) plan is still active\. Your account returns to Free when it ends\.$/i, (_,x) => `خطة ${say(x)} ما زالت مفعّلة. يعود حسابك إلى المجانية عند انتهائها.`],
            [/^You reached your (Free|Professional) plan limit for this month\. Upgrade your plan to accept this request\.$/i, (_,x) => `وصلت إلى حد خطة ${say(x)} لهذا الشهر. رقِّ خطتك لقبول هذا الطلب.`],
            [/^This renewal adds one month after (.+)\.$/i, (_,d) => `يضيف هذا التجديد شهرًا بعد ${say(d)}.`],
            [/^(\d+(?:\.\d+)?) hours$/i, "$1 ساعة"],
            [/^The (.+) plan is already active on this provider account\. No payment is needed\.$/i, (_,x) => `خطة ${say(x)} مفعّلة على هذا الحساب. لا يلزم الدفع.`],
            [/^Selected date: (.+)\. Choose a time below\.$/i, (_,x) => `التاريخ المختار: ${say(x)}. اختر وقتًا أدناه.`],
            [/^Booked hours for this day: (.+)\.$/i, (_,x) => `الساعات المحجوزة في هذا اليوم: ${say(x)}.`],
            [/^Partially booked: (.+)\. Select to see times\.$/i, (_,x) => `محجوز جزئيًا: ${say(x)}. اختره لعرض الأوقات.`],
            [/^Start time: (.+?)\. Choose how many consecutive hours you need\.$/i, (_,x) => `وقت البدء: ${say(x)}. اختر عدد الساعات المتتالية.`],
            [/^Start time: (.+?)\. Choose how many (.+) you need\.$/i, (_,x,u) => `وقت البدء: ${say(x)}. اختر الكمية المطلوبة (${say(u)}).`],
            [/^How many (.+) do you need\?$/i, (_,u) => `ما الكمية المطلوبة؟ (${say(u)})`],
            [/^Choose a date and time for (.+) before sending the request\.$/i, "اختر تاريخًا ووقتًا لـ $1 قبل إرسال الطلب."],
            [/^Your project is saved\. (\d+) provider requests? (?:was|were) sent\.$/i, "تم حفظ مشروعك. الطلبات المرسلة: $1."],
            [/^(.+) selected for (\S+) at (.+)\. Click Send Request to send the request\.$/i, (_,name,day,time) => `اخترت ${name} بتاريخ ${day} الساعة ${say(time)}. اضغط إرسال الطلب لإرساله.`],
            [/^(.+) selected\. Click Send Request to submit it\.$/i, "اخترت $1. اضغط إرسال الطلب لإرساله."],
            [/^(.+): (This provider's time is already booked\. Choose another time\.|Choose a future time and a valid duration\.)$/i, (_,name,text) => `${name}: ${say(text)}`],
            [/^Request sent to (.+)\. Waiting for a response\.$/i, "أُرسل الطلب إلى $1. بانتظار الرد."],
            [/^Image selected: (.+)\. Add a message or press Send\.$/i, "الصورة المختارة: $1. أضف رسالة أو اضغط إرسال."],
            [/^(.+) registered$/i, (all,x) => say(x) === x.trim() ? all : `تسجيل جديد: ${say(x)}`],
            [/^Remaining balance: ([\d,.]+) JOD\.?$/i, "الرصيد المتبقي: $1 د.أ."],
            [/^Upload a setup photo and sign the cash receipt\. The client must confirm the same amount before it is recorded\. Remaining balance: ([\d,.]+) JOD\.?$/i, "ارفع صورة للتجهيز ووقّع إيصال المبلغ النقدي. يجب أن يؤكد العميل المبلغ نفسه قبل تسجيله. الرصيد المتبقي: $1 د.أ."]
        ];
        const month = "Jan(?:uary)?|Feb(?:ruary)?|Mar(?:ch)?|Apr(?:il)?|May|June?|July?|Aug(?:ust)?|Sep(?:tember)?|Oct(?:ober)?|Nov(?:ember)?|Dec(?:ember)?";
        const monthFirst = new RegExp(`\\b(${month}) (\\d{1,2}), (\\d{4})(,?)`, "g");
        const dayFirst = new RegExp(`\\b(\\d{1,2}) (${month}) (?=\\d{4})`, "g");
        const localizeDates = text => text
            .replace(monthFirst, (_,m,day,year,comma) => `${day} ${say(m)} ${year}${comma && "،"}`)
            .replace(dayFirst, (_,day,m) => `${day} ${say(m)} `)
            .replace(/\b(Mon|Tues|Wednes|Thurs|Fri|Satur|Sun)day,? (?=\d)/g, day => say(day.replace(/,? $/,"")) + "، ")
            .replace(/(\d{1,2}:\d{2}(?::\d{2})?)\s(AM|PM)\b/g, (_,time,half) => `${time} ${half === "AM" ? "ص" : "م"}`)
            .replace(/(\d{4}) at (?=\d)/g, "$1 · ")
            .replace(/([صم]) Amman\b/g, "$1 بتوقيت عمّان");
        function translate(text) {
            if (!catalog || !/[a-z]/i.test(text)) return text;
            const core = text.trim();
            const bookings = core.match(/^(\d+) bookings?$/i);
            if (bookings) {
                const count = Number(bookings[1]);
                if (count === 1) return "حجز واحد";
                if (count === 2) return "حجزان";
                return count + (count % 100 >= 3 && count % 100 <= 10 ? " حجوزات" : " حجز");
            }
            if (/^[·|] /.test(core)) return text.replace(core, () => core.slice(0,2) + say(core.slice(2)));
            const lookup = s => Object.hasOwn(catalog, normalize(s)) ? catalog[normalize(s)] : null;
            const pickup = core.match(/^Pickup · (\d{2}) ([A-Z][a-z]{2}) (\d{4}) · (\d{1,2}:\d{2}) (AM|PM) Amman$/);
            if (pickup) {
                const [, day, month, year, time, period] = pickup;
                const fullMonth = "January February March April May June July August September October November December"
                    .split(" ").find(name => name.startsWith(month));
                return `موعد الاستلام · ${Number(day)} ${lookup(fullMonth || month) || month} ${year} · ${time} ${period === "AM" ? "ص" : "م"} بتوقيت عمّان`;
            }
            let result = lookup(core);
            if (!result && core.includes("|")) result = core.split("|").map(s => lookup(s) || s.trim()).join(" | ");
            if (!result) {
                const parts = core.match(/^([←→‹›+✓•★\s]*)(.*?)([\s?!…:.→←›*]*)$/s);
                const label = lookup(parts[2]);
                if (label) {
                    const suffix = parts[3].replace(/\?/g,"؟");
                    result = parts[1] + label + (/[.؟!]$/.test(label) && label.endsWith(suffix[0]) ? suffix.slice(1) : suffix);
                }
            }
            if (!result) {
                const sentence = sentences.find(([pattern]) => pattern.test(core));
                if (sentence) result = core.replace(...sentence);
                // Lists of known labels, such as "Decoration, Catering".
                else if (/^[^.]+, [^.]+$/.test(core) && core.split(", ").every(lookup)) result = core.split(", ").map(lookup).join("، ");
                if (result === core) result = null;
            }
            // Translate each side of a separator on its own, so names between them stay as written.
            if (!result && /\s[·|]\s/.test(core)) result = core.split(/(\s+[·|]\s+)/).map(s => /[a-z]/i.test(s) ? say(s) : s).join("");
            if (!result) {
                result = localizeDates(core).replace(/^(Hello|Welcome back)[,!]\s*/i, "مرحبًا، ")
                    .replace(/^(\d+) ready for pickup$/i,"جاهز للاستلام: $1")
                    .replace(/^(\d+) need your review$/i,"بانتظار مراجعتك: $1")
                    .replace(/\b(January|February|March|April|May|June|July|August|September|October|November|December)(?= \d{4})/g,s=>lookup(s))
                    .replace(/^Current plan: (.+)$/i, (_,plan) => "الخطة الحالية: " + (lookup(plan) || plan))
                    .replace(/^One step left\. Add your (.+)\.$/i, (_,field) => "خطوة أخيرة. أضف " + (lookup(field) || field))
                    .replace(/^(\d+) details left to complete your profile\.$/i,"تبقّى $1 لإكمال ملفك.")
                    .replace(/^(\d+) requests? needs? your reply$/i,"طلبات بانتظار ردك: $1")
                    .replace(/(\d+)\s+providers? found/i, "عدد المزوّدين المتاحين $1")
                    .replace(/(\d+)\s+services? selected/i, "الخدمات المختارة $1")
                    .replace(/(\d+)\s+of\s+(\d+)/gi, "$1 من $2")
                    .replace(/\b(project|request|booking|version|agreement|page|total|location|budget|service|deposit|client|provider|current plan|status)\s*(?=[:#\d])/gi, s => (lookup(s) || s.trim()) + " ")
                    .replace(/(\d+\s+)(bookings?|providers?|services?|projects?|requests?|transactions?|payments?|reviews?|updates?|unread|days?|hours?|photos?|packages?|items?|stars?|pending|accepted|closed|total)\b/gi,(_,number,s) => number + (lookup(s) || s))
                    .replace(/\b(JOD|USD|AM|PM)\b/g,s => lookup(s) || s);
                if (/[·|]/.test(result)) result = result.split(/(\s*[·|]\s*)/).map(s => /[a-z]/i.test(s) && s !== core ? say(s) : s).join("");
                // People write their own English sentences. Leave those whole instead of translating stray words in them.
                const leftover = result.replace(/\S+@\S+|https?:\S+/g, "").match(/(?<![A-Za-z])[a-z]{2,}(?![A-Za-z])/g) || [];
                if (leftover.length >= 2) result = core;
            }
            return text.replace(core, () => result.replace(/[←→]/g,c=>c==="←"?"→":"←"));
        }
        function update(node, name) {
            if (!name && node.parentElement?.tagName === "TEXTAREA") return;
            const current = name ? node.getAttribute(name) : node.data;
            if (!current) return;
            const saved = original.get(node);
            const previous = saved?.[name];
            const source = previous?.output === current ? previous.source : current;
            const output = language === "ar" ? translate(source) : source;
            if (output === current) return;
            const values = saved || {};
            values[name] = { source, output };
            original.set(node, values);
            if (name) node.setAttribute(name, output);
            else {
                const option = node.parentElement;
                if (option.tagName === "OPTION" && !option.hasAttribute("value")) option.value = option.value;
                node.data = output;
            }
        }
        function localize(node) {
            if (node.nodeType === Node.TEXT_NODE) {
                if (node.parentElement && !node.parentElement.closest(ignored)) update(node, "");
                return;
            }
            if (node.nodeType !== Node.ELEMENT_NODE || node.closest(ignored)) return;
            function walk(el) {
                if (el.matches(ignored)) return;
                for (const name of attrs) if (el.hasAttribute(name)) update(el, name);
                for (const child of el.childNodes) {
                    if (child.nodeType === Node.TEXT_NODE) update(child, "");
                    else if (child.nodeType === Node.ELEMENT_NODE) walk(child);
                }
            }
            walk(node);
        }
        const button = document.createElement("button");
        button.type = "button";
        button.className = "teamly-language";
        button.translate = false;
        button.dir = "ltr";
        button.innerHTML = '<svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><circle cx="12" cy="12" r="9.5"/><ellipse cx="12" cy="12" rx="4.3" ry="9.5"/><path d="M3 9h18M3 15h18"/></svg><span></span>';
        function mount() {
            const host = document.querySelector(".provider-sidebar-header,.admin-sidebar-header,.sidebar-top,.nav-container .nav-actions");
            if (host && button.parentNode !== host) {
                if (host.matches(".nav-actions")) host.prepend(button);
                else host.append(button);
            }
            if (!button.isConnected) document.body.append(button);
        }
        const observer = new MutationObserver(changes => {
            if (changes.some(c=>c.type==="childList" && c.addedNodes.length)) mount();
            if (language !== "ar") return;
            for (const c of changes) {
                if (c.type === "childList") c.addedNodes.forEach(localize);
                else if (c.type === "characterData") localize(c.target);
                else if (!c.target.closest(ignored)) update(c.target, c.attributeName);
            }
        });
        async function apply(lang) {
            if (lang === "ar" && !catalog) {
                try {
                    loading ??= fetch("/js/ar.json").then(r=>{ if(!r.ok) throw Error(); return r.json(); });
                    catalog = await loading;
                } catch {
                    loading = null;
                    button.title = "Could not load Arabic. Try again.";
                    return;
                }
            }
            observer.disconnect();
            language = lang;
            html.lang = lang;
            html.dir = lang === "ar" ? "rtl" : "ltr";
            button.lang = lang === "ar" ? "en" : "ar";
            button.lastChild.textContent = lang === "ar" ? "English" : "العربية";
            button.title = lang === "ar" ? "Switch to English" : "التبديل إلى العربية";
            if (catalog) { localize(document.body); if(document.querySelector("title")) localize(document.querySelector("title")); }
            observer.observe(html, {childList:true,subtree:true,attributes:true,attributeFilter:attrs,characterData:true});
        }
        button.addEventListener("click", async () => {
            button.disabled = true;
            await apply(language === "en" ? "ar" : "en");
            try { localStorage.setItem(key, language); } catch {}
            button.disabled = false;
        });
        mount();
        apply("en");
        try { if (localStorage.getItem(key) === "ar") apply("ar"); } catch {}
        window.addEventListener("storage",e=>{if(e.key===key) apply(e.newValue==="ar"?"ar":"en");});
    }
})();
