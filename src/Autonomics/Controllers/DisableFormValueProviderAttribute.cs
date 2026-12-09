using System;

using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Autonomics.Controllers;

/// <summary>
/// Stops MVC from reading the form while it binds values, so an action that reads the request form itself sees a body that is too large and can
/// answer <c>413</c> instead of the binder's generic <c>400</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class DisableFormValueProviderAttribute : Attribute, IResourceFilter
{
	/// <inheritdoc />
	public void OnResourceExecuting(ResourceExecutingContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();

		context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
		context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
	}

	/// <inheritdoc />
	public void OnResourceExecuted(ResourceExecutedContext context)
	{
	}
}
