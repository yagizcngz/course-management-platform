import { useState } from "react";
import { createFileRoute } from "@tanstack/react-router";
import { useQueryClient } from "@tanstack/react-query";
import { Trash2 } from "lucide-react";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { LoadFailed } from "@/components/LoadFailed";
import { PageHeader } from "@/components/PageHeader";
import { BranchChangeRequests } from "@/components/requests/BranchChangeRequests";
import { InstructorApplications } from "@/components/requests/InstructorApplications";
import { SupportRequestsTab } from "@/components/requests/SupportRequestsTab";
import { TeachingRequestsTab } from "@/components/requests/TeachingRequestsTab";
import { PendingBadge } from "@/components/requests/shared";
import { announce, toggle } from "@/components/requests/actions";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { usePendingCounts } from "@/hooks/queries";
import { adminOnly } from "@/hooks/useAdminGuard";
import { API_BASE } from "@/lib/api";
import { authHeaders } from "@/lib/auth";
import { deleteEach, pillButton } from "@/lib/utils";

export const Route = createFileRoute("/_authenticated/istekler")({
  component: adminOnly(RequestsPage),
});

const KINDS = ["teaching", "applications", "branches", "support"] as const;

const remove = (base: string) => (id: number) =>
  fetch(`${API_BASE}${base}/${id}`, { method: "DELETE", headers: authHeaders() });

function RequestsPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  const pending = usePendingCounts();
  const [tab, setTab] = useState<string>();
  const [editMode, setEditMode] = useState(false);
  const [teachingIds, setTeachingIds] = useState<number[]>([]);
  const [supportIds, setSupportIds] = useState<number[]>([]);
  const totalSelected = teachingIds.length + supportIds.length;

  // open on the first tab with something to decide, until the admin picks one
  const firstPending = KINDS.find((k) => (pending.data?.[k] ?? 0) > 0);

  const toggleEditMode = () => {
    setEditMode(!editMode);
    setTeachingIds([]);
    setSupportIds([]);
  };

  const deleteSelected = async () => {
    const teaching = await deleteEach(teachingIds, remove("/api/teachingrequests"));
    const support = await deleteEach(supportIds, remove("/api/supportrequests"));
    if (teaching.failed + support.failed > 0) toast.error(t("requests.serverError"));
    else {
      toast.success(t("requests.deleted"));
      setEditMode(false);
    }
    setTeachingIds((prev) => prev.filter((id) => !teaching.deleted.includes(id)));
    setSupportIds((prev) => prev.filter((id) => !support.deleted.includes(id)));
    for (const key of [
      "/api/teachingrequests",
      "/api/supportrequests",
      "/api/dashboard/pending-requests",
    ])
      queryClient.invalidateQueries({ queryKey: [key] });
    announce();
  };

  const labels = {
    teaching: t("requests.teachingRequests"),
    applications: t("requests.applications"),
    branches: t("requests.branchChanges"),
    support: t("requests.supportRequests"),
  };

  return (
    <>
      <PageHeader
        crumb={t("sidebar.pendingRequests")}
        action={
          <div className="flex gap-2">
            {editMode && totalSelected > 0 && (
              <ConfirmDialog
                title={t("requests.deleteConfirmTitle", { count: totalSelected })}
                description={t("requests.deleteConfirmBody")}
                confirmLabel={t("requests.deleteSelected", { count: totalSelected })}
                onConfirm={deleteSelected}
              >
                <button type="button" className={pillButton.danger}>
                  <Trash2 className="size-4" />
                  {t("requests.deleteSelected", { count: totalSelected })}
                </button>
              </ConfirmDialog>
            )}
            <button
              type="button"
              aria-pressed={editMode}
              onClick={toggleEditMode}
              className={pillButton.outline}
            >
              {editMode ? t("requests.cancelEdit") : t("requests.editRequests")}
            </button>
          </div>
        }
      />

      <div className="p-4 md:p-8 animate-reveal max-w-5xl mx-auto w-full">
        {pending.isError && (
          <div className="mb-4">
            <LoadFailed message={t("requests.countsFailed")} />
          </div>
        )}
        <Tabs value={tab ?? firstPending ?? "teaching"} onValueChange={setTab} className="w-full">
          <TabsList className="grid h-auto w-full grid-cols-2 mb-8 sm:grid-cols-4">
            {KINDS.map((k) => (
              <TabsTrigger key={k} value={k} className="gap-2">
                {labels[k]}
                <PendingBadge count={pending.data?.[k]} />
              </TabsTrigger>
            ))}
          </TabsList>

          <TabsContent value="teaching">
            <TeachingRequestsTab
              editMode={editMode}
              selected={teachingIds}
              onToggle={(id) => setTeachingIds((ids) => toggle(ids, id))}
            />
          </TabsContent>
          <TabsContent value="applications">
            <InstructorApplications />
          </TabsContent>
          <TabsContent value="branches">
            <BranchChangeRequests />
          </TabsContent>
          <TabsContent value="support">
            <SupportRequestsTab
              editMode={editMode}
              selected={supportIds}
              onToggle={(id) => setSupportIds((ids) => toggle(ids, id))}
              onClearSelection={() => setSupportIds([])}
            />
          </TabsContent>
        </Tabs>
      </div>
    </>
  );
}
