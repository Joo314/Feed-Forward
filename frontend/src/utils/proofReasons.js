// BR-14: why the photo check asked for another handover photo.
const reasons = {
  NO_PACKAGE: "علبة الأكل مش باينة",
  NOT_OURS: "العلبة لازم يكون عليها لوجو Feed Forward",
  NOT_HELD: "لازم العلبة تبان وهي في إيد المستلم",
  DOUBTFUL_BRAND: "لوجو Feed Forward مش واضح",
  NO_HAND: "إيد المستلم مش باينة",
  FACE: "في وش باين في الصورة، صوّر من غير وشوش",
  POSSIBLE_FACE: "ممكن يكون في وش باين في الصورة، صوّر من غير وشوش",
  DUPLICATE: "الصورة دي اتبعتت قبل كده",
  LOW_QUALITY: "الصورة مش واضحة، صوّر في نور كويس"
};

export function proofReasonsText(codes = [], attemptsLeft) {
  const why = codes.map(code => reasons[code]).filter(Boolean).join(" · ");
  const left = attemptsLeft === 1 ? "فاضلك محاولة واحدة." : `فاضلك ${attemptsLeft} محاولات.`;
  return `محتاجين صورة تانية${why ? `: ${why}` : ""}. ${left}`;
}
