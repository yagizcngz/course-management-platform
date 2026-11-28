namespace EdTechApi.Core.Constants
{
    // Student and teacher numbers: two-digit year + the row id padded to 7 digits (9 digits, e.g. 260000042).
    public static class MemberNumber
    {
        public static string For(int id) => DateTime.UtcNow.ToString("yy") + id.ToString().PadLeft(7, '0');
    }
}
