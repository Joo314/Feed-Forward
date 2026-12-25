// The money rules a donor agrees to at sign-up. Keep them the same as the checkout and the API (PaymentService, PricingCalculator).
const TEXT = {
  en: {
    title: "Where your donation goes",
    points: [
      "Not all of your money goes to meals. Part of it pays for delivery and part is the payment gateway's fee. Both come out of the amount you give, not on top of it. The platform takes nothing for itself.",
      "The delivery part depends on the distance between the restaurant and the area you choose. You see every part before you pay.",
      "If you choose to track a donation, you are notified at every step, and you are refunded if the meals do not arrive.",
      "If you choose not to track it and the meals do not arrive, your money is not refunded. It is kept for another donation, not as income for the platform."
    ]
  },
  ar: {
    title: "تبرعك بيروح فين",
    points: [
      "مش كل فلوسك بتروح للأكل. جزء منها للتوصيل، وجزء رسوم الدفع الإلكتروني. الاتنين بيتحسبوا من المبلغ اللي بتتبرع بيه، مش زيادة عليه. والمنصة مابتاخدش أي حاجة لنفسها.",
      "جزء التوصيل بيتحدد حسب المسافة بين المطعم والمنطقة اللي بتختارها، وبتشوف كل جزء قبل ما تدفع.",
      "لو اخترت تتتبع تبرعك، هيجيلك إشعار في كل خطوة، وفلوسك هترجعلك لو الأكل ماوصلش.",
      "لو اخترت ماتتتبعوش والأكل ماوصلش، الفلوس مش هترجعلك. هتتحفظ لتبرع تاني، ومش مكسب للمنصة."
    ]
  }
};

export default function MoneyTerms({ lang = "en" }) {
  const { title, points } = TEXT[lang];
  return <div className="money-terms" lang={lang} dir={lang === "ar" ? "rtl" : "ltr"}><b>{title}</b><ul>{points.map(p => <li key={p}>{p}</li>)}</ul></div>;
}
