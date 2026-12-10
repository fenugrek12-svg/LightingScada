using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ScadaWebUI.Data;

public class ApplicationDbContext : IdentityDbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<SensorSample> SensorSamples => Set<SensorSample>();
    public DbSet<LoginEvent> LoginEvents => Set<LoginEvent>();
    public DbSet<AlarmEvent> AlarmEvents => Set<AlarmEvent>();
    public DbSet<OperatorAction> OperatorActions => Set<OperatorAction>();
    public DbSet<ControlSettingsRecord> ControlSettings => Set<ControlSettingsRecord>();
    public DbSet<AlarmLimit> AlarmLimits => Set<AlarmLimit>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<SensorSample>(e =>
        {
            e.Property(s => s.Topic).HasMaxLength(200);
            e.Property(s => s.Unit).HasMaxLength(20);
            e.Property(s => s.SavedBy).HasMaxLength(256);
            e.HasIndex(s => new { s.Topic, s.MeasuredAtUtc });
            e.HasIndex(s => s.MeasuredAtUtc);
        });

        builder.Entity<AlarmEvent>(e =>
        {
            e.Property(a => a.AlarmKey).HasMaxLength(200);
            e.HasIndex(a => a.TimeUtc);
        });

        builder.Entity<OperatorAction>(e =>
        {
            e.Property(a => a.UserName).HasMaxLength(256);
            e.Property(a => a.Category).HasMaxLength(50);
            e.HasIndex(a => a.TimeUtc);
        });

        builder.Entity<AlarmLimit>(e =>
        {
            e.Property(a => a.Topic).HasMaxLength(200);
            e.HasIndex(a => a.Topic).IsUnique();
        });
    }
}
