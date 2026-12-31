using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// The documented SQLite context: every DateTimeOffset needs a converter, or the timestamp comparisons throw.
public sealed class TestDbContext(DbContextOptions<TestDbContext> options) : AuthDbContext<TestUser>(options)
{
    // Hides every user from this instance's queries, as a consumer's query filter can hide the user the package returns.
    public bool HideUsers { get; set; }

    public DbSet<TestTenant> Tenants => Set<TestTenant>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        => configurationBuilder.Properties<DateTimeOffset>().HaveConversion<DateTimeOffsetToBinaryConverter>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // A consumer's navigation that every user query includes, as an application's tenant or organisation would be.
        modelBuilder.Entity<TestUser>()
            .HasOne(user => user.Tenant)
            .WithMany(tenant => tenant.Users)
            .HasForeignKey(user => user.TenantId);

        modelBuilder.Entity<TestUser>()
            .Navigation(user => user.Tenant)
            .AutoInclude();

        modelBuilder.Entity<TestUser>().HasQueryFilter(user => !HideUsers);
    }
}
