using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EdTechApi.DataAccess.Migrations
{
    /// <summary>
    /// Step 4 data model: categories referenced by id (Courses.CategoryId, TeacherCategories join table, id lists on
    /// applications and branch requests), Courses.Instructor dropped, enrollment status codes, column lengths and the
    /// wallet course index. Existing rows are moved, not lost: every category name still in use gets a category row.
    /// </summary>
    public partial class CategoryReferencesAndColumnLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Every name used as a course category or branch becomes a category if it is not one yet
            //    (old rows may predate the category list); a blank course category becomes "Genel".
            migrationBuilder.Sql(@"
UPDATE Courses SET Category = N'Genel' WHERE LTRIM(RTRIM(Category)) = N'';
INSERT INTO Categories (Name)
SELECT DISTINCT n.Name FROM (
    SELECT LTRIM(RTRIM(Category)) AS Name FROM Courses
    UNION SELECT LTRIM(RTRIM(s.value)) FROM Teachers CROSS APPLY STRING_SPLIT(Branch, N',') s
    UNION SELECT LTRIM(RTRIM(s.value)) FROM TeacherApplications CROSS APPLY STRING_SPLIT(Branch, N',') s
    UNION SELECT LTRIM(RTRIM(s.value)) FROM BranchChangeRequests CROSS APPLY STRING_SPLIT(RequestedBranch, N',') s
    UNION SELECT LTRIM(RTRIM(s.value)) FROM BranchChangeRequests CROSS APPLY STRING_SPLIT(CurrentBranch, N',') s
) n
WHERE n.Name <> N'' AND NOT EXISTS (SELECT 1 FROM Categories c WHERE c.Name = n.Name);");

            // 2. Courses.CategoryId (the lowest id wins if two categories share a name)
            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Courses",
                type: "int",
                nullable: false,
                defaultValue: 0);
            migrationBuilder.Sql(@"
UPDATE Courses SET CategoryId = (SELECT MIN(c.Id) FROM Categories c WHERE c.Name = LTRIM(RTRIM(Courses.Category)));");

            // 3. Teacher branches into the join table
            migrationBuilder.CreateTable(
                name: "TeacherCategories",
                columns: table => new
                {
                    CategoryId = table.Column<int>(type: "int", nullable: false),
                    TeacherId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TeacherCategories", x => new { x.CategoryId, x.TeacherId });
                    table.ForeignKey(
                        name: "FK_TeacherCategories_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TeacherCategories_Teachers_TeacherId",
                        column: x => x.TeacherId,
                        principalTable: "Teachers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });
            migrationBuilder.Sql(@"
INSERT INTO TeacherCategories (CategoryId, TeacherId)
SELECT DISTINCT (SELECT MIN(c.Id) FROM Categories c WHERE c.Name = LTRIM(RTRIM(s.value))), t.Id
FROM Teachers t CROSS APPLY STRING_SPLIT(t.Branch, N',') s
WHERE LTRIM(RTRIM(s.value)) <> N'';");

            // 4. Branch lists on applications and branch requests become JSON id lists
            migrationBuilder.AddColumn<string>(
                name: "CategoryIds",
                table: "TeacherApplications",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "[]");
            migrationBuilder.AddColumn<string>(
                name: "CurrentCategoryIds",
                table: "BranchChangeRequests",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "[]");
            migrationBuilder.AddColumn<string>(
                name: "RequestedCategoryIds",
                table: "BranchChangeRequests",
                type: "nvarchar(400)",
                maxLength: 400,
                nullable: false,
                defaultValue: "[]");
            migrationBuilder.Sql(IdList("TeacherApplications", "CategoryIds", "Branch"));
            migrationBuilder.Sql(IdList("BranchChangeRequests", "CurrentCategoryIds", "CurrentBranch"));
            migrationBuilder.Sql(IdList("BranchChangeRequests", "RequestedCategoryIds", "RequestedBranch"));

            // 5. Enrollment status: Turkish display text becomes a code
            migrationBuilder.Sql(@"
UPDATE Enrollments SET Status = N'InProgress' WHERE Status = N'Devam Ediyor';
UPDATE Enrollments SET Status = N'Completed' WHERE Status = N'Tamamlandı';");

            // 6. The name columns go; the teacher's name now comes from the teacher row
            migrationBuilder.DropColumn(name: "Branch", table: "Teachers");
            migrationBuilder.DropColumn(name: "Branch", table: "TeacherApplications");
            migrationBuilder.DropColumn(name: "Category", table: "Courses");
            migrationBuilder.DropColumn(name: "Instructor", table: "Courses");
            migrationBuilder.DropColumn(name: "CurrentBranch", table: "BranchChangeRequests");
            migrationBuilder.DropColumn(name: "RequestedBranch", table: "BranchChangeRequests");

            // 7. Column lengths
            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
            migrationBuilder.AlterColumn<string>(
                name: "Username",
                table: "Users",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Teachers",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Students",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Enrollments",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");
            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Courses",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            // 8. Indexes and the course category key
            migrationBuilder.CreateIndex(
                name: "IX_WalletTransactions_CourseId",
                table: "WalletTransactions",
                column: "CourseId");
            migrationBuilder.CreateIndex(
                name: "IX_Courses_CategoryId",
                table: "Courses",
                column: "CategoryId");
            migrationBuilder.CreateIndex(
                name: "IX_TeacherCategories_TeacherId",
                table: "TeacherCategories",
                column: "TeacherId");
            migrationBuilder.AddForeignKey(
                name: "FK_Courses_Categories_CategoryId",
                table: "Courses",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(name: "FK_Courses_Categories_CategoryId", table: "Courses");
            migrationBuilder.DropIndex(name: "IX_WalletTransactions_CourseId", table: "WalletTransactions");
            migrationBuilder.DropIndex(name: "IX_Courses_CategoryId", table: "Courses");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Categories",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
            migrationBuilder.AlterColumn<string>(
                name: "Username",
                table: "Users",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(64)",
                oldMaxLength: 64);
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254);
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Teachers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254);
            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Students",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254);
            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Enrollments",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(16)",
                oldMaxLength: 16);
            migrationBuilder.AlterColumn<string>(
                name: "Title",
                table: "Courses",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            // the name columns come back filled from the ids
            migrationBuilder.AddColumn<string>(name: "Branch", table: "Teachers", type: "nvarchar(max)", nullable: true);
            migrationBuilder.AddColumn<string>(name: "Branch", table: "TeacherApplications", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "Category", table: "Courses", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "Instructor", table: "Courses", type: "nvarchar(max)", nullable: false, defaultValue: "");
            migrationBuilder.AddColumn<string>(name: "CurrentBranch", table: "BranchChangeRequests", type: "nvarchar(400)", maxLength: 400, nullable: true);
            migrationBuilder.AddColumn<string>(name: "RequestedBranch", table: "BranchChangeRequests", type: "nvarchar(400)", maxLength: 400, nullable: false, defaultValue: "");
            migrationBuilder.Sql(@"
UPDATE Courses SET Category = (SELECT c.Name FROM Categories c WHERE c.Id = Courses.CategoryId),
    Instructor = ISNULL((SELECT LTRIM(RTRIM(t.FirstName + N' ' + t.LastName)) FROM Teachers t WHERE t.Id = Courses.TeacherId), N'');
UPDATE Teachers SET Branch = (SELECT STRING_AGG(c.Name, N', ') FROM TeacherCategories tc JOIN Categories c ON c.Id = tc.CategoryId
    WHERE tc.TeacherId = Teachers.Id);
UPDATE TeacherApplications SET Branch = ISNULL((SELECT STRING_AGG(c.Name, N', ') FROM OPENJSON(CategoryIds) j
    JOIN Categories c ON c.Id = CAST(j.value AS int)), N'');
UPDATE BranchChangeRequests SET
    CurrentBranch = (SELECT STRING_AGG(c.Name, N', ') FROM OPENJSON(CurrentCategoryIds) j JOIN Categories c ON c.Id = CAST(j.value AS int)),
    RequestedBranch = ISNULL((SELECT STRING_AGG(c.Name, N', ') FROM OPENJSON(RequestedCategoryIds) j
        JOIN Categories c ON c.Id = CAST(j.value AS int)), N'');
UPDATE Enrollments SET Status = N'Devam Ediyor' WHERE Status = N'InProgress';
UPDATE Enrollments SET Status = N'Tamamlandı' WHERE Status = N'Completed';");

            migrationBuilder.DropTable(name: "TeacherCategories");
            migrationBuilder.DropColumn(name: "CategoryIds", table: "TeacherApplications");
            migrationBuilder.DropColumn(name: "CategoryId", table: "Courses");
            migrationBuilder.DropColumn(name: "CurrentCategoryIds", table: "BranchChangeRequests");
            migrationBuilder.DropColumn(name: "RequestedCategoryIds", table: "BranchChangeRequests");
        }

        // "[1,4]" from a comma-separated name list (each category once, by id); step 1 made every name a category
        private static string IdList(string table, string idColumn, string nameColumn) => $@"
UPDATE r SET {idColumn} = N'[' + ISNULL((
    SELECT STRING_AGG(CAST(x.Id AS nvarchar(12)), N',') WITHIN GROUP (ORDER BY x.Id)
    FROM (SELECT DISTINCT (SELECT MIN(c.Id) FROM Categories c WHERE c.Name = LTRIM(RTRIM(s.value))) AS Id
          FROM STRING_SPLIT(r.{nameColumn}, N',') s
          WHERE LTRIM(RTRIM(s.value)) <> N'') x
    WHERE x.Id IS NOT NULL), N'') + N']'
FROM {table} r;";
    }
}
