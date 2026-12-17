using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Autonomics.Models;

using Microsoft.AspNetCore.Mvc;

using Shouldly;

using Xunit;

namespace Autonomics.Tests.Models;

/// <summary>
/// Locks <c>Autonomics.Models</c> to <c>ClientApp/src/api/wireContract.json</c>; the vitest <c>wireContract.test.ts</c> locks the TypeScript side to the
/// same file. Property names come from the options MVC uses (a bare <c>AddControllers()</c> today), so a future <c>AddJsonOptions</c> in
/// <c>Program.cs</c> must be mirrored in <see cref="WireOptions"/>.
/// </summary>
public sealed class WireContractTests
{
	private const string ContractPath = "src/Autonomics/ClientApp/src/api/wireContract.json";

	[Fact]
	public void WireContractShouldMatchTheModels()
	{
		// Arrange
		var expected = BuildContract();
		var tempDir = Path.Combine(Path.GetTempPath(), "autonomics-tests");
		Directory.CreateDirectory(tempDir);
		var tempPath = Path.Combine(tempDir, "wireContract.json");
		File.WriteAllText(tempPath, expected.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
		var fullPath = Path.Combine(FindRepoRoot(), ContractPath);
		var fix = $"To accept the models as the contract, run:\n  cp {tempPath} {ContractPath}\n  make format";

		// Act
		var actual = File.Exists(fullPath) ? JsonNode.Parse(File.ReadAllText(fullPath)) : null;

		// Assert
		if (actual is null)
		{
			Assert.Fail($"{ContractPath} does not exist.\n{fix}");
		}

		// ToJsonString keeps key order, so the comparison covers the ordinal sort of the names and the member order of the enums.
		actual.ToJsonString().ShouldBe(expected.ToJsonString(), $"{ContractPath} differs from the models.\n{fix}");
	}

	[Fact]
	public void WirePropertiesShouldHonourIgnoreAndRename()
	{
		// Arrange / Act
		var names = WireProperties(WireOptions(), typeof(Sample)).Select(p => p.Name).ToList();

		// Assert
		names.ShouldBe(["kept", "added"]);
		JsonSerializer.Serialize(new Sample(), WireOptions()).ShouldBe("""{"kept":"","added":""}""");
	}

	[Fact]
	public void ReflectionShouldFindTheKnownModels()
	{
		// Arrange / Act
		var enums = GetWireEnums().Select(e => e.Name).ToList();
		var types = GetWireTypes().Select(t => t.Name).ToList();

		// Assert
		enums.ShouldContain(nameof(DependencyStatus));
		types.ShouldContain(nameof(StatusResponse));
	}

	// An always-ignored property stays in the type info with no getter; MVC never sends it.
	private static IEnumerable<JsonPropertyInfo> WireProperties(JsonSerializerOptions options, Type type) =>
		options.GetTypeInfo(type).Properties.Where(p => p.Get is not null);

	private static JsonSerializerOptions WireOptions()
	{
		var options = new JsonOptions().JsonSerializerOptions;
		options.MakeReadOnly(populateMissingResolver: true);
		return options;
	}

	private static List<Type> GetWireEnums() =>
		[.. typeof(StatusResponse).Assembly.GetExportedTypes()
			.Where(t => t.IsEnum && typeof(JsonStringEnumConverter).IsAssignableFrom(t.GetCustomAttribute<JsonConverterAttribute>()?.ConverterType))
			.OrderBy(t => t.Name, StringComparer.Ordinal)];

	private static List<Type> GetWireTypes() =>
		[.. typeof(StatusResponse).Assembly.GetExportedTypes()
			.Where(t => t.IsClass && !t.IsAbstract && !typeof(JsonConverter).IsAssignableFrom(t))
			.OrderBy(t => t.Name, StringComparer.Ordinal)];

	private static JsonObject BuildContract()
	{
		var options = WireOptions();
		var enums = new JsonObject();
		foreach (var type in GetWireEnums())
		{
			var names = new JsonArray();
			foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static).OrderBy(f => f.MetadataToken))
			{
				names.Add(field.GetCustomAttribute<JsonStringEnumMemberNameAttribute>()?.Name ?? field.Name);
			}

			enums[type.Name] = names;
		}

		var types = new JsonObject();
		foreach (var type in GetWireTypes())
		{
			var properties = new JsonObject();
			foreach (var property in WireProperties(options, type))
			{
				properties[property.Name] = WireType(property);
			}

			types[type.Name] = properties;
		}

		return new JsonObject { ["enums"] = enums, ["types"] = types };
	}

	private static string WireType(JsonPropertyInfo property)
	{
		var info = new NullabilityInfoContext().Create((PropertyInfo)property.AttributeProvider!);
		var type = property.PropertyType;
		var nullable = info.ReadState == NullabilityState.Nullable || Nullable.GetUnderlyingType(type) is not null;
		var name = WireName(Nullable.GetUnderlyingType(type) ?? type);
		return nullable ? $"{name} | null" : name;
	}

	private static string WireName(Type type)
	{
		if (type == typeof(string) || type == typeof(DateTimeOffset) || type == typeof(DateTime) || type == typeof(DateOnly))
		{
			return "string";
		}

		if (type == typeof(bool))
		{
			return "boolean";
		}

		if (type.IsPrimitive || type == typeof(decimal))
		{
			return "number";
		}

		if (type.IsArray)
		{
			return WireName(type.GetElementType()!) + "[]";
		}

		if (type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type))
		{
			return WireName(type.GetGenericArguments()[0]) + "[]";
		}

		return type.Name;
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

	private sealed class Sample
	{
		public string Kept { get; init; } = string.Empty;

		[JsonIgnore]
		public string Hidden { get; init; } = string.Empty;

		[JsonPropertyName("added")]
		public string Renamed { get; init; } = string.Empty;
	}
}
