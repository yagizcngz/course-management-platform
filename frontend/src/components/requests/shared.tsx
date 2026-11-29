import { Check, X } from "lucide-react";
import { useTranslation } from "react-i18next";
import { decisionButton } from "@/lib/utils";

/** Centred placeholder text for a loading or empty list. */
export const Note = ({ children }: { children: React.ReactNode }) => (
  <div className="p-8 text-center text-muted-foreground">{children}</div>
);

/** A tab's pending count; nothing while loading or when none wait. */
export function PendingBadge({ count }: { count?: number }) {
  const { t } = useTranslation();
  if (!count) return null;
  return (
    <span className="rounded-full bg-gold px-1.5 font-mono text-2xs leading-4 text-night tabular-nums">
      {count}
      <span className="sr-only"> {t("requests.pendingCount", { count })}</span>
    </span>
  );
}

/** Approve and reject for one pending request; both lock while its decision is on the way. */
export function DecisionButtons({
  busy,
  onApprove,
  onReject,
}: {
  busy: boolean;
  onApprove: () => void;
  onReject: () => void;
}) {
  const { t } = useTranslation();
  return (
    <div className="flex shrink-0 items-center gap-2" aria-busy={busy}>
      <button type="button" disabled={busy} onClick={onApprove} className={decisionButton.approve}>
        <Check className="size-4" aria-hidden="true" />
        {t("requests.approve")}
      </button>
      <button type="button" disabled={busy} onClick={onReject} className={decisionButton.reject}>
        <X className="size-4" aria-hidden="true" />
        {t("requests.reject")}
      </button>
    </div>
  );
}

/** The edit-mode checkbox of one request, named after whose request it is. */
export function SelectBox({
  name,
  checked,
  onChange,
}: {
  name: string;
  checked: boolean;
  onChange: () => void;
}) {
  const { t } = useTranslation();
  return (
    <input
      type="checkbox"
      aria-label={t("common.selectRow", { name })}
      className="size-4 rounded border-border text-foreground focus:ring-foreground cursor-pointer shrink-0"
      checked={checked}
      onChange={onChange}
    />
  );
}
