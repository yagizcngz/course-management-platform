namespace EdTechApi.Core.Constants
{
    // Values stored in User.Role. Older rows may differ in case ("superadmin", "student"), so the checks ignore it.
    public static class UserRoles
    {
        public const string Student = "User";
        public const string Teacher = "Teacher";
        public const string Admin = "Admin";
        public const string SuperAdmin = "SuperAdmin";
        public const string Deleted = "Deleted"; // closed account (AccountRetirement)

        public static bool IsAdmin(string? role) => Is(role, Admin) || Is(role, SuperAdmin);
        public static bool IsTeacher(string? role) => Is(role, Teacher);

        // Students and teachers enroll, buy courses and use the wallet; admins do not.
        public static bool IsParticipant(string? role) => Is(role, Student) || Is(role, "Student") || IsTeacher(role);

        private static bool Is(string? role, string name) => string.Equals(role, name, StringComparison.OrdinalIgnoreCase);
    }
}
