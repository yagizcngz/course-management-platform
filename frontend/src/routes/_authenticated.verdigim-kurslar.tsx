import { useState } from "react";
import { useTranslation } from "react-i18next";
import { createFileRoute } from "@tanstack/react-router";
import { useQuery, useQueryClient } from "@tanstack/react-query";
import { toast } from "sonner";
import { Plus } from "lucide-react";
import { PageHeader } from "@/components/PageHeader";
import { Button } from "@/components/ui/button";
import { CourseDetailModal } from "@/components/CourseDetailModal";
import { CreateCourseModal } from "@/components/CreateCourseModal";
import { CourseGrid } from "@/components/CourseGrid";
import { TeachingRequestCard } from "@/components/TeachingRequestCard";
import { teacherOnly } from "@/hooks/useAdminGuard";
import { getJson, useCategories, useTaughtCourses, useTeachers } from "@/hooks/queries";
import { API_BASE, type Course, type TeachingRequest } from "@/lib/api";
import { authHeaders } from "@/lib/auth";
import { pillButton } from "@/lib/utils";

export const Route = createFileRoute("/_authenticated/verdigim-kurslar")({
  component: teacherOnly(TaughtCoursesPage),
});

const emptyBox = "text-center py-12 bg-card border rounded-lg shadow-sm text-muted-foreground";

function TaughtCoursesPage() {
  const { t } = useTranslation();
  const queryClient = useQueryClient();
  // the API answers with the signed-in teacher's own courses and requests
  const courses = useTaughtCourses();
  const requests = useQuery({
    queryKey: ["/api/teachingrequests/my-requests"],
    queryFn: () => getJson<TeachingRequest[]>("/api/teachingrequests/my-requests"),
  });
  const { data: teachers = [] } = useTeachers();
  const { names: categories } = useCategories();
  const [creating, setCreating] = useState(false);
  const [selected, setSelected] = useState<Course | null>(null);

  const refresh = () => {
    queryClient.invalidateQueries({ queryKey: ["/api/teachers/me/courses"] });
    queryClient.invalidateQueries({ queryKey: ["/api/teachingrequests/my-requests"] });
  };

  const cancelRequest = async (requestId: number) => {
    try {
      const res = await fetch(`${API_BASE}/api/teachingrequests/${requestId}`, {
        method: "DELETE",
        headers: authHeaders(),
      });
      if (!res.ok) return void toast.error(t("requests.cancelFailed"));
      toast.success(t("requests.cancelSuccess"));
      refresh();
    } catch {
      toast.error(t("requests.serverError"));
    }
  };

  return (
    <>
      <PageHeader
        crumb={t("sidebar.taughtCourses")}
        action={
          <Button onClick={() => setCreating(true)} className={pillButton.primary}>
            <Plus className="size-4" /> {t("courses.newCourse")}
          </Button>
        }
      />

      <div className="p-4 md:p-8 animate-reveal space-y-12">
        <section>
          <h2 className="text-xl font-bold mb-6">{t("sidebar.taughtCourses")}</h2>
          {courses.isPending ? (
            <p className="text-muted-foreground">{t("common.loading")}</p>
          ) : courses.isError ? (
            <p role="alert" className={emptyBox}>
              {courses.error.message}
            </p>
          ) : courses.data.length === 0 ? (
            <p className={emptyBox}>{t("courses.noTaughtCourses")}</p>
          ) : (
            <CourseGrid courses={courses.data} teachers={teachers} onOpen={setSelected} />
          )}
        </section>

        <section>
          <h2 className="text-xl font-bold mb-6">{t("courses.myTeachingRequests")}</h2>
          {requests.isPending ? (
            <p className="text-muted-foreground">{t("common.loading")}</p>
          ) : requests.isError ? (
            <p role="alert" className={emptyBox}>
              {requests.error.message}
            </p>
          ) : !requests.data.length ? (
            <p className={emptyBox}>{t("courses.noTeachingRequests")}</p>
          ) : (
            <ul className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-3 xl:grid-cols-4 gap-6">
              {requests.data.map((r) => (
                <li key={r.id}>
                  <TeachingRequestCard request={r} onCancel={() => cancelRequest(r.id)} />
                </li>
              ))}
            </ul>
          )}
        </section>
      </div>

      {creating && (
        <CreateCourseModal
          onClose={() => setCreating(false)}
          onCreated={() => {
            setCreating(false);
            refresh();
          }}
        />
      )}

      {selected && (
        <CourseDetailModal
          course={selected}
          onClose={() => setSelected(null)}
          teachers={teachers}
          categories={categories}
          onSaved={() => {
            setSelected(null);
            refresh();
          }}
        />
      )}
    </>
  );
}
