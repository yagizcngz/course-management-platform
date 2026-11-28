using EdTechApi.Business.Services;
using EdTechApi.Core.Entities;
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

        // Category by name: the one Db already tracks or stores, else a new one added to Db (saved with the next save).
        protected Category Cat(string name) =>
            Db.Categories.Local.FirstOrDefault(c => c.Name == name) ?? Db.Categories.FirstOrDefault(c => c.Name == name)
            ?? Db.Categories.Add(new Category { Name = name }).Entity;

        // Comma-separated branch names as categories (teacher branches).
        protected List<Category> Cats(string csv) =>
            csv.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(Cat).ToList();

        // The same, as saved ids (applications and branch requests store ids).
        protected List<int> Ids(string csv)
        {
            var categories = Cats(csv);
            Db.SaveChanges();
            return categories.Select(c => c.Id).ToList();
        }

        // A teacher's branches as stored, read through a fresh context ("A, B").
        protected string BranchOf(int teacherId)
        {
            using var db = NewContext();
            return CategoryLookup.Names(db.Teachers.IgnoreQueryFilters().Include(t => t.Categories).Single(t => t.Id == teacherId).Categories);
        }

        public virtual void Dispose()
        {
            Db.Dispose();
            Connection.Dispose();
            GC.SuppressFinalize(this);
        }
    }
}
