using FeedForward.DAL.Enums;

namespace FeedForward.BLL.Helpers;

// Short Arabic title + message per notification type (FR-20.1). The type is also returned, so the UI can translate.
public static class NotificationTexts
{
    public static (string Title, string Message) For(NotificationType type, int? orderId) => type switch
    {
        NotificationType.OrderPaid => ("تم الدفع", $"تم دفع الطلب رقم {orderId}."),
        NotificationType.OrderReady => ("طلب جاهز للتوصيل", $"الطلب رقم {orderId} جاهز للاستلام من المطعم."),
        NotificationType.OrderAssigned => ("تم تعيين مندوب", $"مندوب قبل توصيل الطلب رقم {orderId}."),
        NotificationType.OrderPickedUp => ("تم الاستلام", $"المندوب استلم الطلب رقم {orderId} من المطعم."),
        NotificationType.OrderDelivered => ("تم التوصيل", $"الطلب رقم {orderId} اتسلّم لمستحق."),
        NotificationType.OrderReassigned => ("بندوّر على مندوب تاني", $"الطلب رقم {orderId} اتعرض على مندوبين تانيين."),
        NotificationType.OrderFailed => ("الطلب ماكملش", $"الطلب رقم {orderId} ماوصلش، وهنرجّع لك فلوسك."),
        NotificationType.OrderRefunded => ("تم الاسترجاع", $"فلوس الطلب رقم {orderId} رجعت كاملة."),
        NotificationType.OrderMoneyKept => ("تبرعك هيكمّل", $"الطلب رقم {orderId} ماوصلش. زي ما اخترت، فلوسه راحت للمنصة عشان تستخدمها في تبرع تاني."),
        NotificationType.DonationThanks => ("شكرًا لتبرعك", "تبرعك وصل، شكرًا ليك."),
        NotificationType.PhotoNeedsReview => ("صورة محتاجة مراجعة", $"صورة تسليم الطلب رقم {orderId} محتاجة مراجعة."),
        NotificationType.AccountApproved => ("تمت الموافقة على حسابك", "تقدر تبدأ تشتغل دلوقتي."),
        NotificationType.AccountRejected => ("حسابك اترفض", "راجع ملاحظة الإدارة أو كلّمنا."),
        NotificationType.ReportDecided => ("تم الرد على بلاغك", $"الإدارة ردت على بلاغ الطلب رقم {orderId}."),
        NotificationType.PayoutSent => ("وصلك تحويل", $"اتحوّلت فلوس الطلب رقم {orderId} على محفظتك."),
        NotificationType.PayoutFailed => ("تحويل محتاج مراجعة", $"تحويل فلوس الطلب رقم {orderId} فشل. راجعه من صفحة التحويلات."),
        NotificationType.RefundFailed => ("استرجاع محتاج مراجعة", $"Paymob رفض استرجاع فلوس الطلب رقم {orderId} 5 مرات. راجع السبب وأعد المحاولة من صفحة الطلبات."),
        NotificationType.ReportReceived => ("بلاغ جديد", $"متبرع بعت بلاغ عن الطلب رقم {orderId}. راجعه من صفحة البلاغات."),
        _ => ("Feed Forward", "عندك إشعار جديد.")
    };
}
