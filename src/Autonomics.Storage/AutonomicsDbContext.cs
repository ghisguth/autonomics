using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>
/// EF Core mapping of the main database (<c>autonomics</c>). The schema is owned by dbmate (<c>db/migrations</c>);
/// this context maps existing tables and is never used to create or migrate them.
/// </summary>
public sealed class AutonomicsDbContext : DbContext
{
	/// <summary>Initializes a new instance of the <see cref="AutonomicsDbContext"/> class.</summary>
	/// <param name="options">The context options (provider and connection).</param>
	public AutonomicsDbContext(DbContextOptions<AutonomicsDbContext> options)
		: base(options)
	{
	}

	/// <summary>Gets the sync history.</summary>
	public DbSet<SyncRunEntity> SyncRuns => Set<SyncRunEntity>();

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		System.ArgumentNullException.ThrowIfNull(modelBuilder);

		var syncRun = modelBuilder.Entity<SyncRunEntity>();
		syncRun.ToTable("sync_runs");
		syncRun.HasKey(e => e.Id);
		syncRun.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
		syncRun.Property(e => e.Trigger).HasColumnName("trigger");
		syncRun.Property(e => e.Status).HasColumnName("status");
		syncRun.Property(e => e.StartedAt).HasColumnName("started_at");
		syncRun.Property(e => e.FinishedAt).HasColumnName("finished_at");
		syncRun.Property(e => e.AuthStatus).HasColumnName("auth_status");
		syncRun.Property(e => e.WindowFrom).HasColumnName("window_from");
		syncRun.Property(e => e.WindowTo).HasColumnName("window_to");
		syncRun.Property(e => e.DailyUpserts).HasColumnName("daily_upserts");
		syncRun.Property(e => e.ActivitiesAdded).HasColumnName("activities_added");
		syncRun.Property(e => e.Error).HasColumnName("error");
	}
}
