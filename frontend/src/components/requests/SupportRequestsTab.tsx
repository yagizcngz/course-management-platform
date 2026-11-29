import { useState } from "react";
import { Send } from "lucide-react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { toast } from "sonner";
import { LoadFailed } from "@/components/LoadFailed";
import { Pager } from "@/components/Pager";
import { Badge } from "@/components/ui/badge";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Input } from "@/components/ui/input";
import { Tabs, TabsContent, TabsList, TabsTrigger } from "@/components/ui/tabs";
import { PAGE_SIZE, usePagedList } from "@/hooks/queries";
import { useDebounced } from "@/hooks/useDebounced";
import { API_BASE, type SupportRequest } from "@/lib/api";
import { authHeaders, readError } from "@/lib/auth";
import { formatDateTime } from "@/lib/utils";
import { Note, SelectBox } from "./shared";
import { announce } from "./actions";

/** One support message, its sender, and the answer or a reply box. */
function SupportCard({
  request: r,
  editMode,
  selected,
  onToggle,
}: {
  request: SupportRequest;
  editMode: boolean;
  selected: boolean;
  onToggle: () => void;
}) {
  const { t, i18n } = useTranslation();
  const queryClient = useQueryClient();
  const [reply, setReply] = useState("");

  const roleLabel = (role: string) =>
    role === "User" || role === "Student"
      ? t("profile.roles.student")
      : role === "Teacher"
        ? t("profile.roles.teacher")
        : role === "Admin" || role === "SuperAdmin"
          ? t("profile.roles.admin")
          : role;

  const send = async () => {
    if (!reply.trim()) return toast.error(t("requests.emptyReply"));
    try {
      const res = await fetch(`${API_BASE}/api/supportrequests/${r.id}/reply`, {
        method: "POST",
        headers: authHeaders(),
        body: JSON.stringify({ replyMessage: reply }),
      });
      if (!res.ok) throw new Error(await readError(res, t("requests.replyFailed")));
      toast.success(t("requests.replySent"));
      setReply("");
      queryClient.invalidateQueries({ queryKey: ["/api/supportrequests"] });
      queryClient.invalidateQueries({ queryKey: ["/api/dashboard/pending-requests"] });
      announce();
    } catch (e) {
      toast.error((e as Error).message || t("requests.serverError"));
    }
  };

  return (
    <Card className={`overflow-hidden transition-colors ${selected ? "border-destructive" : ""}`}>
      <div
        className={`p-4 border-b border-border flex items-center justify-between ${selected ? "bg-destructive/10" : "bg-muted/50"}`}
      >
        <div className="flex min-w-0 flex-1 items-center gap-4">
          {editMode && <SelectBox name={r.name} checked={selected} onChange={onToggle} />}
          <div className="min-w-0">
            <div className="font-semibold text-foreground flex items-center gap-2">
              {r.name}
              <Badge variant="outline" className="text-xs">
                {roleLabel(r.userRole)}
              </Badge>
            </div>
            <div className="text-sm text-muted-foreground mt-1 break-all">
              {r.email} {r.phone && `| ${r.phone}`}
            </div>
          </div>
        </div>
        <div className="text-right">
          <Badge variant={r.isResolved ? "default" : "secondary"}>
            {r.isResolved ? t("requests.statusResolved") : t("requests.statusPending")}
          </Badge>
          <div className="text-xs text-muted-foreground mt-2">
            {formatDateTime(r.createdAt, i18n.language)}
          </div>
        </div>
      </div>
      <CardContent className="p-6">
        <div className="text-foreground whitespace-pre-wrap">{r.message}</div>
        {r.isResolved && r.replyMessage ? (
          <div className="mt-6 p-4 bg-primary/10 rounded-xl border border-primary/20">
            <div className="text-xs font-medium text-primary mb-2 flex items-center justify-between">
              <span>{t("requests.yourReply")}</span>
              <span>{r.repliedAt ? formatDateTime(r.repliedAt, i18n.language) : ""}</span>
            </div>
            <div className="text-sm text-foreground">{r.replyMessage}</div>
          </div>
        ) : (
          <div className="mt-6 flex items-end gap-3">
            <Input
              aria-label={`${t("requests.replyPlaceholder")} (${r.name})`}
              placeholder={t("requests.replyPlaceholder")}
              value={reply}
              onChange={(e) => setReply(e.target.value)}
              className="flex-1"
            />
            <Button onClick={send} className="shrink-0 gap-2">
              <Send className="h-4 w-4" /> {t("requests.replyBtn")}
            </Button>
          </div>
        )}
      </CardContent>
    </Card>
  );
}

/** Support messages, one paged list per state (open, answered) and one server search for both. */
export function SupportRequestsTab({
  editMode,
  selected,
  onToggle,
  onClearSelection,
}: {
  editMode: boolean;
  selected: number[];
  onToggle: (id: number) => void;
  onClearSelection: () => void;
}) {
  const { t } = useTranslation();
  const [search, setSearch] = useState("");
  const q = useDebounced(search.trim());
  const [pages, setPages] = useState({ open: 1, answered: 1 });
  const open = usePagedList<SupportRequest>("/api/supportrequests", pages.open, {
    resolved: false,
    q,
  });
  const answered = usePagedList<SupportRequest>("/api/supportrequests", pages.answered, {
    resolved: true,
    q,
  });
  const total = (open.data?.total ?? 0) + (answered.data?.total ?? 0);

  const body =
    open.isError || answered.isError ? (
      <LoadFailed />
    ) : open.isPending || answered.isPending ? (
      <Note>{t("requests.loading")}</Note>
    ) : total === 0 && !q ? (
      <Note>{t("requests.noSupport")}</Note>
    ) : (
      <Tabs defaultValue="pending" className="w-full">
        <TabsList className="mb-6 grid w-full grid-cols-2">
          <TabsTrigger value="pending">{t("requests.pendingTab")}</TabsTrigger>
          <TabsTrigger value="resolved">{t("requests.resolvedTab")}</TabsTrigger>
        </TabsList>
        {(["open", "answered"] as const).map((which) => {
          const list = which === "open" ? open : answered;
          const items = list.data?.items ?? [];
          return (
            <TabsContent key={which} value={which === "open" ? "pending" : "resolved"}>
              <div className="grid gap-6">
                {items.length === 0 ? (
                  <Note>{t("requests.emptyTab")}</Note>
                ) : (
                  items.map((r) => (
                    <SupportCard
                      key={r.id}
                      request={r}
                      editMode={editMode}
                      selected={selected.includes(r.id)}
                      onToggle={() => onToggle(r.id)}
                    />
                  ))
                )}
                <Pager
                  page={pages[which]}
                  pageSize={PAGE_SIZE}
                  total={list.data?.total ?? 0}
                  onPage={(p) => {
                    setPages((prev) => ({ ...prev, [which]: p }));
                    onClearSelection();
                  }}
                />
              </div>
            </TabsContent>
          );
        })}
      </Tabs>
    );

  return (
    <>
      <Input
        type="search"
        aria-label={t("requests.searchSupport")}
        placeholder={t("requests.searchSupport")}
        value={search}
        onChange={(e) => {
          setSearch(e.target.value);
          setPages({ open: 1, answered: 1 });
          onClearSelection();
        }}
        className="mb-4 max-w-md"
      />
      {body}
    </>
  );
}
