namespace Autonomics.Options;

/// <summary>The shared secret internal callers (the sync CronJobs) send in <c>X-Autonomics-Token</c>.</summary>
internal sealed class ApiTokenOptions
{
	/// <summary>The configuration section (<c>ApiToken:Token</c>, from the <c>ApiToken__Token</c> secret file).</summary>
	public const string Section = "ApiToken";

	/// <summary>Gets or sets the token; empty means "not configured".</summary>
	public string? Token { get; set; }
}
