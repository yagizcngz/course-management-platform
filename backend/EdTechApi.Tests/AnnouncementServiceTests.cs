using EdTechApi.Business.Services;

namespace EdTechApi.Tests
{
    // Announcements: newest first, removing hides one (the row stays), removing twice reports not found.
    public class AnnouncementServiceTests : SqliteTest
    {
        private readonly AnnouncementService _announcements;

        public AnnouncementServiceTests() => _announcements = new AnnouncementService(Db);

        [Fact]
        public async Task Added_announcements_are_listed_newest_first()
        {
            var first = await _announcements.AddAnnouncementAsync("Bakım", "Pazar 02:00");
            await Task.Delay(10);
            var second = await _announcements.AddAnnouncementAsync("Yeni kurs", "Gitar");

            var titles = (await _announcements.GetActiveAnnouncementsAsync()).Select(a => a.Title).ToArray();

            Assert.Equal(new[] { "Yeni kurs", "Bakım" }, titles);
            Assert.True(second.Id > first.Id);
            Assert.Equal("Pazar 02:00", first.Content);
        }

        [Fact]
        public async Task Removing_hides_the_announcement_once()
        {
            var added = await _announcements.AddAnnouncementAsync("Bakım", "Pazar 02:00");

            Assert.True(await _announcements.RemoveAnnouncementAsync(added.Id));
            Assert.False(await _announcements.RemoveAnnouncementAsync(added.Id));
            Assert.False(await _announcements.RemoveAnnouncementAsync(9999));

            Assert.Empty(await _announcements.GetActiveAnnouncementsAsync());
            Assert.False(NewContext().Announcements.Single().IsActive);
        }
    }
}
