import { createElement, useEffect, useState, type ComponentType } from "react";
import { useNavigate } from "@tanstack/react-router";
import { getRoleFromToken, getToken, isAdminRole, isTeacherRole } from "@/lib/auth";

// Redirects users with mismatched roles to home page and unauthenticated users to login.
// Returns true when check passes; initial render is false since token can only be read in browser.
export function useRoleGuard(allowed: (role: string) => boolean) {
  const navigate = useNavigate();
  const [ok, setOk] = useState(false);

  useEffect(() => {
    if (!getToken()) {
      navigate({ to: "/login", replace: true });
      return;
    }
    if (!allowed(getRoleFromToken())) {
      navigate({ to: "/", replace: true });
      return;
    }
    setOk(true);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [navigate]);

  return ok;
}

export const useAdminGuard = () => useRoleGuard(isAdminRole);

// Does not mount page until role check passes; this ensures data requests
// for the page are never sent for unauthorized users (previously received 403 before redirect).
function withRoleGuard<P extends object>(
  Page: ComponentType<P>,
  allowed: (role: string) => boolean,
) {
  return function Guarded(props: P) {
    return useRoleGuard(allowed) ? createElement(Page, props) : null;
  };
}

export const adminOnly = <P extends object>(Page: ComponentType<P>) =>
  withRoleGuard(Page, isAdminRole);
/** Students and teachers: the roles that hold a wallet. */
export const participantOnly = <P extends object>(Page: ComponentType<P>) =>
  withRoleGuard(Page, (role) => !isAdminRole(role));
export const teacherOnly = <P extends object>(Page: ComponentType<P>) =>
  withRoleGuard(Page, isTeacherRole);
