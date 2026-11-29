import { useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { LoadFailed } from "@/components/LoadFailed";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { useBranchRequests } from "@/hooks/queries";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate } from "@/lib/utils";
import { DecisionButtons, Note } from "./shared";
import { announce } from "./actions";

const splitBranches = (b: string | null) =>
  (b ?? "")
    .split(",")
    .map((x) => x.trim())
    .filter(Boolean);

const statusVariant = {
  Pending: "secondary",
  Approved: "default",
  Rejected: "destructive",
  Cancelled: "secondary",
} as const;

/**
 * Teachers' branch changes: approving writes the requested branches, rejecting keeps the current ones.
 * Pending requests first, then the latest decisions.
 */
export function BranchChangeRequests() {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const { data: items, isError } = useBranchRequests();
  const [busy, setBusy] = useState<number | null>(null);
  const category = (b: string) => dynamicLabel("categories", b);

  const decide = async (id: number, action: "approve" | "reject") => {
    setBusy(id);
    try {
      const res = await fetch(`${API_BASE}/api/teachers/branch-requests/${id}/${action}`, {
        method: "POST",
        headers: authHeaders(),
      });
      if (!res.ok) throw new Error(await readError(res, t("requests.serverError")));
      toast.success(
        t(action === "approve" ? "requests.branchApproved" : "requests.branchRejected"),
      );
      queryClient.invalidateQueries({ queryKey: ["/api/teachers/branch-requests"] });
      queryClient.invalidateQueries({ queryKey: ["/api/dashboard/pending-requests"] });
      announce();
    } catch (e) {
      toast.error((e as Error).message || t("requests.serverError"));
    } finally {
      setBusy(null);
    }
  };

  if (isError) return <LoadFailed />;
  if (!items) return <Note>{t("requests.loading")}</Note>;
  if (items.length === 0) return <Note>{t("requests.noBranchChanges")}</Note>;

  return (
    <div className="grid gap-4">
      {items.map((r) => {
        const current = splitBranches(r.currentBranch);
        const requested = splitBranches(r.requestedBranch);
        const added = requested.filter((b) => !current.includes(b));
        const removed = current.filter((b) => !requested.includes(b));
        return (
          <Card key={r.id}>
            <CardContent className="flex flex-col gap-4 p-6 sm:flex-row sm:items-start sm:justify-between">
              <div className="min-w-0 space-y-2">
                <div className="text-lg font-semibold">{r.teacherName}</div>
                <div className="text-sm">
                  <span className="text-muted-foreground">{t("requests.branchCurrent")}: </span>
                  {current.length ? current.map(category).join(", ") : "—"}
                </div>
                <div className="text-sm">
                  <span className="text-muted-foreground">{t("requests.branchRequested")}: </span>
                  <span className="font-medium">{requested.map(category).join(", ")}</span>
                </div>
                <ul className="flex flex-wrap gap-1.5" aria-label={t("requests.branchDiff")}>
                  {added.map((b) => (
                    <li
                      key={`+${b}`}
                      className="rounded-full border border-success/40 bg-success/10 px-2.5 py-0.5 text-xs"
                    >
                      + {category(b)}
                    </li>
                  ))}
                  {removed.map((b) => (
                    <li
                      key={`-${b}`}
                      className="rounded-full border border-destructive/40 bg-destructive/10 px-2.5 py-0.5 text-xs line-through"
                    >
                      {category(b)}
                    </li>
                  ))}
                </ul>
                <div className="text-xs text-muted-foreground">
                  {t("requests.dateLabel")} {formatDate(r.createdAt, i18n.language)}
                  {r.reviewedAt &&
                    ` · ${t("requests.reviewedOn", { date: formatDate(r.reviewedAt, i18n.language) })}`}
                </div>
              </div>
              {r.status === "Pending" ? (
                <DecisionButtons
                  busy={busy === r.id}
                  onApprove={() => decide(r.id, "approve")}
                  onReject={() => decide(r.id, "reject")}
                />
              ) : (
                <Badge variant={statusVariant[r.status]}>
                  {t(`requests.branchStatus.${r.status}`)}
                </Badge>
              )}
            </CardContent>
          </Card>
        );
      })}
    </div>
  );
}
