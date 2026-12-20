using Microsoft.EntityFrameworkCore;

namespace LOTA.DataAccess.Data;

public sealed class VisitorDbContext(DbContextOptions<VisitorDbContext> options) : ApplicationDbContext(options)
{
    public const string Schema = "lota_visitor";

    protected override bool IncludeLegacySeedData => false;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
    }
}
