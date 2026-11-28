namespace EdTechApi.Core.DTOs
{
    // Paging for list endpoints: ?page=1&pageSize=20 (1-based). The body stays a plain array and the X-Total-Count
    // header carries the row count before paging. The admin lists that grow (students, enrollments, teacher
    // applications, support requests) always page (Require). Courses and teachers page only when asked (From):
    // the catalogue searches and filters every course in the browser, and the course forms pick from every teacher.
    public record PageRequest(int Page, int PageSize)
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public int Skip => (Page - 1) * PageSize;

        // Page 1 when the caller sent no page; out-of-range values are clamped rather than refused.
        public static PageRequest Require(int? page, int? pageSize) => From(page ?? 1, pageSize)!;

        // null when the caller asked for no paging; out-of-range values are clamped rather than refused
        public static PageRequest? From(int? page, int? pageSize) =>
            page == null && pageSize == null
                ? null
                : new(Math.Max(page ?? 1, 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
    }

    public record Paged<T>(List<T> Items, int Total);
}
