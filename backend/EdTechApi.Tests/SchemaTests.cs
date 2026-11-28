using EdTechApi.Business.ValidationRules;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Tests
{
    // Column limits and lookup indexes that SQL Server enforces; the API rules keep inputs inside them.
    public class SchemaTests : SqliteTest
    {
        private int? MaxLength<T>(string property) => Db.Model.FindEntityType(typeof(T))!.FindProperty(property)!.GetMaxLength();

        [Fact]
        public void Text_columns_that_are_sorted_or_indexed_have_a_length()
        {
            Assert.Equal(200, MaxLength<Course>(nameof(Course.Title)));
            Assert.Equal(100, MaxLength<Category>(nameof(Category.Name)));
            Assert.False(new CategoryRequestValidator().Validate(new CategoryRequest { Name = new string('a', 101) }).IsValid);
            Assert.Equal(16, MaxLength<Enrollment>(nameof(Enrollment.Status)));
            Assert.Equal(64, MaxLength<User>(nameof(User.Username)));
            Assert.Equal(254, MaxLength<User>(nameof(User.Email)));
            Assert.Equal(254, MaxLength<Student>(nameof(Student.Email)));
            Assert.Equal(254, MaxLength<Teacher>(nameof(Teacher.Email)));
        }

        [Fact]
        public void Wallet_transactions_are_indexed_by_course()
        {
            var indexes = Db.Model.FindEntityType(typeof(WalletTransaction))!.GetIndexes();
            Assert.Contains(indexes, i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { nameof(WalletTransaction.CourseId) }));
        }

        [Fact]
        public void An_address_longer_than_the_column_is_refused()
        {
            string Address(int length) => new string('a', 64) + "@" + new string('b', length - 69) + ".com";
            Assert.True(EmailRule.IsValid(Address(254)));
            Assert.False(EmailRule.IsValid(Address(255)));
        }
    }
}
