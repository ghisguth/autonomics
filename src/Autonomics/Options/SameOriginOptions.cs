namespace Autonomics.Options;

/// <summary>Origins other than the request's own host that may write through the SPA routes (the Vite dev server).</summary>
internal sealed class SameOriginOptions
{
	/// <summary>The configuration section (<c>SameOrigin:AllowedOrigins</c>).</summary>
	public const string Section = "SameOrigin";

	/// <summary>Gets or sets the allowed origins, each as the browser sends it (<c>https://localhost:5273</c>); empty by default.</summary>
	public string[] AllowedOrigins { get; set; } = [];
}
