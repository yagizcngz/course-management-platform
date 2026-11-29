import { dynamicLabel, type DynamicKind } from "@/lib/dynamicText";
import { BulkDeleteDialog } from "@/components/catalog/BulkDeleteDialog";
import { CatalogToolbar } from "@/components/catalog/CatalogToolbar";
import { pillButton, deleteEach } from "@/lib/utils";
import { createFileRoute } from "@tanstack/react-router";
import { PageHeader } from "../components/PageHeader";
import { Plus, Trash2 } from "lucide-react";
import { toast } from "sonner";
import { useState, useMemo } from "react";
import { useQueryClient } from "@tanstack/react-query";
import { useTranslation } from "react-i18next";
import { CourseDetailModal } from "../components/CourseDetailModal";
import { CourseShowcase } from "../components/CourseShowcase";
import { CourseFilterPanel } from "../components/CourseFilterPanel";
import { CatalogCrumbs, CatalogMeta } from "../components/CatalogHeading";
import { useCatalogHeading } from "@/hooks/useCatalogHeading";
import { RatingSummary } from "../components/StarRating";
import { useCourseStats } from "@/hooks/useCourseStats";
import {
  activeFilterCount,
  clearedFilters,
  filterCourses,
  inScope,
  parseCourseSearch,
  sortCourses,
  type CourseSearch,
  type FacetCourse,
} from "@/lib/courseFilters";
import { useNavigate } from "@tanstack/react-router";
import { type Course, API_BASE } from "@/lib/api";
import { useCategories, useCourses, useProfile, useTeachers } from "@/hooks/queries";
import { CourseGrid } from "@/components/CourseGrid";
import { LoadFailed } from "@/components/LoadFailed";

import { getCourseImage } from "@/lib/courses";

import { authHeaders, getRoleFromToken, isAdminRole, isStudentRole } from "@/lib/auth";
import { CreateCourseModal } from "@/components/CreateCourseModal";
import { CourseStatusPill } from "@/components/CourseProgressBar";
import { rankBy, searchRank } from "@/lib/search";
import { joinCourse, leaveCourse, useMyCourses } from "@/hooks/useMyCourses";
import { useOptimisticSearch } from "@/hooks/useOptimisticSearch";
export const Route = createFileRoute("/_authenticated/katalog")({
  component: CoursesPage,
  // scope, filters and sort live in the URL (q stays in the header's search box)
  validateSearch: (search: Record<string, unknown>): Omit<CourseSearch, "q"> => {
    const { q: _q, ...rest } = parseCourseSearch(search);
    return rest;
  },
});

/** A course with the facet fields read once from the API's mixed-case shape. */
type Row = Course & FacetCourse;
const toRow = (c: Course): Row => ({
  ...c,
  id: Number(c.id),
  category: c.category || "",
  subCategory: c.subCategory ?? null,
  level: c.level ?? null,
  price: Number(c.price ?? 0) || 0,
  createdAt: c.createdAt,
});
const self = (c: Row) => c;
const noCourses: Course[] = [];

function CoursesPage() {
  const { t, i18n } = useTranslation();
  const navigate = useNavigate({ from: "/katalog" });
  const [search, set] = useOptimisticSearch(Route.useSearch(), (patch: Partial<CourseSearch>) =>
    navigate({ search: (prev) => ({ ...prev, ...patch }), replace: true, resetScroll: false }),
  );
  const [searchTerm, setSearchTerm] = useState("");
  const queryClient = useQueryClient();
  const courses = useCourses();
  const dbCourses = courses.data ?? noCourses;
  const isLoading = courses.isPending;
  const { byId: stats } = useCourseStats();
  const [filtersOpen, setFiltersOpen] = useState(false);
  const role = getRoleFromToken();
  const [isModalOpen, setIsModalOpen] = useState(false);
  // the signed-in teacher's own row (the create form preselects it)
  const myTeacherId = useProfile().data?.teacherId ?? null;
  const [selectedCourse, setSelectedCourse] = useState<Course | null>(null);
  const { relation } = useMyCourses();
  // the course form's instructor picker and the modal's instructor profile
  const dbTeachers = useTeachers().data ?? [];
  const { names: categories } = useCategories();

  // multi-select (admins)
  const [isEditMode, setIsEditMode] = useState(false);
  const [selectedCourseIds, setSelectedCourseIds] = useState<number[]>([]);
  const [isConfirmOpen, setIsConfirmOpen] = useState(false);
  const [isDeleting, setIsDeleting] = useState(false);
  const reloadCourses = () => queryClient.invalidateQueries({ queryKey: ["/api/courses"] });

  // a save in the modal shows at once in the open modal and on its card
  const handleCourseSaved = (updated: Course) => {
    setSelectedCourse(updated);
    queryClient.setQueryData<Course[]>(["/api/courses"], (prev) =>
      prev?.map((c) => (c.id === updated.id ? { ...c, ...updated } : c)),
    );
  };

  // Edit mode and selection functions
  const toggleEditMode = () => {
    setIsEditMode(!isEditMode);
    setSelectedCourseIds([]);
  };

  const handleSelectCourse = (id: number) =>
    setSelectedCourseIds((prev) =>
      prev.includes(id) ? prev.filter((courseId) => courseId !== id) : [...prev, id],
    );

  const handleSelectAll = () => {
    if (selectedCourseIds.length === filteredCourses.length && filteredCourses.length > 0) {
      // Clear if all are selected
      setSelectedCourseIds([]);
    } else {
      // Select all
      setSelectedCourseIds(filteredCourses.map((c) => c.id));
    }
  };

  // one failed delete must not hide the ones that went: the list is always refreshed
  const handleConfirmBulkDelete = async () => {
    if (selectedCourseIds.length === 0) return;
    setIsDeleting(true);
    const { failed } = await deleteEach(selectedCourseIds, (id) =>
      fetch(`${API_BASE}/api/courses/${id}`, { method: "DELETE", headers: authHeaders() }),
    );
    if (failed > 0) toast.error(t("courses.errors.deleteFailed"));
    else toast.success(t("courses.errors.deleteSuccess", { count: selectedCourseIds.length }));
    setIsConfirmOpen(false);
    setSelectedCourseIds([]);
    setIsEditMode(false);
    setIsDeleting(false);
    reloadCourses();
  };

  // Bulk editing in catalog belongs to admin; teachers manage their own courses from "Verdiğim Kurslar"
  const canManage = isAdminRole(role);
  const isStudent = isStudentRole(role);

  // stored (Turkish) and translated names both match, so "Data Law" finds "KVKK ve Bilişim Hukuku"
  const both = (kind: string, value?: string | null) =>
    value
      ? ["tr", "en"].map((lng) => t(`dynamic.${kind}.${value}`, { lng, defaultValue: value }))
      : [];
  const label = (kind: DynamicKind, value: string) => dynamicLabel(kind, value);
  const rows = useMemo(() => dbCourses.map(toRow), [dbCourses]);
  // the header follows the scope; the curated rankings rank the whole catalogue
  const scoped = useMemo(() => rows.filter((c) => inScope(c, search)), [rows, search]);
  const filteredCourses = useMemo(() => {
    const ranked = rankBy(filterCourses(rows, self, stats, search), (c) => {
      const title = c.title || "";
      return searchRank(
        searchTerm,
        [title, ...both("courses", title)],
        [
          c.teacherName || "",
          ...both("categories", c.category),
          ...both("subCategories", c.subCategory),
          c.topic ?? "",
          c.description || "",
          ...both("descriptions", title),
        ],
      );
    });
    // a search keeps its relevance order until a sort is picked
    if (searchTerm.trim() && !search.sort) return ranked;
    return sortCourses(ranked, self, stats, search.sort ?? "popular", (c) =>
      label("courses", c.title || ""),
    );
    // eslint-disable-next-line react-hooks/exhaustive-deps -- both/label only read t, which i18n.language covers
  }, [rows, stats, search, searchTerm, i18n.language]);

  const showcaseOn = !isLoading && !searchTerm.trim() && !isEditMode;
  const heading = useCatalogHeading(search, label, {
    title: t("courses.catalogTitle"),
    lead: t("courses.catalogLead"),
  });
  const refinements = activeFilterCount(search);

  return (
    <>
      <PageHeader
        crumb={t("courses.breadcrumb")}
        searchValue={searchTerm}
        onSearchChange={setSearchTerm}
        action={
          canManage && (
            <div className="flex gap-2">
              {/* Delete button visible only when a selection is made */}
              {isEditMode && selectedCourseIds.length > 0 && (
                <button
                  type="button"
                  onClick={() => setIsConfirmOpen(true)}
                  className={pillButton.danger}
                >
                  <Trash2 className="size-4" />
                  {t("courses.deleteSelected", { count: selectedCourseIds.length })}
                </button>
              )}

              {/* Select All button (only in edit mode) */}
              {isEditMode && (
                <button type="button" onClick={handleSelectAll} className={pillButton.outline}>
                  {selectedCourseIds.length === filteredCourses.length && filteredCourses.length > 0
                    ? t("courses.clearSelection")
                    : t("courses.selectAll")}
                </button>
              )}

              {/* Button that toggles edit mode */}
              <button type="button" onClick={toggleEditMode} className={pillButton.outline}>
                {isEditMode ? t("courses.cancel") : t("courses.editCourses")}
              </button>

              <button
                type="button"
                onClick={() => setIsModalOpen(true)}
                className={pillButton.primary}
              >
                <Plus className="size-4" />
                {t("courses.newCourse")}
              </button>
            </div>
          )
        }
      />

      <div className="p-8 animate-reveal">
        <header className="mb-8 space-y-4">
          {heading.crumbs.length > 0 ? (
            <CatalogCrumbs
              crumbs={heading.crumbs}
              current={heading.title}
              onPick={(patch) => set(patch)}
            />
          ) : (
            <p className="font-mono text-2xs uppercase tracking-[0.18em] text-gold">
              {heading.eyebrow}
            </p>
          )}
          <h1 className="font-serif text-4xl leading-tight md:text-5xl">{heading.title}</h1>
          <p className="max-w-3xl text-muted-foreground">{heading.lead}</p>
          <CatalogMeta courses={scoped} stats={stats} />
        </header>

        {showcaseOn && (
          <CourseShowcase
            courses={rows}
            titleOf={(c) => label("courses", c.title || t("courses.unnamedCourse"))}
            categoryOf={(c) => label("categories", c.category)}
            imageOf={(c) => getCourseImage(c)}
            onOpen={setSelectedCourse}
          />
        )}

        <h2 className="font-bold">{t("showcase.allCourses")}</h2>
        <CatalogToolbar
          filtersOpen={filtersOpen}
          onToggleFilters={() => setFiltersOpen((v) => !v)}
          refinements={refinements}
          sort={search.sort}
          searching={!!searchTerm.trim()}
          onSort={(sort) => set({ sort })}
          onClear={() => set(clearedFilters)}
          status={
            isLoading
              ? t("courses.loading")
              : t("guest.courseCount", { count: filteredCourses.length })
          }
        />

        <div className="lg:grid lg:grid-cols-[14rem_minmax(0,1fr)] lg:gap-8">
          <aside
            id="catalog-filters"
            aria-label={t("catalog.facets.title")}
            className={`${filtersOpen ? "block" : "hidden"} mb-6 lg:mb-0 lg:block`}
          >
            <CourseFilterPanel
              search={search}
              set={set}
              courses={rows}
              categories={categories}
              stats={stats}
              label={label}
            />
          </aside>
          <div className="min-w-0">
            {courses.isError ? (
              <LoadFailed />
            ) : isLoading ? (
              <div className="py-12 text-center text-muted-foreground animate-pulse font-mono text-xs uppercase tracking-widest">
                {t("courses.loading")}
              </div>
            ) : filteredCourses.length === 0 ? (
              <div className="py-12 text-center text-muted-foreground text-xs">
                {t("courses.notFound")}
              </div>
            ) : (
              <CourseGrid
                className="sm:grid-cols-2 xl:grid-cols-3"
                courses={filteredCourses}
                teachers={dbTeachers}
                onOpen={setSelectedCourse}
                overlay={(c) => isStudent && <CourseStatusPill status={relation(c.id)} />}
                // an enrolled or owned course is not for sale to this student
                showPrice={(c) => !isStudent || relation(c.id) === "none"}
                meta={(c) => (
                  <RatingSummary
                    average={stats.get(c.id)?.ratingAverage ?? 0}
                    count={stats.get(c.id)?.ratingCount ?? 0}
                    className="mt-1.5"
                  />
                )}
                selected={(c) => isEditMode && selectedCourseIds.includes(c.id)}
                footer={(c) =>
                  canManage &&
                  isEditMode && (
                    <label className="flex items-center justify-center gap-2 px-3 py-2 text-2xs font-mono uppercase bg-background border border-border hover:bg-muted rounded-md cursor-pointer transition-colors">
                      <input
                        type="checkbox"
                        aria-label={t("common.selectRow", {
                          name: dynamicLabel("courses", c.title),
                        })}
                        className="size-4 rounded border-border text-foreground focus:ring-foreground cursor-pointer"
                        checked={selectedCourseIds.includes(c.id)}
                        onChange={() => handleSelectCourse(c.id)}
                      />
                      {selectedCourseIds.includes(c.id)
                        ? t("courses.selected")
                        : t("courses.select")}
                    </label>
                  )
                }
              />
            )}
          </div>
        </div>
      </div>

      {selectedCourse && (
        <CourseDetailModal
          course={selectedCourse}
          onClose={() => setSelectedCourse(null)}
          teachers={dbTeachers}
          categories={categories}
          onSaved={handleCourseSaved}
          relation={relation(selectedCourse.id)}
          onJoin={() => joinCourse(selectedCourse.id, t)}
          onLeave={() => leaveCourse(selectedCourse.id, t)}
        />
      )}

      {isModalOpen && (
        <CreateCourseModal
          teachers={dbTeachers}
          selfId={myTeacherId}
          onClose={() => setIsModalOpen(false)}
          onCreated={() => {
            setIsModalOpen(false);
            reloadCourses();
          }}
        />
      )}

      {isConfirmOpen && (
        <BulkDeleteDialog
          count={selectedCourseIds.length}
          busy={isDeleting}
          onConfirm={handleConfirmBulkDelete}
          onClose={() => setIsConfirmOpen(false)}
        />
      )}
    </>
  );
}
