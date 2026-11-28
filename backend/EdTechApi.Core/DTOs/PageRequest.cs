namespace EdTechApi.Core.DTOs
{
    // Paging for list endpoints: ?page=1&pageSize=20 (1-based). The body stays a plain array and the X-Total-Count
    // header carries the row count before paging. Without either parameter the whole list comes back, as the frontend
    // still expects (shortcut: optional until the step-6 data layer asks for pages, then make it required).
    public record PageRequest(int Page, int PageSize)
    {
        public const int DefaultPageSize = 20;
        public const int MaxPageSize = 100;

        public int Skip => (Page - 1) * PageSize;

        // null when the caller asked for no paging; out-of-range values are clamped rather than refused
        public static PageRequest? From(int? page, int? pageSize) =>
            page == null && pageSize == null
                ? null
                : new(Math.Max(page ?? 1, 1), Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize));
    }

    public record Paged<T>(List<T> Items, int Total);
}
