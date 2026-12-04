const naira = new Intl.NumberFormat("en-NG", { style: "currency", currency: "NGN" });
const dateTime = new Intl.DateTimeFormat("en-NG", {
  dateStyle: "medium",
  timeStyle: "short",
  timeZone: "Africa/Lagos",
});

export const formatNaira = (amount: number) => naira.format(amount);

/** API timestamps are UTC; customers see Lagos time. */
export const formatDateTime = (iso: string) => dateTime.format(new Date(iso));

export const cn = (...classes: (string | false | null | undefined)[]) => classes.filter(Boolean).join(" ");
