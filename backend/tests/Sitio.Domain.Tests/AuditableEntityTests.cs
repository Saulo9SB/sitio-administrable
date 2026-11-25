using Sitio.Domain.Common;

namespace Sitio.Domain.Tests;

public class AuditableEntityTests
{
    private sealed class Nota : AuditableEntity;

    private static readonly DateTime Ahora = new(2026, 11, 24, 18, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Without_user_updated_by_is_system(string? user) =>
        Assert.Equal(AuditableEntity.SystemUser, AuditableEntity.NormalizeUser(user));

    [Fact]
    public void User_is_trimmed_and_limited_to_column_length()
    {
        Assert.Equal("ana", AuditableEntity.NormalizeUser("  ana "));
        Assert.Equal(AuditableEntity.UpdatedByMaxLength, AuditableEntity.NormalizeUser(new string('x', 150)).Length);
    }

    [Fact]
    public void MarkCreated_sets_all_audit_fields()
    {
        var nota = new Nota();

        nota.MarkCreated(Ahora, "ana");

        Assert.Equal(Ahora, nota.CreatedAt);
        Assert.Equal(Ahora, nota.UpdatedAt);
        Assert.Equal("ana", nota.UpdatedBy);
    }

    [Fact]
    public void MarkUpdated_keeps_created_at()
    {
        var nota = new Nota();
        nota.MarkCreated(Ahora, "ana");

        nota.MarkUpdated(Ahora.AddHours(1), "luis");

        Assert.Equal(Ahora, nota.CreatedAt);
        Assert.Equal(Ahora.AddHours(1), nota.UpdatedAt);
        Assert.Equal("luis", nota.UpdatedBy);
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Non_utc_dates_are_rejected(DateTimeKind kind)
    {
        var nota = new Nota();

        Assert.Throws<ArgumentException>(() => nota.MarkCreated(new DateTime(2026, 1, 1, 0, 0, 0, kind), "ana"));
    }
}
