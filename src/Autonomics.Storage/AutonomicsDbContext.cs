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

	/// <summary>Gets the raw daily Garmin payloads.</summary>
	public DbSet<GarminDailyRawEntity> GarminDailyRaw => Set<GarminDailyRawEntity>();

	/// <summary>Gets the raw Garmin activity summaries.</summary>
	public DbSet<GarminActivityRawEntity> GarminActivityRaw => Set<GarminActivityRawEntity>();

	/// <summary>Gets the raw Garmin profile payloads.</summary>
	public DbSet<GarminProfileRawEntity> GarminProfileRaw => Set<GarminProfileRawEntity>();

	/// <summary>Gets the uploaded FitIndex CSV files.</summary>
	public DbSet<FitIndexUploadEntity> FitIndexUploads => Set<FitIndexUploadEntity>();

	/// <summary>Gets the single row of tunable settings.</summary>
	public DbSet<AppSettingsEntity> AppSettings => Set<AppSettingsEntity>();

	/// <summary>Gets the versioned HR zone profiles.</summary>
	public DbSet<HrZoneProfileEntity> HrZoneProfiles => Set<HrZoneProfileEntity>();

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

		var daily = modelBuilder.Entity<GarminDailyRawEntity>();
		daily.ToTable("garmin_daily_raw");
		daily.HasKey(e => new { e.Date, e.Endpoint });
		daily.Property(e => e.Date).HasColumnName("date");
		daily.Property(e => e.Endpoint).HasColumnName("endpoint");
		daily.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
		daily.Property(e => e.FetchedAt).HasColumnName("fetched_at");
		daily.Property(e => e.Source).HasColumnName("source");

		var activity = modelBuilder.Entity<GarminActivityRawEntity>();
		activity.ToTable("garmin_activity_raw");
		activity.HasKey(e => e.ActivityId);
		activity.Property(e => e.ActivityId).HasColumnName("activity_id").ValueGeneratedNever();
		activity.Property(e => e.Meta).HasColumnName("meta").HasColumnType("jsonb");
		activity.Property(e => e.FitSha256).HasColumnName("fit_sha256");
		activity.Property(e => e.StartTimeLocal).HasColumnName("start_time_local").HasColumnType("timestamp without time zone");
		activity.Property(e => e.FetchedAt).HasColumnName("fetched_at");
		activity.Property(e => e.Source).HasColumnName("source");

		var profile = modelBuilder.Entity<GarminProfileRawEntity>();
		profile.ToTable("garmin_profile_raw");
		profile.HasKey(e => e.Kind);
		profile.Property(e => e.Kind).HasColumnName("kind").ValueGeneratedNever();
		profile.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
		profile.Property(e => e.FetchedAt).HasColumnName("fetched_at");
		profile.Property(e => e.Source).HasColumnName("source");

		var upload = modelBuilder.Entity<FitIndexUploadEntity>();
		upload.ToTable("fitindex_uploads");
		upload.HasKey(e => e.Id);
		upload.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
		upload.Property(e => e.Kind).HasColumnName("kind");
		upload.Property(e => e.Filename).HasColumnName("filename");
		upload.Property(e => e.RawCsv).HasColumnName("raw_csv");
		upload.Property(e => e.Sha256).HasColumnName("sha256");
		upload.Property(e => e.UploadedAt).HasColumnName("uploaded_at");

		var settings = modelBuilder.Entity<AppSettingsEntity>();
		settings.ToTable("app_settings");
		settings.HasKey(e => e.Id);
		settings.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
		settings.Property(e => e.Throttle).HasColumnName("throttle").HasColumnType("jsonb");
		settings.Property(e => e.RunClassification).HasColumnName("run_classification").HasColumnType("jsonb");
		settings.Property(e => e.Targets).HasColumnName("targets").HasColumnType("jsonb");
		settings.Property(e => e.UpdatedAt).HasColumnName("updated_at");

		var zones = modelBuilder.Entity<HrZoneProfileEntity>();
		zones.ToTable("hr_zone_profiles");
		zones.HasKey(e => e.Id);
		zones.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
		zones.Property(e => e.ValidFrom).HasColumnName("valid_from");
		zones.Property(e => e.MaxHrBpm).HasColumnName("max_hr_bpm");
		zones.Property(e => e.RestingHrBpm).HasColumnName("resting_hr_bpm");
		zones.Property(e => e.Z1Floor).HasColumnName("z1_floor");
		zones.Property(e => e.Z2Floor).HasColumnName("z2_floor");
		zones.Property(e => e.Z3Floor).HasColumnName("z3_floor");
		zones.Property(e => e.Z4Floor).HasColumnName("z4_floor");
		zones.Property(e => e.Z5Floor).HasColumnName("z5_floor");
		zones.Property(e => e.Method).HasColumnName("method");
		zones.Property(e => e.Note).HasColumnName("note");
	}
}
