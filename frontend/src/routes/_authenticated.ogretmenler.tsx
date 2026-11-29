import { createFileRoute } from "@tanstack/react-router";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { adminOnly } from "../hooks/useAdminGuard";
import { PeopleDirectory } from "@/components/people/PeopleDirectory";
import { useCategories, useTeachers } from "@/hooks/queries";
import { matchesSearch } from "@/lib/search";

export const Route = createFileRoute("/_authenticated/ogretmenler")({
  component: adminOnly(TeachersPage),
});

function TeachersPage() {
  const { t } = useTranslation();
  const [searchTerm, setSearchTerm] = useState("");
  const categories = useCategories();
  const teachers = useTeachers();

  const rows = (teachers.data ?? []).filter((teacher) =>
    matchesSearch(
      searchTerm,
      `${teacher.firstName || ""} ${teacher.lastName || ""}`,
      teacher.email || "",
      teacher.branch || "",
    ),
  );

  return (
    <PeopleDirectory
      kind="teacher"
      rows={rows}
      isLoading={teachers.isPending}
      isError={teachers.isError}
      search={searchTerm}
      onSearch={setSearchTerm}
      branches={categories}
      footer={() => <div>{t("teachers.totalTeachers", { count: rows.length })}</div>}
    />
  );
}
