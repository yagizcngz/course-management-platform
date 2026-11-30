import { getToken } from "@/lib/auth";
import { isTokenExpired } from "@/lib/jwt";
import { createFileRoute, useNavigate } from "@tanstack/react-router";
import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { ReactLenis, useLenis } from "lenis/react";
import "lenis/dist/lenis.css";
import { API_BASE } from "@/lib/api";
import { GuestCourseModal, PublicPage } from "../components/PublicPage";
import { courseRank } from "../components/landing/catalog";
import { rankBy } from "@/lib/search";
import {
  type GuestStats,
  type LandingCourse,
  type LandingProps,
} from "../components/landing/shared";
import { getJson, usePublicCatalog } from "@/hooks/usePublicCatalog";
import { VariantAtelier } from "../components/landing/VariantAtelier";

export const Route = createFileRoute("/")({
  component: GuestHomepage,
});

function GuestHomepage() {
  return (
    <ReactLenis root options={{ lerp: 0.12 }}>
      <Landing />
    </ReactLenis>
  );
}

function Landing() {
  const navigate = useNavigate();
  const lenis = useLenis();
  const {
    courses,
    coursesFailed,
    categories,
    teachers,
    teachersFailed,
    outline,
    label,
    describe,
    extra,
  } = usePublicCatalog();
  const [stats, setStats] = useState<GuestStats | null>(null);
  const [popular, setPopular] = useState<LandingCourse[]>([]);
  const [query, setQuery] = useState("");
  const [category, setCategory] = useState<string | null>(null);
  const [selected, setSelected] = useState<LandingCourse | null>(null);

  useEffect(() => {
    // an expired token would bounce through /dashboard to /login instead of showing this page
    const token = getToken();
    if (token && !isTokenExpired(token)) {
      navigate({ to: "/dashboard", replace: true });
      return;
    }
    getJson<GuestStats>(`${API_BASE}/api/Dashboard/GuestStats`).then(setStats);
    getJson<LandingCourse[]>(`${API_BASE}/api/Courses/popular?count=4`).then((data) =>
      setPopular(Array.isArray(data) ? data : []),
    );
  }, [navigate]);

  // a link from another page (/#courses) arrives before its section has data to render;
  // scroll to it once it exists
  const hashDone = useRef(false);
  useEffect(() => {
    const id = window.location.hash.slice(1);
    const el = id ? document.getElementById(id) : null;
    if (hashDone.current || !el) return;
    hashDone.current = true;
    if (lenis) lenis.scrollTo(el, { offset: -64 });
    else el.scrollIntoView();
  }, [courses, teachers, lenis]);

  // the catalogue is small, so search runs in the browser: instant, and it also
  // matches translated titles, category names and instructors the API search skips
  const filtering = query.trim() !== "" || category !== null;
  const matches = useMemo(
    () =>
      filtering && courses
        ? rankBy(
            courses.filter((c) => !category || c.category === category),
            (c) => courseRank(c, query, label, extra(c)),
          )
        : null,
    [filtering, courses, category, query, label, extra],
  );
  const matchIds = useMemo(() => (matches ? new Set(matches.map((c) => c.id)) : null), [matches]);
  // when the popular endpoint fails, the first courses stand in
  const popularList = popular.length ? popular : (courses ?? []).slice(0, 4);
  const listMode: LandingProps["listMode"] = matches ? "results" : "popular";
  const list = matches ?? popularList;

  const scrollToCourses = () => {
    const el = document.getElementById("courses");
    if (!el) return;
    // Lenis owns the scroll position; a native smooth scroll would fight its easing
    if (lenis) lenis.scrollTo(el, { offset: -72 });
    else el.scrollIntoView({ behavior: "smooth", block: "start" });
  };

  const props: LandingProps = {
    courses,
    coursesFailed,
    categories,
    teachers,
    teachersFailed,
    stats,
    list,
    listMode,
    matches,
    matchIds,
    query,
    setQuery,
    category,
    setCategory,
    onSubmit: (e: FormEvent) => {
      e.preventDefault();
      scrollToCourses();
    },
    scrollToCourses,
    onClear: () => {
      setQuery("");
      setCategory(null);
    },
    onOpen: setSelected,
    label,
    describe,
    outline,
  };

  return (
    <PublicPage>
      <VariantAtelier {...props} />
      <GuestCourseModal course={selected} teachers={teachers} onClose={() => setSelected(null)} />
    </PublicPage>
  );
}
