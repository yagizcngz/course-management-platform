import { useTranslation } from "react-i18next";
import { Card, CardContent } from "@/components/ui/card";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import type { TeachingRequest } from "@/lib/api";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate } from "@/lib/utils";

const statusKey = { Pending: "pending", Accepted: "accepted", Rejected: "rejected" } as const;

/** A teacher's own request to teach a course: its state, and a confirmed withdraw while it waits. */
export function TeachingRequestCard({
  request: r,
  onCancel,
}: {
  request: TeachingRequest;
  onCancel: () => void;
}) {
  const { t, i18n } = useTranslation();
  return (
    <Card className="h-full">
      <CardContent className="p-4 flex h-full flex-col gap-3">
        <div>
          <h3 className="font-bold line-clamp-2">
            {dynamicLabel("courses", (r.courseTitle || "").trim(), r.courseTitle)}
          </h3>
          <p className="text-xs text-muted-foreground mt-1">
            {formatDate(r.createdAt, i18n.language)}
          </p>
        </div>
        <div className="mt-auto pt-2 flex items-center justify-between">
          <Badge
            variant={
              r.status === "Pending"
                ? "outline"
                : r.status === "Accepted"
                  ? "default"
                  : "destructive"
            }
            className={
              r.status === "Accepted"
                ? "bg-success hover:bg-success text-white border-transparent"
                : ""
            }
          >
            {t(`requests.${statusKey[r.status] ?? "rejected"}`)}
          </Badge>
          {r.status === "Pending" && (
            <ConfirmDialog
              title={t("requests.cancelConfirmTitle")}
              description={t("requests.cancelConfirmBody")}
              confirmLabel={t("requests.cancel")}
              onConfirm={onCancel}
            >
              <Button
                variant="outline"
                size="sm"
                className="text-xs h-7 px-2 border-destructive text-destructive hover:bg-destructive hover:text-white transition-colors"
              >
                {t("requests.cancel")}
              </Button>
            </ConfirmDialog>
          )}
        </div>
      </CardContent>
    </Card>
  );
}
