namespace EdTechApi.Core.Constants
{
    public static class LessonDuration
    {
        // a length outside 1 second - 6 hours is a measurement error and is not saved
        public static int? Valid(int? seconds) => seconds is > 0 and <= 6 * 3600 ? seconds : null;
    }
}
