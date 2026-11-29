import { createFileRoute } from "@tanstack/react-router";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { adminOnly } from "../hooks/useAdminGuard";
import { PeopleDirectory } from "@/components/people/PeopleDirectory";
import { Pager } from "@/components/Pager";
import { PAGE_SIZE, usePagedList } from "@/hooks/queries";
import { useDebounced } from "@/hooks/useDebounced";
import type { Student } from "@/lib/api";

export const Route = createFileRoute("/_authenticated/ogrenciler")({
  component: adminOnly(StudentsPage),
});

function StudentsPage() {
  const { t } = useTranslation();
  const [searchTerm, setSearchTerm] = useState("");
  // one page at a time, searched on the server (the list grows with every sign-up)
  const [page, setPage] = useState(1);
  const query = useDebounced(searchTerm.trim());
  const list = usePagedList<Student>("/api/students", page, { q: query });
  const total = list.data?.total ?? 0;

  return (
    <PeopleDirectory
      kind="student"
      rows={list.data?.items ?? []}
      isLoading={list.isPending}
      isError={list.isError}
      search={searchTerm}
      onSearch={(v) => {
        setSearchTerm(v);
        setPage(1);
      }}
      footer={(clearSelection) => (
        <>
          <div>{t("students.totalStudents", { count: total })}</div>
          <Pager
            page={page}
            pageSize={PAGE_SIZE}
            total={total}
            onPage={(p) => {
              setPage(p);
              clearSelection();
            }}
          />
        </>
      )}
    />
  );
}
