import { useState } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { LoadFailed } from "@/components/LoadFailed";
import { Pager } from "@/components/Pager";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { PAGE_SIZE, usePagedList } from "@/hooks/queries";
import { useDebounced } from "@/hooks/useDebounced";
import { API_BASE, type TeacherApplication } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { dynamicLabel } from "@/lib/dynamicText";
import { formatDate } from "@/lib/utils";
import { DecisionButtons, Note } from "./shared";
import { announce } from "./actions";

/** Instructor applications sent from the sign-up form, paged and searched on the server. */
export function InstructorApplications() {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const [busy, setBusy] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const q = useDebounced(search.trim());
  const [page, setPage] = useState(1);
  const list = usePagedList<TeacherApplication>("/api/TeacherApplications", page, { q });

  const decide = async (id: number, action: "approve" | "reject") => {
    setBusy(id);
    const res = await fetch(`${API_BASE}/api/TeacherApplications/${id}/${action}`, {
      method: "POST",
      headers: authHeaders(),
    }).catch(() => null);
    setBusy(null);
    if (res?.ok) {
      toast.success(
        t(action === "approve" ? "requests.applicationApproved" : "requests.applicationRejected"),
      );
      queryClient.invalidateQueries({ queryKey: ["/api/TeacherApplications"] });
      queryClient.invalidateQueries({ queryKey: ["/api/dashboard/pending-requests"] });
      announce();
    } else
      toast.error(
        res ? await readError(res, t("requests.serverError")) : t("requests.serverError"),
      );
  };

  const searchBox = (
    <Input
      type="search"
      aria-label={t("requests.searchApplications")}
      placeholder={t("requests.searchApplications")}
      value={search}
      onChange={(e) => {
        setSearch(e.target.value);
        setPage(1);
      }}
      className="mb-4 max-w-md"
    />
  );
  if (list.isError) return <LoadFailed />;
  const items = list.data?.items;
  if (!items) return <Note>{t("requests.loading")}</Note>;
  if (items.length === 0)
    return (
      <>
        {(q || search) && searchBox}
        <Note>{q ? t("requests.emptyTab") : t("requests.noApplications")}</Note>
      </>
    );

  return (
    <div className="grid gap-4">
      {searchBox}
      {items.map((a) => (
        <Card key={a.id}>
          <CardContent className="flex flex-col gap-4 p-6 sm:flex-row sm:items-start sm:justify-between">
            <div className="min-w-0">
              <div className="text-lg font-semibold">{a.fullName}</div>
              <div className="text-sm text-muted-foreground break-all">
                @{a.username} · {a.email}
              </div>
              <div className="mt-2 text-sm">
                {t("register.branch")}:{" "}
                <span className="font-medium">{dynamicLabel("categories", a.branch)}</span>
              </div>
              <p className="mt-2 whitespace-pre-line text-sm leading-relaxed text-muted-foreground">
                {a.aboutMe}
              </p>
              <div className="mt-2 text-xs text-muted-foreground">
                {t("requests.dateLabel")} {formatDate(a.createdAt, i18n.language)}
              </div>
            </div>
            {a.status === "Pending" ? (
              <DecisionButtons
                busy={busy === a.id}
                onApprove={() => decide(a.id, "approve")}
                onReject={() => decide(a.id, "reject")}
              />
            ) : (
              <Badge variant={a.status === "Approved" ? "default" : "destructive"}>
                {a.status === "Approved" ? t("requests.accepted") : t("requests.rejected")}
              </Badge>
            )}
          </CardContent>
        </Card>
      ))}
      <Pager page={page} pageSize={PAGE_SIZE} total={list.data?.total ?? 0} onPage={setPage} />
    </div>
  );
}
