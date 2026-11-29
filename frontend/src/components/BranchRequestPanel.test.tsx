import { expect, test } from "vitest";
import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { BranchRequestPanel } from "./BranchRequestPanel";
import { renderPage, stubApi } from "@/test/routes";

// the request names branches by category id; names only label the checkboxes
test("a branch change request sends category ids", async () => {
  const api = stubApi({
    "/api/categories": [
      { id: 3, name: "Genel", description: null, subCategories: [] },
      { id: 8, name: "Müzik", description: null, subCategories: [] },
    ],
    "/api/teachers/me/branch-request": null,
  });
  renderPage(() => <BranchRequestPanel current={["Genel"]} categories={["Genel", "Müzik"]} />);

  await userEvent.click(screen.getAllByRole("checkbox")[1]);
  await waitFor(() =>
    expect(api).toHaveBeenCalledWith(expect.stringContaining("/api/categories"), expect.anything()),
  );
  await userEvent.click(screen.getByRole("button", { name: "Send for approval" }));

  const post = api.mock.calls.find(([, init]) => init?.method === "POST");
  expect(JSON.parse(String(post![1]!.body))).toEqual({ categoryIds: [3, 8] });
});
