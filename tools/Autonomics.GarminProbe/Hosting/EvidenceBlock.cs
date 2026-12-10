using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using Autonomics.GarminProbe.Protocol;

namespace Autonomics.GarminProbe.Hosting;

/// <summary>The lines of the evidence block. Every value is built from <see cref="StepResult"/> and <see cref="DiReply"/> fields that carry no secret, and each free-text value is filtered here once more.</summary>
public sealed partial class EvidenceBlock
{
	private readonly List<string> _lines = [];

	public IReadOnlyList<string> Lines => _lines;

	public void AddHeader(string mode, DateTimeOffset utc)
	{
		_lines.Add($"probe=1 mode={mode} utc={utc.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)}");
		var openssl = OperatingSystem.IsLinux() ? "0x" + SafeEvpPKeyHandle.OpenSslVersion.ToString("x", CultureInfo.InvariantCulture) : "n/a";
		_lines.Add($"runtime={Token(RuntimeInformation.FrameworkDescription)} os={Token(RuntimeInformation.RuntimeIdentifier)} arch={RuntimeInformation.OSArchitecture} openssl={openssl}");
	}

	public void AddStep(StepResult step)
	{
		ArgumentNullException.ThrowIfNull(step);
		_lines.Add(Format(step));
	}

	public void AddDi(DiReply reply)
	{
		ArgumentNullException.ThrowIfNull(reply);
		var keys = reply.Keys.Count == 0 ? "-" : string.Join(',', reply.Keys.Select(Token));
		_lines.Add($"{Format(reply.Step)} client={Token(reply.ClientId)} tried={reply.Tried} keys={keys} access-lifetime-s={reply.AccessLifetime} refresh-lifetime-s={reply.RefreshLifetime} new-refresh={(reply.NewRefresh ? "yes" : "no")}");
	}

	public void AddVerdict(string verdict, string step) => _lines.Add($"verdict={verdict} at={step}");

	public void WriteTo(Console.IRichConsole console)
	{
		ArgumentNullException.ThrowIfNull(console);
		console.WriteLine("--- garmin-probe evidence ---");
		foreach (var line in _lines)
		{
			console.WriteLine(line);
		}

		console.WriteLine("--- end ---");
	}

	[GeneratedRegex("^[A-Za-z0-9_.,/ +()-]{1,60}$")]
	private static partial Regex SafeToken();

	private static string Format(StepResult step)
	{
		var builder = new StringBuilder();
		builder.Append(CultureInfo.InvariantCulture, $"step={step.Step} status={step.Status} body={BodyName(step.Body)} result={Token(step.Result)} server={Token(step.Server)} cf-mitigated={Token(step.CfMitigated)} ms={step.ElapsedMs}");
		if (step.Title is not null)
		{
			builder.Append(" title='").Append(step.Title.Replace('\'', '?')).Append('\'');
		}

		return builder.ToString();
	}

	private static string BodyName(BodyKind kind) => kind switch
	{
		BodyKind.Json => "json",
		BodyKind.Html => "html",
		BodyKind.Other => "other",
		_ => "other",
	};

	private static string Token(string? value) => string.IsNullOrEmpty(value) ? "-" : SafeToken().IsMatch(value) ? value.Replace(' ', '_') : "other";
}
