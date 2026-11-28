using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Setting key and instructor number are unique in database; empty number (temporary during registration) is allowed. In-memory SQLite.
    public class UniqueKeyTests : SqliteTest
    {
        [Fact]
        public void Duplicate_setting_key_is_rejected()
        {
            Db.SystemSettings.AddRange(new SystemSetting { SettingKey = "K", SettingValue = "1" }, new SystemSetting { SettingKey = "K", SettingValue = "2" });
            Assert.Throws<DbUpdateException>(() => Db.SaveChanges());
        }

        [Fact]
        public void Duplicate_teacher_number_is_rejected_but_empty_ones_are_allowed()
        {
            Db.Teachers.AddRange(
                new Teacher { FirstName = "A", LastName = "A", Email = "a@test", TeacherNumber = "" },
                new Teacher { FirstName = "B", LastName = "B", Email = "b@test", TeacherNumber = "" });
            Db.SaveChanges();

            Db.Teachers.AddRange(
                new Teacher { FirstName = "C", LastName = "C", Email = "c@test", TeacherNumber = "260000001" },
                new Teacher { FirstName = "D", LastName = "D", Email = "d@test", TeacherNumber = "260000001" });
            Assert.Throws<DbUpdateException>(() => Db.SaveChanges());
        }
    }
}
