import { expect, test } from "vitest";
import { render, screen } from "@testing-library/react";
import i18n from "@/i18n";
import { API_BASE } from "@/lib/api";
import { PersonProfileModal } from "./PersonProfileModal";
import { teacher } from "@/test/fixtures";

// the stored upload path is relative to the API; the modal used it as is, so the photo did not load
test("a relative profile photo is loaded from the API", () => {
  render(
    <PersonProfileModal
      kind="teacher"
      person={teacher({ profilePictureUrl: "/uploads/avatars/7.png" })}
      onClose={() => {}}
      onSaved={() => {}}
    />,
  );
  expect(screen.getByAltText(i18n.t("profile.photoAlt")).getAttribute("src")).toBe(
    `${API_BASE}/uploads/avatars/7.png`,
  );
});
