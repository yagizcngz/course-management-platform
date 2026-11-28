import { useTranslation } from "react-i18next";
import { createFileRoute, Outlet, useNavigate, useRouterState } from "@tanstack/react-router";
import { motion, useReducedMotion } from "motion/react";
import { useEffect, useState } from "react";
import { AppSidebar } from "../components/AppSidebar";

import { authHeaders, clearSession, isTokenExpired } from "@/lib/auth";
import { API_BASE } from "@/components/courseHelpers";
export const Route = createFileRoute("/_authenticated")({
  component: AuthenticatedLayout,
});

// Helper function that performs the check in one place and redirects to login if needed
const checkAndHandleExpiry = (navigate: ReturnType<typeof useNavigate>) => {
  const token = localStorage.getItem("jwt_token");

  if (!token || isTokenExpired(token)) {
    clearSession();
    navigate({ to: "/login", replace: true });
    return false;
  }
  return true;
};

function AuthenticatedLayout() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  // keyed on the resolved location: the pending one changes first, which remounted the
  // old page mid-navigation (on logout it refetched without a token and got 401s)
  const pathname = useRouterState({ select: (s) => s.resolvedLocation?.pathname });
  const reduceMotion = useReducedMotion();

  // "idle" -> not checked yet (initial render)
  // "authed" -> token exists and not expired, show page
  // "unauthed" -> token missing or expired, redirecting to login
  const [authState, setAuthState] = useState<"idle" | "authed" | "unauthed">("idle");

  useEffect(() => {
    // Security shield — runs only in the browser (during SSR, localStorage
    // is unavailable, so we do this check not in beforeLoad, but after component
    // mounts on the client side).

    // 1) Check immediately when Layout first mounts
    const stillValid = checkAndHandleExpiry(navigate);
    setAuthState(stillValid ? "authed" : "unauthed");
    // the API rejects a token whose account was closed (or renamed) even before it expires
    if (stillValid)
      fetch(`${API_BASE}/api/auth/me`, { headers: authHeaders() })
        .then((r) => {
          if (r.status !== 401) return;
          clearSession();
          navigate({ to: "/login", replace: true });
        })
        .catch(() => {});

    // 2) IMPORTANT: The _authenticated layout, when navigating between pages like /ogrenciler, /kurslar, /kayitlar
    // from the sidebar does NOT remount — only
    // the Outlet content changes. That is why a one-time check is not enough;
    // to also catch if the token expires while the app is open, we periodically
    // recheck (every 15 seconds).
    const intervalId = setInterval(() => {
      checkAndHandleExpiry(navigate);
    }, 15_000);

    return () => clearInterval(intervalId);
  }, [navigate]);

  // Until the check is completed or redirect occurs,
  // we never show protected content.
  if (authState !== "authed") {
    return (
      <div className="flex min-h-screen items-center justify-center bg-background">
        <div className="text-xs font-mono uppercase tracking-widest text-muted-foreground animate-pulse">
          {t("common.loading")}
        </div>
      </div>
    );
  }

  return (
    <div className="min-h-screen bg-background font-display text-foreground flex w-full">
      <AppSidebar />
      <main className="flex-1 flex flex-col min-w-0">
        {/* keyed on the path so each page fades in; no exit animation to keep navigation instant */}
        <motion.div
          key={pathname}
          className="flex flex-1 flex-col min-w-0"
          initial={reduceMotion ? false : { opacity: 0, y: 8 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: 0.45, ease: [0.16, 1, 0.3, 1] }}
        >
          <Outlet />
        </motion.div>
      </main>
    </div>
  );
}
