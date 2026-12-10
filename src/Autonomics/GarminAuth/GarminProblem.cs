namespace Autonomics.GarminAuth;

/// <summary>What an auth route answers when it fails: a fixed status code, problem type and title; never a detail, so nothing from Garmin or the request can leak.</summary>
/// <param name="StatusCode">The HTTP status code.</param>
/// <param name="Type">The problem type URN, <c>urn:autonomics:problem:garmin-&lt;kind&gt;</c>.</param>
/// <param name="Title">The fixed title of the kind.</param>
internal sealed record GarminProblem(int StatusCode, string Type, string Title);
