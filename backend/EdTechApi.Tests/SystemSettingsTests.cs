using EdTechApi.API.Controllers;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Admin settings: system "_" keys cannot be changed manually, instructor share must be a number between 0-100
    public class SystemSettingsTests : SqliteTest
    {
        private readonly SystemSettingsController _controller;

        public SystemSettingsTests()
        {
            Db.SystemSettings.Add(new SystemSetting { SettingKey = "_MARKER", SettingValue = "x" });
            Db.SaveChanges();
            _controller = new SystemSettingsController(Db);
        }

        private Task<IActionResult> Put(string key, string value) =>
            _controller.UpdateSetting(key, new UpdateSettingRequest { SettingValue = value });

        [Fact]
        public async Task System_keys_cannot_be_written_or_deleted()
        {
            Assert.IsType<BadRequestObjectResult>(await Put("_MARKER", "y"));
            Assert.IsType<BadRequestObjectResult>(await _controller.DeleteSetting("_MARKER"));
            Assert.Equal("x", Db.SystemSettings.AsNoTracking().Single(s => s.SettingKey == "_MARKER").SettingValue);
        }

        [Fact]
        public async Task System_keys_are_hidden_from_a_single_lookup_too()
        {
            Assert.IsType<NotFoundResult>(await _controller.GetSetting("_MARKER"));
        }

        [Theory]
        [InlineData("150")]
        [InlineData("-1")]
        [InlineData("abc")]
        [InlineData("")]
        public async Task Teacher_share_outside_0_to_100_is_refused(string value)
        {
            Assert.IsType<BadRequestObjectResult>(await Put("TEACHER_SHARE_PERCENT", value));
            Assert.False(Db.SystemSettings.Any(s => s.SettingKey == "TEACHER_SHARE_PERCENT"));
        }

        [Fact]
        public async Task Valid_teacher_share_and_other_keys_are_saved()
        {
            Assert.IsType<OkObjectResult>(await Put("TEACHER_SHARE_PERCENT", "65"));
            Assert.IsType<OkObjectResult>(await Put("ENABLE_GUEST_HOME_POPULAR", "false"));
            Assert.Equal(2, Db.SystemSettings.Count(s => !s.SettingKey.StartsWith("_")));
        }
    }
}
