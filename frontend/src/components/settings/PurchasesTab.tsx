import { Link } from "@tanstack/react-router";
import { ArrowRight, Receipt } from "lucide-react";
import { useTranslation } from "react-i18next";
import { useMyWallet } from "@/hooks/queries";
import { refundNote } from "@/lib/courses";
import { formatDate, formatTry, pillButton } from "@/lib/utils";
import { LoadFailed } from "@/components/LoadFailed";
import { Panel } from "./ui";

/** Balance and purchases with their refund deadlines (participants only). */
export function PurchasesTab() {
  const { t, i18n } = useTranslation();
  const { data: wallet, isError } = useMyWallet();
  return (
    <Panel no="01" title={t("settings.purchases.title")} icon={<Receipt />}>
      <p className="text-sm text-muted-foreground">
        {t("settings.purchases.policy", { days: wallet?.refundWindowDays ?? 7 })}
      </p>
      <p className="text-sm">
        {t("wallet.balance")}:{" "}
        <span className="font-semibold tabular-nums">
          {wallet ? formatTry(wallet.balance) : "—"}
        </span>
      </p>
      {isError ? (
        <LoadFailed />
      ) : wallet && wallet.purchases.length === 0 ? (
        <p className="text-sm text-muted-foreground">{t("settings.purchases.none")}</p>
      ) : (
        <ul className="divide-y rounded-lg border border-border">
          {wallet?.purchases.map((p) => {
            const note = refundNote(p, wallet.refundWindowDays, (d) =>
              formatDate(d, i18n.language),
            );
            return (
              <li key={p.courseId} className="px-4 py-3 text-sm">
                <p className="font-medium">{p.title}</p>
                <p className="text-xs text-muted-foreground">{t(note.key, note.values)}</p>
              </li>
            );
          })}
        </ul>
      )}
      <Link to="/cuzdan" className={pillButton.primary}>
        {t("settings.purchases.openWallet")}
        <ArrowRight className="size-4" />
      </Link>
    </Panel>
  );
}
