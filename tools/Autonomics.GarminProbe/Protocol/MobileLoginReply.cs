namespace Autonomics.GarminProbe.Protocol;

/// <summary>The outcome of a login or MFA step, plus the service ticket on success. <see cref="ToString"/> hides the ticket.</summary>
public sealed class MobileLoginReply
{
	public MobileLoginReply(StepResult step, string? ticket, string? mfaMethod)
	{
		Step = step;
		Ticket = ticket;
		MfaMethod = mfaMethod;
	}

	public StepResult Step { get; }

	public string? Ticket { get; }

	public string? MfaMethod { get; }

	public override string ToString() => $"MobileLoginReply({Step}, ticket hidden)";
}
