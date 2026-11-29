import { useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { LoadFailed } from "@/components/LoadFailed";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { useTeachingRequests } from "@/hooks/queries";
import { API_BASE } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate } from "@/lib/utils";
import { DecisionButtons, Note, SelectBox } from "./shared";
import { announce } from "./actions";

const STATUSES = ["Pending", "Accepted", "Rejected"] as const;

/** Teachers asking to teach a course, by state, newest first; edit mode selects them for deletion. */
export function TeachingRequestsTab({
  editMode,
  selected,
  onToggle,
}: {
  editMode: boolean;
  selected: number[];
  onToggle: (id: number) => void;
}) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const { data, isError } = useTeachingRequests();
  const [busyId, setBusyId] = useState<number | null>(null);

  const decide = async (id: number, action: "approve" | "reject") => {
    setBusyId(id);
    try {
      const res = await fetch(`${API_BASE}/api/teachingrequests/${id}/${action}`, {
        method: "POST",
        headers: authHeaders(),
      });
      if (!res.ok) throw new Error(await readError(res, t("requests.serverError")));
      toast.success(t(action === "approve" ? "requests.approvedToast" : "requests.rejectedToast"));
      queryClient.invalidateQueries({ queryKey: ["/api/teachingrequests"] });
      queryClient.invalidateQueries({ queryKey: ["/api/dashboard/pending-requests"] });
      announce();
    } catch (e) {
      toast.error((e as Error).message || t("requests.serverError"));
    } finally {
      setBusyId(null);
    }
  };

  if (isError) return <LoadFailed />;
  if (!data) return <Note>{t("requests.loading")}</Note>;
  if (data.length === 0) return <Note>{t("requests.noTeaching")}</Note>;

  const sorted = [...data].sort(
    (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime(),
  );
  return (
    <Tabs defaultValue="pending" className="w-full">
      <TabsList className="mb-6 grid w-full grid-cols-3">
        <TabsTrigger value="pending">{t("requests.pendingTab")}</TabsTrigger>
        <TabsTrigger value="accepted">{t("requests.acceptedTab")}</TabsTrigger>
        <TabsTrigger value="rejected">{t("requests.rejectedTab")}</TabsTrigger>
      </TabsList>
      {STATUSES.map((status) => {
        const rows = sorted.filter((r) => r.status === status);
        return (
          <TabsContent key={status} value={status.toLowerCase()}>
            <div className="grid gap-4">
              {rows.length === 0 ? (
                <Note>{t("requests.emptyTab")}</Note>
              ) : (
                rows.map((r) => (
                  <Card
                    key={r.id}
                    className={`transition-colors ${selected.includes(r.id) ? "border-destructive bg-destructive/10" : ""}`}
                  >
                    <CardContent className="p-6 flex items-center justify-between">
                      <div className="flex min-w-0 flex-1 items-center gap-4">
                        {editMode && (
                          <SelectBox
                            name={r.teacherName}
                            checked={selected.includes(r.id)}
                            onChange={() => onToggle(r.id)}
                          />
                        )}
                        <div className="min-w-0">
                          <div className="font-semibold text-lg">{r.teacherName}</div>
                          <div className="text-sm text-muted-foreground">
                            {t("requests.courseLabel")}{" "}
                            <span className="font-medium text-foreground">
                              {dynamicLabel("courses", (r.courseTitle || "").trim(), r.courseTitle)}
                            </span>
                          </div>
                          <div className="text-xs text-muted-foreground mt-1">
                            {t("requests.dateLabel")} {formatDate(r.createdAt, i18n.language)}
                          </div>
                        </div>
                      </div>
                      {r.status === "Pending" ? (
                        <DecisionButtons
                          busy={busyId === r.id}
                          onApprove={() => decide(r.id, "approve")}
                          onReject={() => decide(r.id, "reject")}
                        />
                      ) : (
                        <Badge variant={r.status === "Accepted" ? "default" : "destructive"}>
                          {r.status === "Accepted"
                            ? t("requests.accepted")
                            : t("requests.rejected")}
                        </Badge>
                      )}
                    </CardContent>
                  </Card>
                ))
              )}
            </div>
          </TabsContent>
        );
      })}
    </Tabs>
  );
}
