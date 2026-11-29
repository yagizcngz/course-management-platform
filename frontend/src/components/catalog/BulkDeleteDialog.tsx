import { Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { Modal, ModalTitle } from "@/components/Modal";

/** Confirms deleting the selected courses; cannot be closed while the deletes run. */
export function BulkDeleteDialog({
  count,
  busy,
  onConfirm,
  onClose,
}: {
  count: number;
  busy: boolean;
  onConfirm: () => void;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  return (
    <Modal onClose={() => !busy && onClose()} className="p-6">
      <div className="flex items-start gap-4">
        <div className="size-10 rounded-full bg-destructive/10 grid place-items-center shrink-0">
          <Trash2 className="size-5 text-destructive" />
        </div>
        <div className="flex-1">
          <ModalTitle className="font-bold text-lg tracking-tight">
            {t("courses.deleteConfirmTitle")}
          </ModalTitle>
          <p className="text-sm text-muted-foreground mt-1">
            {t("courses.deleteConfirmText1")} <strong>{count}</strong>{" "}
            {t("courses.deleteConfirmText2")}
          </p>
          <p className="text-sm text-muted-foreground mt-3">{t("courses.deleteConfirmWarning")}</p>
        </div>
      </div>
      <div className="flex justify-end gap-2 mt-6">
        <button
          type="button"
          onClick={onConfirm}
          disabled={busy}
          className="px-4 py-2 bg-destructive text-white rounded-md text-sm font-medium hover:bg-destructive/90 transition-colors disabled:opacity-60"
        >
          {busy ? t("courses.deleting") : t("courses.yes")}
        </button>
        <button
          type="button"
          onClick={onClose}
          disabled={busy}
          className="px-4 py-2 text-sm font-medium border border-input bg-background hover:bg-accent hover:text-accent-foreground rounded-md transition-colors"
        >
          {t("courses.no")}
        </button>
      </div>
    </Modal>
  );
}
