using System.Text;
using System.Text.RegularExpressions;

using Autonomics.Storage;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Storage;

/// <summary>Locks the EF model of both contexts to the dbmate DDL, so a column-name typo fails here and not at deploy time.</summary>
public sealed partial class SchemaMappingTests
{
	private static readonly string[] ConstraintKeywords = ["NOT", "NULL", "PRIMARY", "CHECK", "DEFAULT", "UNIQUE", "REFERENCES"];

	[Fact]
	public void MainContextShouldMatchTheMainMigrations()
	{
		// Arrange
		using var context = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(context);
		var migrated = DescribeMigrations("db/migrations");

		// Assert
		mapped.ShouldBe(migrated);
	}

	[Fact]
	public void MainContextShouldMapTheRawLandingTables()
	{
		// Arrange
		using var context = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var tables = context.GetService<IDesignTimeModel>().Model.GetEntityTypes().Select(e => e.GetTableName()).Order(StringComparer.Ordinal).ToArray();

		// Assert
		tables.ShouldBe(["activities", "activity_workout_overrides", "app_settings", "body_measurements", "daily_wellness", "data_protection_keys", "day_tags", "fitindex_uploads", "garmin_activity_raw", "garmin_auth_state", "garmin_daily_raw", "garmin_profile_raw", "hr_zone_profiles", "strength_sets", "sync_runs"]);
	}

	[Fact]
	public void BlobContextShouldMatchTheBlobMigrations()
	{
		// Arrange
		using var context = new BlobDbContext(new DbContextOptionsBuilder<BlobDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(context);
		var migrated = DescribeMigrations("db/blobs/migrations");

		// Assert
		mapped.ShouldBe(migrated);
	}

	[Fact]
	public void SourceColumnsShouldBeMappedAndMigrated()
	{
		// Arrange
		using var main = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);
		using var blobs = new BlobDbContext(new DbContextOptionsBuilder<BlobDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(main).Concat(DescribeModel(blobs)).ToList();
		var migrated = DescribeMigrations("db/migrations").Concat(DescribeMigrations("db/blobs/migrations")).ToList();

		// Assert
		string[] expected = ["sync_runs.source text not null", "activity_fit_blobs.source text not null", "garmin_daily_raw.source text not null", "garmin_activity_raw.source text not null", "garmin_profile_raw.source text not null"];
		foreach (var column in expected)
		{
			mapped.ShouldContain(column);
			migrated.ShouldContain(column);
		}
	}

	[Fact]
	public void ResumeFromShouldBeAMappedAndMigratedNullableDate()
	{
		// Arrange
		using var main = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(main);
		var migrated = DescribeMigrations("db/migrations");

		// Assert
		mapped.ShouldContain("sync_runs.resume_from date null");
		migrated.ShouldContain("sync_runs.resume_from date null");
	}

	[Fact]
	public void FailedStepsShouldBeAMappedAndMigratedJsonbColumn()
	{
		// Arrange
		using var main = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(main);
		var migrated = DescribeMigrations("db/migrations");

		// Assert
		mapped.ShouldContain("sync_runs.failed_steps jsonb not null");
		migrated.ShouldContain("sync_runs.failed_steps jsonb not null");
	}

	[Fact]
	public void DayTagsShouldBeMappedAndMigrated()
	{
		// Arrange
		using var context = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(context);
		var migrated = DescribeMigrations("db/migrations");

		// Assert
		string[] expected = ["day_tags.date date not null", "day_tags.tag text not null", "day_tags pk(date,tag)"];
		foreach (var column in expected)
		{
			mapped.ShouldContain(column);
			migrated.ShouldContain(column);
		}
	}

	[Fact]
	public void ActivityWorkoutOverridesShouldBeMappedAndMigrated()
	{
		// Arrange
		using var context = new AutonomicsDbContext(new DbContextOptionsBuilder<AutonomicsDbContext>().UseNpgsql("Host=unused.invalid").Options);

		// Act
		var mapped = DescribeModel(context);
		var migrated = DescribeMigrations("db/migrations");

		// Assert
		string[] expected = ["activity_workout_overrides.activity_id bigint not null", "activity_workout_overrides.updated_at timestamp with time zone not null", "activity_workout_overrides.workout_type text not null", "activity_workout_overrides pk(activity_id)"];
		foreach (var column in expected)
		{
			mapped.ShouldContain(column);
			migrated.ShouldContain(column);
		}
	}

	[Fact]
	public void EveryMigrationShouldDropWhatItCreates()
	{
		// Arrange
		var files = Directory.GetFiles(Path.Combine(FindRepoRoot(), "db/migrations"), "*.sql")
			.Concat(Directory.GetFiles(Path.Combine(FindRepoRoot(), "db/blobs/migrations"), "*.sql"))
			.ToArray();

		// Act
		var missing = new List<string>();
		foreach (var file in files)
		{
			var text = File.ReadAllText(file);
			var split = text.Split("-- migrate:down", StringSplitOptions.None);
			if (split.Length != 2)
			{
				missing.Add($"{Path.GetFileName(file)}: no single -- migrate:down section");
				continue;
			}

			foreach (var table in CreatedTables(split[0]))
			{
				if (!DropRegex(table).IsMatch(split[1]))
				{
					missing.Add($"{Path.GetFileName(file)}: down does not drop {table}");
				}
			}
		}

		// Assert
		files.ShouldNotBeEmpty();
		missing.ShouldBeEmpty();
	}

	private static Regex DropRegex(string table) => new($@"DROP\s+TABLE\s+(IF\s+EXISTS\s+)?{Regex.Escape(table)}\b", RegexOptions.IgnoreCase);

	private static List<string> DescribeModel(DbContext context)
	{
		var result = new List<string>();
		var model = context.GetService<IDesignTimeModel>().Model;
		foreach (var entity in model.GetEntityTypes())
		{
			var table = entity.GetTableName()!;
			var key = entity.FindPrimaryKey()!.Properties.Select(p => p.GetColumnName()).Order(StringComparer.Ordinal);
			result.Add($"{table} pk({string.Join(',', key)})");
			foreach (var property in entity.GetProperties())
			{
				var nullability = property.IsNullable ? "null" : "not null";
				result.Add($"{table}.{property.GetColumnName()} {NormalizeType(property.GetColumnType())} {nullability}");
			}
		}

		result.Sort(StringComparer.Ordinal);
		return result;
	}

	private static List<string> DescribeMigrations(string relativeDirectory)
	{
		var result = new List<string>();
		var directory = Path.Combine(FindRepoRoot(), relativeDirectory);
		foreach (var file in Directory.GetFiles(directory, "*.sql").Order(StringComparer.Ordinal))
		{
			var up = File.ReadAllText(file).Split("-- migrate:down", StringSplitOptions.None)[0];
			foreach (var (table, body) in CreateTableBlocks(StripComments(up)))
			{
				var key = new List<string>();
				var columns = new List<string>();
				foreach (var item in SplitTopLevel(body))
				{
					var primary = TablePrimaryKeyRegex().Match(item);
					if (primary.Success)
					{
						key.AddRange(primary.Groups[1].Value.Split(',').Select(c => c.Trim()));
						continue;
					}

					var words = item.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
					var type = ColumnType(words);
					var inlineKey = item.Contains("PRIMARY KEY", StringComparison.OrdinalIgnoreCase);
					var notNull = inlineKey || item.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase);
					if (inlineKey)
					{
						key.Add(words[0]);
					}

					columns.Add($"{table}.{words[0]} {NormalizeType(type)} {(notNull ? "not null" : "null")}");
				}

				// A table-level PRIMARY KEY (a, b) makes its columns not null.
				for (var i = 0; i < columns.Count; i++)
				{
					foreach (var column in key)
					{
						if (columns[i].StartsWith($"{table}.{column} ", StringComparison.Ordinal))
						{
							columns[i] = columns[i].Replace(" null", " not null", StringComparison.Ordinal).Replace("not not", "not", StringComparison.Ordinal);
						}
					}
				}

				result.AddRange(columns);
				result.Add($"{table} pk({string.Join(',', key.Order(StringComparer.Ordinal))})");
			}

			foreach (Match added in AddColumnRegex().Matches(StripComments(up)))
			{
				var words = added.Groups[2].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
				var notNull = added.Groups[2].Value.Contains("NOT NULL", StringComparison.OrdinalIgnoreCase);
				result.Add($"{added.Groups[1].Value}.{words[0]} {NormalizeType(ColumnType(words))} {(notNull ? "not null" : "null")}");
			}
		}

		result.Sort(StringComparer.Ordinal);
		return result;
	}

	private static string ColumnType(string[] words) => string.Join(' ', words.Skip(1).TakeWhile(w => !ConstraintKeywords.Contains(w.ToUpperInvariant())));

	private static string NormalizeType(string type)
	{
		var trimmed = type.Trim();
		return trimmed.ToUpperInvariant() switch
		{
			"TIMESTAMPTZ" => "timestamp with time zone",
			"TIMESTAMP" => "timestamp without time zone",
			"BIGSERIAL" => "bigint",
			"SERIAL" or "INT" or "INT4" => "integer",
			_ => trimmed,
		};
	}

	private static string StripComments(string sql) => string.Join('\n', sql.Split('\n').Select(l => l.Contains("--", StringComparison.Ordinal) ? l[..l.IndexOf("--", StringComparison.Ordinal)] : l));

	private static IEnumerable<string> CreatedTables(string up) => CreateTableBlocks(StripComments(up)).Select(b => b.Table);

	private static List<(string Table, string Body)> CreateTableBlocks(string sql)
	{
		var result = new List<(string, string)>();
		foreach (Match match in CreateTableRegex().Matches(sql))
		{
			var depth = 1;
			var index = match.Index + match.Length;
			var start = index;
			while (depth > 0)
			{
				depth += sql[index] == '(' ? 1 : sql[index] == ')' ? -1 : 0;
				index++;
			}

			result.Add((match.Groups[1].Value, sql[start..(index - 1)]));
		}

		return result;
	}

	private static List<string> SplitTopLevel(string body)
	{
		var items = new List<string>();
		var current = new StringBuilder();
		var depth = 0;
		var quoted = false;
		foreach (var c in body)
		{
			if (c == '\'')
			{
				quoted = !quoted;
			}

			if (!quoted && c == '(')
			{
				depth++;
			}
			else if (!quoted && c == ')')
			{
				depth--;
			}

			if (!quoted && depth == 0 && c == ',')
			{
				items.Add(current.ToString().Trim());
				current.Clear();
				continue;
			}

			current.Append(c);
		}

		items.Add(current.ToString().Trim());
		return items;
	}

	private static string FindRepoRoot()
	{
		var dir = new DirectoryInfo(AppContext.BaseDirectory);
		while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Autonomics.slnx")))
		{
			dir = dir.Parent;
		}

		return dir?.FullName ?? throw new InvalidOperationException("Could not locate repository root containing Autonomics.slnx.");
	}

	[GeneratedRegex(@"CREATE\s+TABLE\s+(\w+)\s*\(", RegexOptions.IgnoreCase)]
	private static partial Regex CreateTableRegex();

	[GeneratedRegex(@"ALTER\s+TABLE\s+(\w+)\s+ADD\s+COLUMN\s+([^;]+);", RegexOptions.IgnoreCase)]
	private static partial Regex AddColumnRegex();

	[GeneratedRegex(@"^PRIMARY\s+KEY\s*\(([^)]*)\)", RegexOptions.IgnoreCase)]
	private static partial Regex TablePrimaryKeyRegex();
}
