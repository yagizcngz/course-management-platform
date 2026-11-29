namespace EdTechApi.Core.DTOs
{
    // A login to create. Role is a UserRoles value; CategoryIds (branches) are used only for a teacher.
    public record NewAccount(string FirstName, string LastName, string Username, string Email, string Password,
        string Role, IReadOnlyList<int>? CategoryIds = null);
}
