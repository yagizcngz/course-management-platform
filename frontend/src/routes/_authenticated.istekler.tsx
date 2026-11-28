import { dynamicLabel } from "@/lib/dynamicText";
import i18next from "i18next";
import { decisionButton, formatDate, formatDateTime, pillButton } from "@/lib/utils";
import { authHeaders, readError, getToken } from "@/lib/auth";
import { useState, useEffect, useCallback } from "react";
import { useTranslation } from "react-i18next";
import { createFileRoute } from "@tanstack/react-router";
import { PageHeader } from "@/components/PageHeader";
import { Card, CardContent } from "@/components/ui/card";
import { Button } from "@/components/ui/button";
import { toast } from "sonner";
import { Check, X, Send } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { Input } from "@/components/ui/input";
import { Trash2 } from "lucide-react";

import { API_BASE } from "@/lib/api";
import { PAGE_SIZE, usePagedList } from "@/hooks/queries";
import { useDebounced } from "@/hooks/useDebounced";
import { Pager } from "@/components/Pager";
import { adminOnly } from "@/hooks/useAdminGuard";
import { ConfirmDialog } from "@/components/ConfirmDialog";
export const Route = createFileRoute("/_authenticated/istekler")({
  component: adminOnly(RequestsPage),
});

interface TeachingRequest {
  id: number;
  courseId: number;
  courseTitle: string;
  teacherId: number;
  teacherName: string;
  status: string;
  createdAt: string;
}

interface SupportRequest {
  id: number;
  userId: number | null;
  name: string;
  email: string;
  phone: string | null;
  message: string;
  createdAt: string;
  isResolved: boolean;
  replyMessage: string | null;
  repliedAt: string | null;
  userRole: string;
}

/** Pending counts from GET /api/dashboard/pending-requests, one per tab. */
interface PendingCounts {
  teaching: number;
  applications: number;
  branches: number;
  support: number;
  total: number;
}

/** Tells the sidebar badge and this page's tab counts that a request was decided. */
const announce = () => window.dispatchEvent(new Event("requests-changed"));

function RequestsPage() {
  const { t, i18n } = useTranslation();
  const [pending, setPending] = useState<PendingCounts | null>(null);
  const [tab, setTab] = useState<string>();
  const [busyId, setBusyId] = useState<number | null>(null);

  useEffect(() => {
    let alive = true;
    const load = () =>
      fetch(`${API_BASE}/api/dashboard/pending-requests`, { headers: authHeaders() })
        .then((r) => (r.ok ? r.json() : null))
        .then((d: PendingCounts | null) => alive && d && setPending(d))
        .catch(() => {});
    load();
    window.addEventListener("requests-changed", load);
    return () => {
      alive = false;
      window.removeEventListener("requests-changed", load);
    };
  }, []);
  // open on the first tab with something to decide, until the admin picks one
  const firstPending = pending
    ? (["teaching", "applications", "branches", "support"] as const).find((k) => pending[k] > 0)
    : undefined;
  const [teachingRequests, setTeachingRequests] = useState<TeachingRequest[]>([]);
  const [loading, setLoading] = useState(true);
  // support requests page on the server: one list per tab (open, answered), one search for both
  const [supportSearch, setSupportSearch] = useState("");
  const supportQ = useDebounced(supportSearch.trim());
  const [supportPages, setSupportPages] = useState({ open: 1, answered: 1 });
  const openSupport = usePagedList<SupportRequest>("/api/supportrequests", supportPages.open, {
    resolved: false,
    q: supportQ,
  });
  const answeredSupport = usePagedList<SupportRequest>(
    "/api/supportrequests",
    supportPages.answered,
    { resolved: true, q: supportQ },
  );
  const supportTotal = (openSupport.data?.total ?? 0) + (answeredSupport.data?.total ?? 0);
  useEffect(() => {
    if (openSupport.isError || answeredSupport.isError) toast.error(i18next.t("common.loadFailed"));
  }, [openSupport.isError, answeredSupport.isError]);

  const [replyText, setReplyText] = useState<{ [key: number]: string }>({});

  const [isEditMode, setIsEditMode] = useState(false);
  const [selectedTeachingIds, setSelectedTeachingIds] = useState<number[]>([]);
  const [selectedSupportIds, setSelectedSupportIds] = useState<number[]>([]);

  const loadTeaching = useCallback(async () => {
    try {
      const token = getToken();
      if (!token) {
        setLoading(false);
        return;
      }
      const trRes = await fetch(`${API_BASE}/api/teachingrequests`, { headers: authHeaders() });
      if (trRes.ok) setTeachingRequests(await trRes.json());
    } catch {
      toast.error(i18next.t("common.loadFailed"));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    loadTeaching();
  }, [loadTeaching]);

  // after a decision, reply or delete: the teaching list and both support tabs
  const fetchRequests = () => {
    loadTeaching();
    openSupport.refetch();
    answeredSupport.refetch();
  };

  const handleApprove = async (id: number) => {
    setBusyId(id);
    try {
      const res = await fetch(`${API_BASE}/api/teachingrequests/${id}/approve`, {
        method: "POST",
        headers: authHeaders(),
      });
      if (res.ok) {
        toast.success(t("requests.approvedToast"));
        fetchRequests();
        announce();
      } else {
        toast.error(await readError(res, t("requests.serverError")));
      }
    } catch {
      toast.error(t("requests.serverError"));
    } finally {
      setBusyId(null);
    }
  };

  const handleReject = async (id: number) => {
    setBusyId(id);
    try {
      const res = await fetch(`${API_BASE}/api/teachingrequests/${id}/reject`, {
        method: "POST",
        headers: authHeaders(),
      });
      if (res.ok) {
        toast.success(t("requests.rejectedToast"));
        fetchRequests();
        announce();
      } else {
        toast.error(await readError(res, t("requests.serverError")));
      }
    } catch {
      toast.error(t("requests.serverError"));
    } finally {
      setBusyId(null);
    }
  };

  const handleReplySupport = async (id: number) => {
    if (!replyText[id]) return toast.error(t("requests.emptyReply"));

    try {
      const res = await fetch(`${API_BASE}/api/supportrequests/${id}/reply`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({ replyMessage: replyText[id] }),
      });

      if (res.ok) {
        toast.success(t("requests.replySent"));
        setReplyText((prev) => ({ ...prev, [id]: "" }));
        fetchRequests();
        announce();
      } else {
        toast.error(t("requests.replyFailed"));
      }
    } catch {
      toast.error(t("requests.serverError"));
    }
  };

  const toggleEditMode = () => {
    setIsEditMode(!isEditMode);
    setSelectedTeachingIds([]);
    setSelectedSupportIds([]);
  };

  const handleSelectTeaching = (id: number) => {
    setSelectedTeachingIds((prev) =>
      prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id],
    );
  };

  const handleSelectSupport = (id: number) => {
    setSelectedSupportIds((prev) =>
      prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id],
    );
  };

  const handleDeleteSelected = async () => {
    if (selectedTeachingIds.length === 0 && selectedSupportIds.length === 0) return;

    try {
      const headers = authHeaders();

      const teachingDeleted = (
        await Promise.all(
          selectedTeachingIds.map((id) =>
            fetch(`${API_BASE}/api/teachingrequests/${id}`, {
              method: "DELETE",
              headers,
            })
              .then((res) => (res.ok ? id : null))
              .catch(() => null),
          ),
        )
      ).filter((id): id is number => id !== null);
      const supportDeleted = (
        await Promise.all(
          selectedSupportIds.map((id) =>
            fetch(`${API_BASE}/api/supportrequests/${id}`, { method: "DELETE", headers })
              .then((res) => (res.ok ? id : null))
              .catch(() => null),
          ),
        )
      ).filter((id): id is number => id !== null);

      const failedCount =
        selectedTeachingIds.length -
        teachingDeleted.length +
        selectedSupportIds.length -
        supportDeleted.length;
      if (failedCount > 0) {
        toast.error(t("requests.serverError"));
      } else {
        toast.success(t("requests.deleted"));
        setIsEditMode(false);
      }
      setSelectedTeachingIds((prev) => prev.filter((id) => !teachingDeleted.includes(id)));
      setSelectedSupportIds((prev) => prev.filter((id) => !supportDeleted.includes(id)));
      fetchRequests();
      announce();
    } catch {
      toast.error(t("requests.serverError"));
    }
  };

  const sortedTeachingRequests = [...teachingRequests].sort(
    (a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime(),
  );

  const totalSelected = selectedTeachingIds.length + selectedSupportIds.length;

  const roleLabel = (role: string) => {
    if (role === "User" || role === "Student") return t("profile.roles.student");
    if (role === "Teacher") return t("profile.roles.teacher");
    if (role === "Admin" || role === "SuperAdmin") return t("profile.roles.admin");
    return role;
  };

  return (
    <>
      <PageHeader
        crumb={t("sidebar.pendingRequests")}
        action={
          <div className="flex gap-2">
            {isEditMode && totalSelected > 0 && (
              <ConfirmDialog
                title={t("requests.deleteConfirmTitle", { count: totalSelected })}
                description={t("requests.deleteConfirmBody")}
                confirmLabel={t("requests.deleteSelected", { count: totalSelected })}
                onConfirm={handleDeleteSelected}
              >
                <button className={pillButton.danger}>
                  <Trash2 className="size-4" />
                  {t("requests.deleteSelected", { count: totalSelected })}
                </button>
              </ConfirmDialog>
            )}

            <button onClick={toggleEditMode} className={pillButton.outline}>
              {isEditMode ? t("requests.cancelEdit") : t("requests.editRequests")}
            </button>
          </div>
        }
      />

      <div className="p-4 md:p-8 animate-reveal max-w-5xl mx-auto w-full">
        <Tabs value={tab ?? firstPending ?? "teaching"} onValueChange={setTab} className="w-full">
          <TabsList className="grid h-auto w-full grid-cols-2 mb-8 sm:grid-cols-4">
            <TabsTrigger value="teaching" className="gap-2">
              {t("requests.teachingRequests")}
              <PendingBadge count={pending?.teaching} />
            </TabsTrigger>
            <TabsTrigger value="applications" className="gap-2">
              {t("requests.applications")}
              <PendingBadge count={pending?.applications} />
            </TabsTrigger>
            <TabsTrigger value="branches" className="gap-2">
              {t("requests.branchChanges")}
              <PendingBadge count={pending?.branches} />
            </TabsTrigger>
            <TabsTrigger value="support" className="gap-2">
              {t("requests.supportRequests")}
              <PendingBadge count={pending?.support} />
            </TabsTrigger>
          </TabsList>

          <TabsContent value="applications">
            <InstructorApplications />
          </TabsContent>

          <TabsContent value="branches">
            <BranchChangeRequests />
          </TabsContent>

          <TabsContent value="teaching">
            {loading ? (
              <div className="text-center text-muted-foreground p-8">{t("requests.loading")}</div>
            ) : teachingRequests.length === 0 ? (
              <div className="text-center text-muted-foreground p-8">
                {t("requests.noTeaching")}
              </div>
            ) : (
              <Tabs defaultValue="pending" className="w-full">
                <TabsList className="mb-6 grid w-full grid-cols-3">
                  <TabsTrigger value="pending">{t("requests.pendingTab")}</TabsTrigger>
                  <TabsTrigger value="accepted">{t("requests.acceptedTab")}</TabsTrigger>
                  <TabsTrigger value="rejected">{t("requests.rejectedTab")}</TabsTrigger>
                </TabsList>

                {["Pending", "Accepted", "Rejected"].map((status) => (
                  <TabsContent key={status} value={status.toLowerCase()}>
                    <div className="grid gap-4">
                      {sortedTeachingRequests.filter((r) => r.status === status).length === 0 ? (
                        <div className="text-center text-muted-foreground p-8 text-sm">
                          {t("requests.emptyTab")}
                        </div>
                      ) : (
                        sortedTeachingRequests
                          .filter((r) => r.status === status)
                          .map((request) => (
                            <Card
                              key={request.id}
                              className={`transition-colors ${selectedTeachingIds.includes(request.id) ? "border-destructive bg-destructive/10" : ""}`}
                            >
                              <CardContent className="p-6 flex items-center justify-between">
                                <div className="flex min-w-0 flex-1 items-center gap-4">
                                  {isEditMode && (
                                    <input
                                      type="checkbox"
                                      className="size-4 rounded border-border text-foreground focus:ring-foreground cursor-pointer shrink-0"
                                      checked={selectedTeachingIds.includes(request.id)}
                                      onChange={() => handleSelectTeaching(request.id)}
                                    />
                                  )}
                                  <div className="min-w-0">
                                    <div className="font-semibold text-lg">
                                      {request.teacherName}
                                    </div>
                                    <div className="text-sm text-muted-foreground">
                                      {t("requests.courseLabel")}{" "}
                                      <span className="font-medium text-foreground">
                                        {i18n.exists(
                                          `dynamic.courses.${(request.courseTitle || "").trim()}`,
                                        )
                                          ? t(
                                              `dynamic.courses.${(request.courseTitle || "").trim()}`,
                                            )
                                          : request.courseTitle}
                                      </span>
                                    </div>
                                    <div className="text-xs text-muted-foreground mt-1">
                                      {t("requests.dateLabel")}{" "}
                                      {formatDate(request.createdAt, i18n.language)}
                                    </div>
                                  </div>
                                </div>
                                <div className="flex items-center gap-3">
                                  {request.status === "Pending" ? (
                                    <DecisionButtons
                                      busy={busyId === request.id}
                                      onApprove={() => handleApprove(request.id)}
                                      onReject={() => handleReject(request.id)}
                                    />
                                  ) : (
                                    <Badge
                                      variant={
                                        request.status === "Accepted" ? "default" : "destructive"
                                      }
                                    >
                                      {request.status === "Accepted"
                                        ? t("requests.accepted")
                                        : t("requests.rejected")}
                                    </Badge>
                                  )}
                                </div>
                              </CardContent>
                            </Card>
                          ))
                      )}
                    </div>
                  </TabsContent>
                ))}
              </Tabs>
            )}
          </TabsContent>

          <TabsContent value="support">
            <Input
              type="search"
              aria-label={t("requests.searchSupport")}
              placeholder={t("requests.searchSupport")}
              value={supportSearch}
              onChange={(e) => {
                setSupportSearch(e.target.value);
                setSupportPages({ open: 1, answered: 1 });
                setSelectedSupportIds([]);
              }}
              className="mb-4 max-w-md"
            />
            {openSupport.isPending || answeredSupport.isPending ? (
              <div className="text-center text-muted-foreground p-8">{t("requests.loading")}</div>
            ) : supportTotal === 0 && !supportQ ? (
              <div className="text-center text-muted-foreground p-8">{t("requests.noSupport")}</div>
            ) : (
              <Tabs defaultValue="pending" className="w-full">
                <TabsList className="mb-6 grid w-full grid-cols-2">
                  <TabsTrigger value="pending">{t("requests.pendingTab")}</TabsTrigger>
                  <TabsTrigger value="resolved">{t("requests.resolvedTab")}</TabsTrigger>
                </TabsList>

                {[false, true].map((isResolved) => (
                  <TabsContent
                    key={isResolved.toString()}
                    value={isResolved ? "resolved" : "pending"}
                  >
                    <div className="grid gap-6">
                      {((isResolved ? answeredSupport : openSupport).data?.items ?? []).length ===
                      0 ? (
                        <div className="text-center text-muted-foreground p-8 text-sm">
                          {t("requests.emptyTab")}
                        </div>
                      ) : (
                        ((isResolved ? answeredSupport : openSupport).data?.items ?? []).map(
                          (request) => (
                            <Card
                              key={request.id}
                              className={`overflow-hidden transition-colors ${selectedSupportIds.includes(request.id) ? "border-destructive" : ""}`}
                            >
                              <div
                                className={`p-4 border-b border-border flex items-center justify-between ${selectedSupportIds.includes(request.id) ? "bg-destructive/10" : "bg-muted/50"}`}
                              >
                                <div className="flex min-w-0 flex-1 items-center gap-4">
                                  {isEditMode && (
                                    <input
                                      type="checkbox"
                                      className="size-4 rounded border-border text-foreground focus:ring-foreground cursor-pointer shrink-0"
                                      checked={selectedSupportIds.includes(request.id)}
                                      onChange={() => handleSelectSupport(request.id)}
                                    />
                                  )}
                                  <div className="min-w-0">
                                    <div className="font-semibold text-foreground flex items-center gap-2">
                                      {request.name}
                                      <Badge variant="outline" className="text-xs">
                                        {roleLabel(request.userRole)}
                                      </Badge>
                                    </div>
                                    <div className="text-sm text-muted-foreground mt-1 break-all">
                                      {request.email} {request.phone && `| ${request.phone}`}
                                    </div>
                                  </div>
                                </div>
                                <div className="text-right">
                                  <Badge variant={request.isResolved ? "default" : "secondary"}>
                                    {request.isResolved
                                      ? t("requests.statusResolved")
                                      : t("requests.statusPending")}
                                  </Badge>
                                  <div className="text-xs text-muted-foreground mt-2">
                                    {formatDateTime(request.createdAt, i18n.language)}
                                  </div>
                                </div>
                              </div>
                              <CardContent className="p-6">
                                <div className="text-foreground whitespace-pre-wrap">
                                  {request.message}
                                </div>

                                {request.isResolved && request.replyMessage ? (
                                  <div className="mt-6 p-4 bg-primary/10 rounded-xl border border-primary/20">
                                    <div className="text-xs font-bold text-primary mb-2 flex items-center justify-between">
                                      <span>{t("requests.yourReply")}</span>
                                      <span>
                                        {request.repliedAt
                                          ? formatDateTime(request.repliedAt, i18n.language)
                                          : ""}
                                      </span>
                                    </div>
                                    <div className="text-sm text-foreground">
                                      {request.replyMessage}
                                    </div>
                                  </div>
                                ) : (
                                  <div className="mt-6 flex items-end gap-3">
                                    <div className="flex-1">
                                      <Input
                                        placeholder={t("requests.replyPlaceholder")}
                                        value={replyText[request.id] || ""}
                                        onChange={(e) =>
                                          setReplyText((prev) => ({
                                            ...prev,
                                            [request.id]: e.target.value,
                                          }))
                                        }
                                        className="w-full"
                                      />
                                    </div>
                                    <Button
                                      onClick={() => handleReplySupport(request.id)}
                                      className="shrink-0 gap-2"
                                    >
                                      <Send className="h-4 w-4" /> {t("requests.replyBtn")}
                                    </Button>
                                  </div>
                                )}
                              </CardContent>
                            </Card>
                          ),
                        )
                      )}
                      <Pager
                        page={isResolved ? supportPages.answered : supportPages.open}
                        pageSize={PAGE_SIZE}
                        total={(isResolved ? answeredSupport : openSupport).data?.total ?? 0}
                        onPage={(p) => {
                          setSupportPages((prev) => ({
                            ...prev,
                            [isResolved ? "answered" : "open"]: p,
                          }));
                          setSelectedSupportIds([]);
                        }}
                      />
                    </div>
                  </TabsContent>
                ))}
              </Tabs>
            )}
          </TabsContent>
        </Tabs>
      </div>
    </>
  );
}

interface InstructorApplication {
  id: number;
  username: string;
  fullName: string;
  email: string;
  branch: string;
  aboutMe: string;
  status: "Pending" | "Approved" | "Rejected";
  createdAt: string;
}

/** A tab's pending count; nothing while loading or when none wait. */
function PendingBadge({ count }: { count?: number }) {
  const { t } = useTranslation();
  if (!count) return null;
  return (
    <span className="rounded-full bg-gold px-1.5 font-mono text-[10px] leading-4 text-night tabular-nums">
      {count}
      <span className="sr-only"> {t("requests.pendingCount", { count })}</span>
    </span>
  );
}

/** Approve and reject for one pending request; both lock while its decision is on the way. */
function DecisionButtons({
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

/** Instructor applications sent from the sign-up form without an invite code. */
function InstructorApplications() {
  const { t, i18n } = useTranslation();
  const [busy, setBusy] = useState<number | null>(null);
  const [search, setSearch] = useState("");
  const q = useDebounced(search.trim());
  const [page, setPage] = useState(1);
  const list = usePagedList<InstructorApplication>("/api/TeacherApplications", page, { q });
  const items = list.data?.items ?? (list.isError ? [] : null);
  const load = () => void list.refetch();
  useEffect(() => {
    if (list.isError) toast.error(i18next.t("common.loadFailed"));
  }, [list.isError]);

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
      load();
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
  if (items === null)
    return <div className="p-8 text-center text-muted-foreground">{t("requests.loading")}</div>;
  if (items.length === 0)
    return (
      <>
        {(q || search) && searchBox}
        <div className="p-8 text-center text-muted-foreground">
          {q ? t("requests.emptyTab") : t("requests.noApplications")}
        </div>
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
            <div className="flex shrink-0 items-center gap-3">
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
            </div>
          </CardContent>
        </Card>
      ))}
      <Pager page={page} pageSize={PAGE_SIZE} total={list.data?.total ?? 0} onPage={setPage} />
    </div>
  );
}

interface BranchRequest {
  id: number;
  teacherId: number;
  teacherName: string;
  currentBranch: string | null;
  requestedBranch: string;
  status: "Pending" | "Approved" | "Rejected" | "Cancelled";
  createdAt: string;
  reviewedAt: string | null;
}

const splitBranches = (b: string | null) =>
  (b ?? "")
    .split(",")
    .map((x) => x.trim())
    .filter(Boolean);

/**
 * Teachers' branch changes wait here: approving writes the requested branches, rejecting keeps
 * the current ones. Pending requests first, then the latest decisions.
 */
function BranchChangeRequests() {
  const { t, i18n } = useTranslation();
  const [items, setItems] = useState<BranchRequest[] | null>(null);
  const [busy, setBusy] = useState<number | null>(null);

  const load = useCallback(async () => {
    try {
      const res = await fetch(`${API_BASE}/api/teachers/branch-requests`, {
        headers: authHeaders(),
      });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      setItems(await res.json());
    } catch {
      setItems([]);
      toast.error(i18next.t("common.loadFailed"));
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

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
      load();
      announce();
    } catch (e) {
      toast.error((e as Error).message);
    } finally {
      setBusy(null);
    }
  };

  const field = (b: string) => dynamicLabel("categories", b);

  if (items === null)
    return <div className="p-8 text-center text-muted-foreground">{t("requests.loading")}</div>;
  if (items.length === 0)
    return (
      <div className="p-8 text-center text-muted-foreground">{t("requests.noBranchChanges")}</div>
    );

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
                  {current.length ? current.map(field).join(", ") : "—"}
                </div>
                <div className="text-sm">
                  <span className="text-muted-foreground">{t("requests.branchRequested")}: </span>
                  <span className="font-medium">{requested.map(field).join(", ")}</span>
                </div>
                <ul className="flex flex-wrap gap-1.5" aria-label={t("requests.branchDiff")}>
                  {added.map((b) => (
                    <li
                      key={`+${b}`}
                      className="rounded-full border border-success/40 bg-success/10 px-2.5 py-0.5 text-xs"
                    >
                      + {field(b)}
                    </li>
                  ))}
                  {removed.map((b) => (
                    <li
                      key={`-${b}`}
                      className="rounded-full border border-destructive/40 bg-destructive/10 px-2.5 py-0.5 text-xs line-through"
                    >
                      {field(b)}
                    </li>
                  ))}
                </ul>
                <div className="text-xs text-muted-foreground">
                  {t("requests.dateLabel")} {formatDate(r.createdAt, i18n.language)}
                  {r.reviewedAt &&
                    ` · ${t("requests.reviewedOn", { date: formatDate(r.reviewedAt, i18n.language) })}`}
                </div>
              </div>
              <div className="flex shrink-0 items-center gap-3">
                {r.status === "Pending" ? (
                  <DecisionButtons
                    busy={busy === r.id}
                    onApprove={() => decide(r.id, "approve")}
                    onReject={() => decide(r.id, "reject")}
                  />
                ) : (
                  <Badge
                    variant={
                      r.status === "Approved"
                        ? "default"
                        : r.status === "Rejected"
                          ? "destructive"
                          : "secondary"
                    }
                  >
                    {t(`requests.branchStatus.${r.status}`)}
                  </Badge>
                )}
              </div>
            </CardContent>
          </Card>
        );
      })}
    </div>
  );
}
