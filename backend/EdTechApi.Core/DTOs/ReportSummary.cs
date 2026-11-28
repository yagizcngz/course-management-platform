namespace EdTechApi.Core.DTOs
{
    // Admin reports page: every total is counted in SQL, so the page no longer downloads the full lists to add them up.
    // Months are calendar months in the time zone the page sends (?tz=, UTC otherwise); "30 days" windows end now.
    public record ReportSummary(
        int Students, int Teachers, int Courses,
        int DeletedStudents, int DeletedTeachers, int DeletedCourses, int DeletedEnrollments,
        int NewStudentsThisMonth, int NewStudentsLastMonth,
        int EnrollmentsLast30Days, int EnrollmentsPrevious30Days,
        List<MonthlyCount> MonthlyEnrollments,
        List<RecentStudent> RecentStudents);

    public record MonthlyCount(int Year, int Month, int Count);

    // Courses are the titles of the student's current enrollments; LastEnrolledAt is null when there are none.
    public record RecentStudent(int Id, string FirstName, string LastName, string Email, DateTime CreatedAt,
        List<string> Courses, DateTime? LastEnrolledAt);
}
