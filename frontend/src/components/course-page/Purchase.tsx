import { useState } from "react";
import { Link } from "@tanstack/react-router";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import {
  AlertDialog,
  AlertDialogAction,
  AlertDialogCancel,
  AlertDialogContent,
  AlertDialogDescription,
  AlertDialogFooter,
  AlertDialogHeader,
  AlertDialogTitle,
} from "@/components/ui/alert-dialog";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { API_BASE, type CourseLessons } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { refundNote, type ActivePurchase } from "@/lib/courses";
import { formatDate, formatTry } from "@/lib/utils";

/** POSTs a wallet or enrollment action; the API's message on failure. */
async function post(path: string, fallback: string) {
  const res = await fetch(`${API_BASE}${path}`, { method: "POST", headers: authHeaders() });
  if (!res.ok) throw new Error(await readError(res, fallback));
  window.dispatchEvent(new Event("wallet-changed"));
}

/** A yes/no step before money moves. */
function ConfirmMoney({
  open,
  onOpenChange,
  title,
  body,
  action,
  busy,
  onConfirm,
}: {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  body: string;
  action: string;
  busy: boolean;
  onConfirm: () => void;
}) {
  const { t } = useTranslation();
  return (
    <AlertDialog open={open} onOpenChange={onOpenChange}>
      <AlertDialogContent>
        <AlertDialogHeader>
          <AlertDialogTitle>{title}</AlertDialogTitle>
          <AlertDialogDescription>{body}</AlertDialogDescription>
        </AlertDialogHeader>
        <AlertDialogFooter>
          <AlertDialogCancel disabled={busy}>{t("common.cancel")}</AlertDialogCancel>
          <AlertDialogAction
            disabled={busy}
            onClick={(e) => {
              e.preventDefault();
              onConfirm();
            }}
          >
            {action}
          </AlertDialogAction>
        </AlertDialogFooter>
      </AlertDialogContent>
    </AlertDialog>
  );
}

/**
 * For a viewer without access: the price and the way in. A free or owned course joins at once; a paid
 * one asks first, and a balance below the price points to the wallet.
 */
export function PurchaseCard({
  course,
  owned,
  balance,
  onDone,
}: {
  course: CourseLessons["course"];
  owned: boolean;
  /** Null while the wallet is unknown (the API still refuses a short balance). */
  balance: number | null;
  onDone: () => void;
}) {
  const { t } = useTranslation();
  const [busy, setBusy] = useState(false);
  const [confirmOpen, setConfirmOpen] = useState(false);
  const needsPurchase = course.price > 0 && !owned;
  const insufficient = needsPurchase && balance !== null && balance < course.price;

  const enroll = async () => {
    setBusy(true);
    try {
      await post(
        needsPurchase ? `/api/wallet/purchase/${course.id}` : `/api/enrollments/join/${course.id}`,
        t("lessons.enrollFailed"),
      );
      toast.success(
        needsPurchase ? t("lessons.purchaseSuccess") : t("dashboard.alerts.joinSuccess"),
      );
      setConfirmOpen(false);
      onDone();
    } catch (e) {
      toast.error((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Card>
      <CardContent className="p-6 flex flex-wrap items-center justify-between gap-4">
        <div>
          <p className="text-2xl font-bold tabular-nums">
            {course.price > 0 ? formatTry(course.price) : t("courses.free")}
          </p>
          {needsPurchase && balance !== null && (
            <p className="text-xs text-muted-foreground mt-1">
              {t("lessons.yourBalance", { balance: formatTry(balance) })}
            </p>
          )}
        </div>
        {insufficient ? (
          <Button asChild>
            <Link to="/cuzdan">{t("lessons.topUpFirst")}</Link>
          </Button>
        ) : (
          <Button disabled={busy} onClick={() => (needsPurchase ? setConfirmOpen(true) : enroll())}>
            {needsPurchase
              ? t("lessons.buyFor", { price: formatTry(course.price) })
              : owned
                ? t("courseModal.rejoinFree")
                : t("courseModal.joinCourse")}
          </Button>
        )}
      </CardContent>
      <ConfirmMoney
        open={confirmOpen}
        onOpenChange={setConfirmOpen}
        title={t("lessons.confirmTitle")}
        body={t("lessons.confirmBody", { course: course.title, price: formatTry(course.price) })}
        action={t("lessons.confirmBuy")}
        busy={busy}
        onConfirm={enroll}
      />
    </Card>
  );
}

/** The purchase's refund deadline, and the refund itself while it is open. */
export function RefundNote({
  course,
  purchase,
  refundDays,
  onDone,
}: {
  course: CourseLessons["course"];
  purchase: ActivePurchase;
  refundDays: number;
  onDone: () => void;
}) {
  const { t, i18n } = useTranslation();
  const [busy, setBusy] = useState(false);
  const [open, setOpen] = useState(false);
  const note = refundNote(purchase, refundDays, (d) => formatDate(d, i18n.language));

  const refund = async () => {
    setBusy(true);
    try {
      await post(`/api/wallet/refund/${course.id}`, t("lessons.refundFailed"));
      toast.success(t("lessons.refundSuccess"));
      setOpen(false);
      onDone();
    } catch (e) {
      toast.error((e as Error).message);
    } finally {
      setBusy(false);
    }
  };

  return (
    <p className="text-xs text-muted-foreground">
      {t(note.key, note.values)}{" "}
      {purchase.refundable && (
        <button
          type="button"
          onClick={() => setOpen(true)}
          className="underline underline-offset-4 hover:text-foreground"
        >
          {t("lessons.refund")}
        </button>
      )}
      <ConfirmMoney
        open={open}
        onOpenChange={setOpen}
        title={t("lessons.refund")}
        body={t("lessons.refundBody", { course: course.title, price: formatTry(course.price) })}
        action={t("lessons.refund")}
        busy={busy}
        onConfirm={refund}
      />
    </p>
  );
}
