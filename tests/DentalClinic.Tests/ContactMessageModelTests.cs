using DentalClinic.Web.Data;
using DentalClinic.Web.Models;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DentalClinic.Tests;

public sealed class ContactMessageModelTests
{
    private static ApplicationDbContext CreateUnusedContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_unit_test_db")
            .Options;
        return new ApplicationDbContext(options);
    }

    [Fact]
    public void ApplicationDbContext_HasNoPendingModelChanges()
    {
        using var db = CreateUnusedContext();

        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void ContactMessage_EntityMetadata_MatchesSchemaContract()
    {
        using var db = CreateUnusedContext();
        var entity = db.Model.FindEntityType(typeof(ContactMessage));

        Assert.NotNull(entity);
        Assert.Equal("ContactMessage", entity!.GetTableName());

        var pk = entity.FindPrimaryKey();
        Assert.NotNull(pk);
        var pkProp = Assert.Single(pk!.Properties);
        Assert.Equal(nameof(ContactMessage.ContactMessageId), pkProp.Name);
        Assert.Equal("ContactMessageID", pkProp.GetColumnName());

        Assert.False(entity.FindProperty(nameof(ContactMessage.FullName))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(ContactMessage.Email))!.IsNullable);
        Assert.False(entity.FindProperty(nameof(ContactMessage.Message))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(ContactMessage.Phone))!.IsNullable);
        Assert.True(entity.FindProperty(nameof(ContactMessage.Subject))!.IsNullable);

        var isReadProp = entity.FindProperty(nameof(ContactMessage.IsRead))!;
        Assert.False(isReadProp.IsNullable);
        Assert.Equal(false, isReadProp.GetDefaultValue());

        var createdAtProp = entity.FindProperty(nameof(ContactMessage.CreatedAt))!;
        Assert.Equal("NOW()", createdAtProp.GetDefaultValueSql());

        Assert.Contains(
            entity.GetIndexes(),
            idx => idx.Properties.Select(p => p.Name).SequenceEqual(
                new[] { nameof(ContactMessage.IsRead), nameof(ContactMessage.CreatedAt) }));
    }
}
