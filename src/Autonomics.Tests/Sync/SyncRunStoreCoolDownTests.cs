using Autonomics.Storage;
using Autonomics.Sync;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Sync;

/// <summary>Keeps the stored copy of the sync cool-down in step with the one the sync enforces.</summary>
public sealed class SyncRunStoreCoolDownTests
{
	[Fact]
	public void CoolDownShouldEqualTheSyncServiceCoolDown() => SyncRunStore.CoolDown.ShouldBe(SyncService.CoolDown);
}
