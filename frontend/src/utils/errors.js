// Arabic messages picked by the API error "code" (and by the keys under "errors"). The API never sends user text.
const messages = {
  VALIDATION_FAILED: "راجع البيانات المكتوبة وحاول تاني.",
  UNAUTHENTICATED: "لازم تسجّل دخول الأول.",
  FORBIDDEN: "حسابك مش مسموح له بالخطوة دي.",
  NOT_FOUND: "مش لاقيين اللي بتدوّر عليه.",
  INVALID_STATE: "الخطوة دي مش متاحة في الحالة الحالية.",
  CONCURRENCY_CONFLICT: "البيانات اتغيّرت في نفس اللحظة. حدّث الصفحة وحاول تاني.",
  RATE_LIMITED: "محاولات كتير. استنى دقيقة وحاول تاني.",
  INTERNAL_ERROR: "حصل خطأ عندنا. حاول تاني بعد شوية.",
  SERVICE_UNAVAILABLE: "الخدمة مش متاحة دلوقتي. حاول تاني بعد شوية.",
  EMAIL_TAKEN: "الإيميل ده مسجّل قبل كده.",
  PHONE_TAKEN: "رقم الموبايل ده مسجّل قبل كده.",
  ADMIN_CODE_INVALID: "كود الأدمن غلط.",
  INVALID_CREDENTIALS: "الإيميل أو كلمة السر غلط.",
  EMAIL_NOT_VERIFIED: "لازم تأكّد الإيميل بالكود الأول.",
  EMAIL_ALREADY_VERIFIED: "الإيميل متأكّد قبل كده. سجّل دخول.",
  ACCOUNT_INACTIVE: "الحساب موقوف. تواصل مع الدعم.",
  OTP_INVALID: "الكود غلط.",
  OTP_EXPIRED: "الكود انتهى. اطلب كود جديد.",
  OTP_TOO_MANY_ATTEMPTS: "محاولات كتير غلط. اطلب كود جديد.",
  OTP_RESEND_TOO_SOON: "استنى شوية قبل ما تطلب كود جديد.",
  REFRESH_TOKEN_INVALID: "الجلسة انتهت. سجّل دخول تاني.",
  CURRENT_PASSWORD_WRONG: "كلمة السر الحالية غلط.",
  CANNOT_CHANGE_OWN_ACCOUNT: "ماينفعش تغيّر حالة حسابك بنفسك.",
  ACCOUNT_NOT_APPROVED: "حسابك لسه مستني موافقة الإدارة.",
  MEAL_HAS_ORDERS: "الأكلة دي عليها طلبات، فماينفعش تتعدّل أو تتسحب.",
  MEAL_NOT_AVAILABLE: "الأكلة دي مابقتش متاحة.",
  OUT_OF_STOCK: "الكمية المطلوبة مش متاحة.",
  MIXED_RESTAURANTS: "كل الأكلات لازم تكون من نفس المطعم.",
  PICKUP_TOO_SOON: "ميعاد استلام الأكلة قرب يخلص، فماينفعش تتطلب.",
  NO_COMMON_PICKUP_WINDOW: "الأكلات دي مالهاش ميعاد استلام مشترك.",
  TOTAL_CHANGED: "السعر اتغيّر. راجع الإجمالي الجديد.",
  PAYMENT_WINDOW_CLOSED: "وقت الدفع للطلب ده خلص. اعمل طلب جديد.",
  ORDER_ALREADY_TAKEN: "مندوب تاني أخد الطلب ده.",
  AREA_NOT_AVAILABLE: "منطقة التوزيع دي مش متاحة. اختار منطقة تانية.",
  AREA_NAME_TAKEN: "فيه منطقة تانية بنفس الاسم العربي أو الإنجليزي.",
  REFUND_REFUSED: "Paymob رفض الاسترجاع تاني. راجع السبب في Paymob وجرّب بعدين.",
  PROVIDER_HAS_DEBT: "عليك مبلغ للمنصة من توصيلة فشلت. سدّده للإدارة الأول عشان تقدر تقبل طلبات.",
  CAPTURE_TOKEN_INVALID: "حصلت مشكلة في تأكيد الصورة. حاول تاني.",
  CAPTURE_TOKEN_EXPIRED: "وقت رفع الصورة خلص. حاول تاني.",
  TOO_MANY_PHOTO_ATTEMPTS: "وصلت لأقصى عدد محاولات لرفع الصورة.",
  FILE_REQUIRED: "اختار صورة الأول.",
  FILE_TYPE_NOT_ALLOWED: "نوع الصورة مش مدعوم. استخدم JPG أو PNG.",
  FILE_TOO_LARGE: "حجم الصورة أكبر من المسموح.",
  IMAGE_INVALID: "الصورة تالفة أو مش صورة. اختار صورة تانية.",
  PROOF_ALREADY_ACCEPTED: "فيه صورة مقبولة للتوصيلة دي قبل كده.",
  REPORT_WINDOW_CLOSED: "وقت البلاغ خلص.",
  REPORT_ALREADY_EXISTS: "فيه بلاغ على الطلب ده قبل كده.",
  AMOUNT_TOO_SMALL: "المبلغ أقل من المسموح.",
  INSUFFICIENT_CREDIT: "الرصيد مش كفاية.",
  REQUIRED: "مطلوب",
  TOO_SHORT: "قصير زيادة عن اللازم",
  TOO_LONG: "طويل زيادة عن اللازم",
  OUT_OF_RANGE: "القيمة برّه الحدود المسموحة",
  INVALID_VALUE: "قيمة مش صحيحة",
  EMAIL_INVALID: "إيميل مش صحيح",
  PHONE_INVALID: "لازم 11 رقم ويبدأ بـ 01",
  PASSWORD_WEAK: "لازم 8 حروف على الأقل وفيها حرف إنجليزي ورقم",
  LANGUAGE_NOT_ALLOWED: "حروف عربي أو إنجليزي وأرقام بس، من غير إيموجي أو رموز زي % و+",
  OTP_FORMAT: "الكود 6 أرقام",
  PRICE_NOT_BELOW_ORIGINAL: "لازم يكون أقل من السعر الأصلي",
  PICKUP_WINDOW_INVALID: "لازم يكون بعد بداية الاستلام وفي خلال 24 ساعة",
  PICKUP_IN_PAST: "الميعاد ده عدّى",
  DUPLICATE_ITEM: "أكلة متكررة",
  WEIGHTS_MUST_SUM_TO_ONE: "مجموع الأوزان التلاتة لازم يساوي 1"
};

const fields = {
  name: "الاسم", email: "الإيميل", password: "كلمة السر", phone: "رقم الموبايل", code: "الكود",
  nameAr: "الاسم العربي", nameEn: "الاسم الإنجليزي", restaurantName: "اسم المطعم", address: "العنوان", latitude: "خط العرض", longitude: "خط الطول",
  description: "الوصف", originalPrice: "السعر الأصلي", discountedPrice: "السعر المخفّض",
  currentPassword: "كلمة السر الحالية", newPassword: "كلمة السر الجديدة", walletNumber: "رقم المحفظة", issuer: "نوع المحفظة",
  reason: "السبب", adminNote: "الملاحظة", amount: "المبلغ", vehicleType: "وسيلة التوصيل",
  quantity: "الكمية", pickupFrom: "بداية الاستلام", pickupUntil: "نهاية الاستلام", search: "البحث"
};

export const NETWORK_ERROR = "مش قادرين نوصل للسيرفر. اتأكد من الإنترنت وحاول تاني.";

export function errorMessage(data, status) {
  const details = Object.entries(data?.errors || {}).map(([key, codes]) => {
    const text = messages[[].concat(codes)[0]] || messages.INVALID_VALUE;
    return fields[key] ? `${fields[key]}: ${text}` : text;
  });
  if (details.length) return details.join(" · ");
  if (messages[data?.code]) return messages[data.code];
  if (status === 413) return messages.FILE_TOO_LARGE;
  return status >= 500 ? messages.INTERNAL_ERROR : `حصل خطأ (${status}). حاول تاني.`;
}

export const messageFor = code => messages[code];
