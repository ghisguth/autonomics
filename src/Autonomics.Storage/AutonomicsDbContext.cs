using Autonomics.Storage.Entities;

using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>
/// EF Core mapping of the main database (<c>autonomics</c>). The schema is owned by dbmate (<c>db/migrations</c>);
/// this context maps existing tables and is never used to create or migrate them.
/// </summary>
public sealed class AutonomicsDbContext : DbContext, IDataProtectionKeyContext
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

	/// <summary>Gets the single row of the Garmin session (tokens as ciphertext).</summary>
	public DbSet<GarminAuthStateEntity> GarminAuthState => Set<GarminAuthStateEntity>();

	/// <summary>Gets the versioned HR zone profiles.</summary>
	public DbSet<HrZoneProfileEntity> HrZoneProfiles => Set<HrZoneProfileEntity>();

	/// <summary>Gets the user-entered day tags.</summary>
	public DbSet<DayTagEntity> DayTags => Set<DayTagEntity>();

	/// <summary>Gets the user-entered manual workout-type overrides.</summary>
	public DbSet<ActivityWorkoutOverrideEntity> ActivityWorkoutOverrides => Set<ActivityWorkoutOverrideEntity>();

	/// <summary>Gets the projected daily wellness rows.</summary>
	public DbSet<DailyWellnessEntity> DailyWellness => Set<DailyWellnessEntity>();

	/// <summary>Gets the projected FitIndex readings.</summary>
	public DbSet<BodyMeasurementEntity> BodyMeasurements => Set<BodyMeasurementEntity>();

	/// <summary>Gets the projected activities.</summary>
	public DbSet<ActivityEntity> Activities => Set<ActivityEntity>();

	/// <summary>Gets the projected strength sets.</summary>
	public DbSet<StrengthSetEntity> StrengthSets => Set<StrengthSetEntity>();

	/// <summary>Gets the Data Protection key ring.</summary>
	public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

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
		syncRun.Property(e => e.Failures).HasColumnName("failures");
		syncRun.Property(e => e.Counts).HasColumnName("counts").HasColumnType("jsonb");
		syncRun.Property(e => e.FailedSteps).HasColumnName("failed_steps").HasColumnType("jsonb");
		syncRun.Property(e => e.Error).HasColumnName("error");
		syncRun.Property(e => e.Source).HasColumnName("source");
		syncRun.Property(e => e.ResumeFrom).HasColumnName("resume_from");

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
		upload.Property(e => e.FirstReadingLocal).HasColumnName("first_reading_local").HasColumnType("timestamp without time zone");
		upload.Property(e => e.LastReadingLocal).HasColumnName("last_reading_local").HasColumnType("timestamp without time zone");

		var settings = modelBuilder.Entity<AppSettingsEntity>();
		settings.ToTable("app_settings");
		settings.HasKey(e => e.Id);
		settings.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
		settings.Property(e => e.Throttle).HasColumnName("throttle").HasColumnType("jsonb");
		settings.Property(e => e.RunClassification).HasColumnName("run_classification").HasColumnType("jsonb");
		settings.Property(e => e.Targets).HasColumnName("targets").HasColumnType("jsonb");
		settings.Property(e => e.Strength).HasColumnName("strength").HasColumnType("jsonb");
		settings.Property(e => e.TrainingCalendar).HasColumnName("training_calendar").HasColumnType("jsonb");
		settings.Property(e => e.UpdatedAt).HasColumnName("updated_at");

		var authState = modelBuilder.Entity<GarminAuthStateEntity>();
		authState.ToTable("garmin_auth_state");
		authState.HasKey(e => e.Id);
		authState.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
		authState.Property(e => e.Status).HasColumnName("status");
		authState.Property(e => e.AccessToken).HasColumnName("access_token");
		authState.Property(e => e.RefreshToken).HasColumnName("refresh_token");
		authState.Property(e => e.ClientId).HasColumnName("client_id");
		authState.Property(e => e.AccessExpiresAt).HasColumnName("access_expires_at");
		authState.Property(e => e.LastError).HasColumnName("last_error");
		authState.Property(e => e.UpdatedAt).HasColumnName("updated_at");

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

		var dayTags = modelBuilder.Entity<DayTagEntity>();
		dayTags.ToTable("day_tags");
		dayTags.HasKey(e => new { e.Date, e.Tag });
		dayTags.Property(e => e.Date).HasColumnName("date");
		dayTags.Property(e => e.Tag).HasColumnName("tag");

		var workoutOverrides = modelBuilder.Entity<ActivityWorkoutOverrideEntity>();
		workoutOverrides.ToTable("activity_workout_overrides");
		workoutOverrides.HasKey(e => e.ActivityId);
		workoutOverrides.Property(e => e.ActivityId).HasColumnName("activity_id").ValueGeneratedNever();
		workoutOverrides.Property(e => e.WorkoutType).HasColumnName("workout_type");
		workoutOverrides.Property(e => e.UpdatedAt).HasColumnName("updated_at");

		var wellness = modelBuilder.Entity<DailyWellnessEntity>();
		wellness.ToTable("daily_wellness");
		wellness.HasKey(e => e.Date);
		wellness.Property(e => e.Date).HasColumnName("date").ValueGeneratedNever();
		wellness.Property(e => e.BpSystolic).HasColumnName("bp_systolic");
		wellness.Property(e => e.BpDiastolic).HasColumnName("bp_diastolic");
		wellness.Property(e => e.RestingHrBpm).HasColumnName("resting_hr_bpm");
		wellness.Property(e => e.MaxHrBpm).HasColumnName("max_hr_bpm");
		wellness.Property(e => e.Spo2AvgPercent).HasColumnName("spo2_avg_percent").HasColumnType("numeric");
		wellness.Property(e => e.Spo2LowestPercent).HasColumnName("spo2_lowest_percent");
		wellness.Property(e => e.Spo2SleepAvgPercent).HasColumnName("spo2_sleep_avg_percent").HasColumnType("numeric");
		wellness.Property(e => e.RespirationWakingAvg).HasColumnName("respiration_waking_avg").HasColumnType("numeric");
		wellness.Property(e => e.RespirationSleepAvg).HasColumnName("respiration_sleep_avg").HasColumnType("numeric");
		wellness.Property(e => e.ReadinessScore).HasColumnName("readiness_score");
		wellness.Property(e => e.RecoveryTimeH).HasColumnName("recovery_time_h").HasColumnType("numeric(4,1)");
		wellness.Property(e => e.HrvLastNightMs).HasColumnName("hrv_last_night_ms");
		wellness.Property(e => e.Hrv7dAvgMs).HasColumnName("hrv_7d_avg_ms");
		wellness.Property(e => e.HrvStatus).HasColumnName("hrv_status");
		wellness.Property(e => e.HrvBaselineLowUpperMs).HasColumnName("hrv_baseline_low_upper_ms");
		wellness.Property(e => e.HrvBaselineBalancedLowMs).HasColumnName("hrv_baseline_balanced_low_ms");
		wellness.Property(e => e.HrvBaselineBalancedUpperMs).HasColumnName("hrv_baseline_balanced_upper_ms");
		wellness.Property(e => e.SleepScore).HasColumnName("sleep_score");
		wellness.Property(e => e.SleepS).HasColumnName("sleep_s");
		wellness.Property(e => e.SleepDeepPercent).HasColumnName("sleep_deep_percent");
		wellness.Property(e => e.SleepRemPercent).HasColumnName("sleep_rem_percent");
		wellness.Property(e => e.SleepStressAvg).HasColumnName("sleep_stress_avg").HasColumnType("numeric");
		wellness.Property(e => e.StressAvg).HasColumnName("stress_avg");
		wellness.Property(e => e.BodyBatteryCharged).HasColumnName("body_battery_charged");
		wellness.Property(e => e.BodyBatteryDrained).HasColumnName("body_battery_drained");
		wellness.Property(e => e.Vo2Max).HasColumnName("vo2_max").HasColumnType("numeric(4,1)");
		wellness.Property(e => e.FitnessAge).HasColumnName("fitness_age").HasColumnType("numeric(4,1)");
		wellness.Property(e => e.HeatAcclimationPercent).HasColumnName("heat_acclimation_percent");
		wellness.Property(e => e.AltitudeAcclimationPercent).HasColumnName("altitude_acclimation_percent");
		wellness.Property(e => e.LoadAerobicLow).HasColumnName("load_aerobic_low").HasColumnType("numeric");
		wellness.Property(e => e.LoadAerobicHigh).HasColumnName("load_aerobic_high").HasColumnType("numeric");
		wellness.Property(e => e.LoadAnaerobic).HasColumnName("load_anaerobic").HasColumnType("numeric");
		wellness.Property(e => e.LoadAerobicLowTargetMin).HasColumnName("load_aerobic_low_target_min").HasColumnType("numeric");
		wellness.Property(e => e.LoadAerobicLowTargetMax).HasColumnName("load_aerobic_low_target_max").HasColumnType("numeric");
		wellness.Property(e => e.LoadAerobicHighTargetMin).HasColumnName("load_aerobic_high_target_min").HasColumnType("numeric");
		wellness.Property(e => e.LoadAerobicHighTargetMax).HasColumnName("load_aerobic_high_target_max").HasColumnType("numeric");
		wellness.Property(e => e.LoadAnaerobicTargetMin).HasColumnName("load_anaerobic_target_min").HasColumnType("numeric");
		wellness.Property(e => e.LoadAnaerobicTargetMax).HasColumnName("load_anaerobic_target_max").HasColumnType("numeric");
		wellness.Property(e => e.LoadBalanceFeedback).HasColumnName("load_balance_feedback");
		wellness.Property(e => e.Acwr).HasColumnName("acwr").HasColumnType("numeric");
		wellness.Property(e => e.AcuteLoad).HasColumnName("acute_load").HasColumnType("numeric");
		wellness.Property(e => e.ChronicLoad).HasColumnName("chronic_load").HasColumnType("numeric");
		wellness.Property(e => e.AcuteLoadOptimalMin).HasColumnName("acute_load_optimal_min").HasColumnType("numeric");
		wellness.Property(e => e.AcuteLoadOptimalMax).HasColumnName("acute_load_optimal_max").HasColumnType("numeric");
		wellness.Property(e => e.AcwrStatus).HasColumnName("acwr_status");
		wellness.Property(e => e.TrainingStatus).HasColumnName("training_status");
		wellness.Property(e => e.FitnessTrend).HasColumnName("fitness_trend");
		wellness.Property(e => e.TrainingDeviceId).HasColumnName("training_device_id");
		wellness.Property(e => e.Steps).HasColumnName("steps");
		wellness.Property(e => e.StepGoal).HasColumnName("step_goal");
		wellness.Property(e => e.VigorousMinutes).HasColumnName("vigorous_minutes");
		wellness.Property(e => e.ActiveKcal).HasColumnName("active_kcal").HasColumnType("numeric");
		wellness.Property(e => e.BmrKcal).HasColumnName("bmr_kcal").HasColumnType("numeric");
		wellness.Property(e => e.HydrationMl).HasColumnName("hydration_ml").HasColumnType("numeric");
		wellness.Property(e => e.SweatLossMl).HasColumnName("sweat_loss_ml").HasColumnType("numeric");
		wellness.Property(e => e.SourceEndpoints).HasColumnName("source_endpoints");
		wellness.Property(e => e.ProjectorVersion).HasColumnName("projector_version");
		wellness.Property(e => e.ProjectedAt).HasColumnName("projected_at");

		var body = modelBuilder.Entity<BodyMeasurementEntity>();
		body.ToTable("body_measurements");
		body.HasKey(e => new { e.Kind, e.MeasuredLocal, e.Seq });
		body.Property(e => e.Kind).HasColumnName("kind").ValueGeneratedNever();
		body.Property(e => e.MeasuredLocal).HasColumnName("measured_local").HasColumnType("timestamp without time zone").ValueGeneratedNever();
		body.Property(e => e.Seq).HasColumnName("seq").ValueGeneratedNever();
		body.Property(e => e.Date).HasColumnName("date");
		body.Property(e => e.UploadId).HasColumnName("upload_id");
		body.Property(e => e.WeightKg).HasColumnName("weight_kg").HasColumnType("numeric");
		body.Property(e => e.Bmi).HasColumnName("bmi").HasColumnType("numeric");
		body.Property(e => e.BodyFatPercent).HasColumnName("body_fat_percent").HasColumnType("numeric");
		body.Property(e => e.FatFreeKg).HasColumnName("fat_free_kg").HasColumnType("numeric");
		body.Property(e => e.SubcutaneousFatPercent).HasColumnName("subcutaneous_fat_percent").HasColumnType("numeric");
		body.Property(e => e.VisceralFat).HasColumnName("visceral_fat").HasColumnType("numeric");
		body.Property(e => e.BodyWaterPercent).HasColumnName("body_water_percent").HasColumnType("numeric");
		body.Property(e => e.SkeletalMusclePercent).HasColumnName("skeletal_muscle_percent").HasColumnType("numeric");
		body.Property(e => e.MuscleMassKg).HasColumnName("muscle_mass_kg").HasColumnType("numeric");
		body.Property(e => e.BoneMassKg).HasColumnName("bone_mass_kg").HasColumnType("numeric");
		body.Property(e => e.ProteinPercent).HasColumnName("protein_percent").HasColumnType("numeric");
		body.Property(e => e.BmrKcal).HasColumnName("bmr_kcal").HasColumnType("numeric");
		body.Property(e => e.MetabolicAge).HasColumnName("metabolic_age").HasColumnType("numeric");
		body.Property(e => e.NeckCm).HasColumnName("neck_cm").HasColumnType("numeric");
		body.Property(e => e.ShoulderCm).HasColumnName("shoulder_cm").HasColumnType("numeric");
		body.Property(e => e.ChestCm).HasColumnName("chest_cm").HasColumnType("numeric");
		body.Property(e => e.WaistCm).HasColumnName("waist_cm").HasColumnType("numeric");
		body.Property(e => e.AbdomenCm).HasColumnName("abdomen_cm").HasColumnType("numeric");
		body.Property(e => e.HipCm).HasColumnName("hip_cm").HasColumnType("numeric");
		body.Property(e => e.BicepsLeftCm).HasColumnName("biceps_left_cm").HasColumnType("numeric");
		body.Property(e => e.BicepsRightCm).HasColumnName("biceps_right_cm").HasColumnType("numeric");
		body.Property(e => e.ThighLeftCm).HasColumnName("thigh_left_cm").HasColumnType("numeric");
		body.Property(e => e.ThighRightCm).HasColumnName("thigh_right_cm").HasColumnType("numeric");
		body.Property(e => e.CalfLeftCm).HasColumnName("calf_left_cm").HasColumnType("numeric");
		body.Property(e => e.CalfRightCm).HasColumnName("calf_right_cm").HasColumnType("numeric");
		body.Property(e => e.WaistHipRatio).HasColumnName("waist_hip_ratio").HasColumnType("numeric");
		body.Property(e => e.ProjectorVersion).HasColumnName("projector_version");
		body.Property(e => e.ProjectedAt).HasColumnName("projected_at");

		var activities = modelBuilder.Entity<ActivityEntity>();
		activities.ToTable("activities");
		activities.HasKey(e => e.ActivityId);
		activities.Property(e => e.ActivityId).HasColumnName("activity_id").ValueGeneratedNever();
		activities.Property(e => e.StartTimeLocal).HasColumnName("start_time_local").HasColumnType("timestamp without time zone");
		activities.Property(e => e.Date).HasColumnName("date");
		activities.Property(e => e.TypeKey).HasColumnName("type_key");
		activities.Property(e => e.Name).HasColumnName("name");
		activities.Property(e => e.DistanceM).HasColumnName("distance_m").HasColumnType("numeric");
		activities.Property(e => e.DurationS).HasColumnName("duration_s").HasColumnType("numeric");
		activities.Property(e => e.MovingS).HasColumnName("moving_s").HasColumnType("numeric");
		activities.Property(e => e.ElevationGainM).HasColumnName("elevation_gain_m").HasColumnType("numeric");
		activities.Property(e => e.AvgSpeedMps).HasColumnName("avg_speed_mps").HasColumnType("numeric");
		activities.Property(e => e.TrainingLoad).HasColumnName("training_load").HasColumnType("numeric");
		activities.Property(e => e.AerobicTe).HasColumnName("aerobic_te").HasColumnType("numeric");
		activities.Property(e => e.AnaerobicTe).HasColumnName("anaerobic_te").HasColumnType("numeric");
		activities.Property(e => e.AvgRespiration).HasColumnName("avg_respiration").HasColumnType("numeric");
		activities.Property(e => e.AvgHrBpm).HasColumnName("avg_hr_bpm");
		activities.Property(e => e.MaxHrBpm).HasColumnName("max_hr_bpm");
		activities.Property(e => e.AvgPowerW).HasColumnName("avg_power_w");
		activities.Property(e => e.WPerBpm).HasColumnName("w_per_bpm").HasColumnType("numeric");
		activities.Property(e => e.DecouplingPercent).HasColumnName("decoupling_percent").HasColumnType("numeric");
		activities.Property(e => e.Fastest1kS).HasColumnName("fastest_1k_s").HasColumnType("numeric");
		activities.Property(e => e.Fastest5kS).HasColumnName("fastest_5k_s").HasColumnType("numeric");
		activities.Property(e => e.HrSource).HasColumnName("hr_source");
		activities.Property(e => e.ZoneProfileId).HasColumnName("zone_profile_id");
		activities.Property(e => e.Z1S).HasColumnName("z1_s");
		activities.Property(e => e.Z2S).HasColumnName("z2_s");
		activities.Property(e => e.Z3S).HasColumnName("z3_s");
		activities.Property(e => e.Z4S).HasColumnName("z4_s");
		activities.Property(e => e.Z5S).HasColumnName("z5_s");
		activities.Property(e => e.CadenceLockExcludedS).HasColumnName("cadence_lock_excluded_s");
		activities.Property(e => e.WorkoutType).HasColumnName("workout_type");
		activities.Property(e => e.WorkoutRule).HasColumnName("workout_rule");
		activities.Property(e => e.FitSha256).HasColumnName("fit_sha256");
		activities.Property(e => e.FitVersion).HasColumnName("fit_version");
		activities.Property(e => e.ProjectorVersion).HasColumnName("projector_version");
		activities.Property(e => e.ProjectedAt).HasColumnName("projected_at");

		var sets = modelBuilder.Entity<StrengthSetEntity>();
		sets.ToTable("strength_sets");
		sets.HasKey(e => new { e.ActivityId, e.Ordinal });
		sets.Property(e => e.ActivityId).HasColumnName("activity_id").ValueGeneratedNever();
		sets.Property(e => e.Ordinal).HasColumnName("ordinal").ValueGeneratedNever();
		sets.Property(e => e.Category).HasColumnName("category");
		sets.Property(e => e.SubCategory).HasColumnName("sub_category");
		sets.Property(e => e.Exercise).HasColumnName("exercise");
		sets.Property(e => e.Sets).HasColumnName("sets");
		sets.Property(e => e.Reps).HasColumnName("reps");
		sets.Property(e => e.MaxWeightKg).HasColumnName("max_weight_kg").HasColumnType("numeric");
		sets.Property(e => e.VolumeKg).HasColumnName("volume_kg").HasColumnType("numeric");
		sets.Property(e => e.ProjectorVersion).HasColumnName("projector_version");
		sets.Property(e => e.ProjectedAt).HasColumnName("projected_at");

		var keys = modelBuilder.Entity<DataProtectionKey>();
		keys.ToTable("data_protection_keys");
		keys.HasKey(e => e.Id);
		keys.Property(e => e.Id).HasColumnName("id").ValueGeneratedOnAdd();
		keys.Property(e => e.FriendlyName).HasColumnName("friendly_name");
		keys.Property(e => e.Xml).HasColumnName("xml").IsRequired();
	}
}
