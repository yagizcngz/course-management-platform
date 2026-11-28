namespace EdTechApi.Core.DTOs
{
    // Raw counts behind the profile badges; the badge rules live in the UI (frontend lib/badges.ts).

    // LessonDays: UTC days with a completed lesson (streaks); WatchedSeconds: known lengths of completed lessons
    public record LearningStats(int CompletedLessons, List<string> LessonDays, int WatchedSeconds, int RatingsGiven,
        List<LearningCourse> Courses);

    // StartedAt: first completed lesson (speed badge); CompletedAt from the permanent CourseCompletion record
    public record LearningCourse(int CourseId, string Category, string Title, string? ImageUrl, int Percent,
        DateTime? StartedAt, DateTime? CompletedAt, string? Level = null);

    // Sales: earnings minus refund clawbacks; TopRatedCourses: at least 5 ratings averaging 4.5 or more
    public record TeachingStats(DateTime JoinedAt, int Courses, int Students, int Lessons, int Fields, int Sales, int Graduates,
        int RatingsReceived, int TopRatedCourses, int ContentSeconds);

    // Threads: dates of threads started; Joined: first reply to each thread someone else started; Likes from others
    public record SocialStats(List<DateTime> Threads, List<DateTime> Joined, int Friends, int Likes);
}
