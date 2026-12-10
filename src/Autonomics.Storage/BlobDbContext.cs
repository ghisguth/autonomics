using Autonomics.Storage.Entities;

using Microsoft.EntityFrameworkCore;

namespace Autonomics.Storage;

/// <summary>
/// EF Core mapping of the blob database (<c>autonomics-blobs</c>). The schema is owned by dbmate
/// (<c>db/blobs/migrations</c>).
/// </summary>
public sealed class BlobDbContext : DbContext
{
	/// <summary>Initializes a new instance of the <see cref="BlobDbContext"/> class.</summary>
	/// <param name="options">The context options (provider and connection).</param>
	public BlobDbContext(DbContextOptions<BlobDbContext> options)
		: base(options)
	{
	}

	/// <summary>Gets the stored FIT archives.</summary>
	public DbSet<ActivityFitBlobEntity> ActivityFitBlobs => Set<ActivityFitBlobEntity>();

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		System.ArgumentNullException.ThrowIfNull(modelBuilder);

		var blob = modelBuilder.Entity<ActivityFitBlobEntity>();
		blob.ToTable("activity_fit_blobs");
		blob.HasKey(e => e.ActivityId);
		blob.Property(e => e.ActivityId).HasColumnName("activity_id").ValueGeneratedNever();
		blob.Property(e => e.Sha256).HasColumnName("sha256");
		blob.Property(e => e.ZipBytes).HasColumnName("zip_bytes");
		blob.Property(e => e.CreatedAt).HasColumnName("created_at");
		blob.Property(e => e.Source).HasColumnName("source");
	}
}
