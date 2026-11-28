import { translateBackendError } from "./errorTranslator";
import { errorBodyMessage } from "./errorBody";
// JWT decoding and role checks in one place. Backend roles: "User" (student), "Teacher", "Admin".
const ROLE_CLAIM = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

export { parseJwt, isTokenExpired } from "./jwt";
import { parseJwt } from "./jwt";

export const getToken = () =>
  typeof window === "undefined" ? null : localStorage.getItem("jwt_token");

/** Local sign-out: every key tied to the signed-in account (preferences such as theme or language stay). */
export const clearSession = () =>
  ["jwt_token", "username", "user_profile"].forEach((key) => localStorage.removeItem(key));

/** Only the token, for FormData uploads (the browser sets their Content-Type). */
export const uploadHeaders = (): Record<string, string> => {
  const token = getToken();
  return token ? { Authorization: `Bearer ${token}` } : {};
};

export const authHeaders = (): Record<string, string> => ({
  ...uploadHeaders(),
  "Content-Type": "application/json",
});

// Error message from an API response (see errorBody.ts), translated to the UI language; fallback when there is none
export const readError = async (res: Response, fallback: string) => {
  const message = errorBodyMessage(await res.text().catch(() => ""));
  return message ? translateBackendError(message) : fallback;
};

export const getRoleFromToken = (token = getToken()): string => {
  if (!token) return "";
  const payload = parseJwt(token);
  return String(payload?.[ROLE_CLAIM] || payload?.role || "");
};

export const isAdminRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "admin" || r === "superadmin";
};

export const isTeacherRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "teacher" || r === "eğitmen";
};

export const isStudentRole = (role?: string | null) => {
  const r = (role || "").toLowerCase();
  return r === "user" || r === "student" || r === "öğrenci";
};
