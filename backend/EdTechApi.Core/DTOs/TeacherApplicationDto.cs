namespace EdTechApi.Core.DTOs
{
    public record TeacherApplicationDto(int Id, int UserId, string Username, string FullName, string? Email, string Branch,
        string AboutMe, string Status, DateTime CreatedAt);
}
