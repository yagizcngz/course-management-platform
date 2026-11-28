using EdTechApi.API.Controllers;
using EdTechApi.Business.Interfaces;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace EdTechApi.Tests
{
    public class SupportRequestTests : SqliteTest
    {
        private sealed class NoEmail : IEmailService
        {
            public Task SendEmailAsync(string toEmail, string subject, string body) => Task.CompletedTask;
        }

        private SupportRequestsController Support() => new(Db, new NoEmail(), NullLogger<SupportRequestsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        private static SupportRequestsController.CreateSupportRequestDto Guest(string email) =>
            new() { Name = "Misafir", Email = email, Message = "Giriş yapamıyorum." };

        [Fact]
        public async Task Guest_ticket_needs_a_real_email_address()
        {
            Assert.IsType<BadRequestObjectResult>(await Support().CreateSupportRequest(Guest("not an address")));
            Assert.Equal(0, await Db.SupportRequests.CountAsync());

            Assert.IsNotType<BadRequestObjectResult>(await Support().CreateSupportRequest(Guest("guest@test.example")));
            Assert.Equal(1, await Db.SupportRequests.CountAsync());
        }

        [Fact]
        public async Task Blank_or_overlong_reply_is_refused_and_the_ticket_stays_open()
        {
            await Support().CreateSupportRequest(Guest("guest@test.example"));
            var id = (await Db.SupportRequests.SingleAsync()).Id;

            Assert.IsType<BadRequestObjectResult>(await Support().ReplyToRequest(id, new() { ReplyMessage = "   " }));
            Assert.IsType<BadRequestObjectResult>(await Support().ReplyToRequest(id, new() { ReplyMessage = new string('a', 4001) }));
            Assert.False((await Db.SupportRequests.AsNoTracking().SingleAsync()).IsResolved);

            Assert.IsType<OkObjectResult>(await Support().ReplyToRequest(id, new() { ReplyMessage = " Şifreni sıfırlayabilirsin. " }));
            Assert.Equal("Şifreni sıfırlayabilirsin.", (await Db.SupportRequests.AsNoTracking().SingleAsync()).ReplyMessage);
        }

        [Fact]
        public async Task Clearing_hides_only_resolved_tickets()
        {
            await Support().CreateSupportRequest(Guest("a@test.example"));
            await Support().CreateSupportRequest(Guest("b@test.example"));
            var first = await Db.SupportRequests.OrderBy(r => r.Id).FirstAsync();
            first.IsResolved = true;
            await Db.SaveChangesAsync();

            await Support().ClearResolvedRequests();

            var hidden = await NewContext().SupportRequests.OrderBy(r => r.Id).Select(r => r.IsDeletedByAdmin).ToArrayAsync();
            Assert.Equal(new[] { true, false }, hidden);
        }
    }
}
