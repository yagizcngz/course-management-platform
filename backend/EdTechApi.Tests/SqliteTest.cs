using EdTechApi.DataAccess.Context;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace EdTechApi.Tests
{
    // One in-memory SQLite database per test: the connection keeps it alive, Db is the context under test.
    public abstract class SqliteTest : IDisposable
    {
        protected SqliteConnection Connection { get; }
        protected AppDbContext Db { get; }

        protected SqliteTest(params IInterceptor[] interceptors)
        {
            Connection = new SqliteConnection("DataSource=:memory:");
            Connection.Open();
            Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Connection).AddInterceptors(interceptors).Options);
            Db.Database.EnsureCreated();
        }

        // A second context on the same database, without Db's tracked entities or interceptors.
        protected AppDbContext NewContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(Connection).Options);

        public virtual void Dispose()
        {
            Db.Dispose();
            Connection.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
