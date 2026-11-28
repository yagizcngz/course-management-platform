using EdTechApi.API.Controllers;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Admin settings: system "_" keys cannot be changed manually, instructor share must be a number between 0-100
    public class SystemSettingsTests : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly AppDbContext _db;
        private readonly SystemSettingsController _controller;

        public SystemSettingsTests()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();
            _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
            _db.Database.EnsureCreated();
            _db.SystemSettings.Add(new SystemSetting { SettingKey = "_MARKER", SettingValue = "x" });
            _db.SaveChanges();
            _controller = new SystemSettingsController(_db);
        }

        public void Dispose()
        {
            _db.Dispose();
            _connection.Dispose();
        }

        private Task<IActionResult> Put(string key, string value) =>
            _controller.UpdateSetting(key, new UpdateSettingRequest { SettingValue = value });

        [Fact]
        public async Task System_keys_cannot_be_written_or_deleted()
        {
            Assert.IsType<BadRequestObjectResult>(await Put("_MARKER", "y"));
            Assert.IsType<BadRequestObjectResult>(await _controller.DeleteSetting("_MARKER"));
            Assert.Equal("x", _db.SystemSettings.AsNoTracking().Single(s => s.SettingKey == "_MARKER").SettingValue);
        }

        [Theory]
        [InlineData("150")]
        [InlineData("-1")]
        [InlineData("abc")]
        [InlineData("")]
        public async Task Teacher_share_outside_0_to_100_is_refused(string value)
        {
            Assert.IsType<BadRequestObjectResult>(await Put("TEACHER_SHARE_PERCENT", value));
            Assert.False(_db.SystemSettings.Any(s => s.SettingKey == "TEACHER_SHARE_PERCENT"));
        }

        [Fact]
        public async Task Valid_teacher_share_and_other_keys_are_saved()
        {
            Assert.IsType<OkObjectResult>(await Put("TEACHER_SHARE_PERCENT", "65"));
            Assert.IsType<OkObjectResult>(await Put("ENABLE_GUEST_HOME_POPULAR", "false"));
            Assert.Equal(2, _db.SystemSettings.Count(s => !s.SettingKey.StartsWith("_")));
        }
    }
}
