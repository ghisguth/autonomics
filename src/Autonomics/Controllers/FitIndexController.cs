using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Autonomics.Analytics.Projections;
using Autonomics.Models;
using Autonomics.Projections;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Autonomics.Controllers;

/// <summary>FitIndex CSV upload (docs/architecture/API.md §5). A SPA route: no token.</summary>
[ApiController]
[Route("api/fitindex")]
public sealed class FitIndexController : ControllerBase
{
	/// <summary>The problem <c>type</c> of a file that is not a valid FitIndex CSV.</summary>
	public const string InvalidFileProblemType = "urn:autonomics:problem:fitindex-csv-invalid";

	private const int MaxFileBytes = 5 * 1024 * 1024;
	private const int MultipartOverheadBytes = 64 * 1024;

	private readonly FitIndexUploadService? _service;

	/// <summary>Initializes a new instance of the <see cref="FitIndexController"/> class.</summary>
	/// <param name="service">The upload service, or <see langword="null"/> when no database is configured.</param>
	public FitIndexController(FitIndexUploadService? service = null)
	{
		_service = service;
	}

	/// <summary>Stores a FitIndex scale or tape CSV verbatim and rebuilds <c>body_measurements</c> from every stored file.</summary>
	/// <param name="cancellationToken">The cancellation token.</param>
	/// <returns><c>201</c> for a new file or <c>200</c> for bytes stored before, both with the upload and the rows written; <c>400</c> for a missing or invalid file; <c>413</c> over 5 MiB; <c>500</c> naming the stored upload that cannot be projected (nothing is written); <c>503</c> without a database.</returns>
	[HttpPost("uploads")]
	[Consumes("multipart/form-data")]
	[DisableFormValueProvider]
	[RequestSizeLimit(MaxFileBytes + MultipartOverheadBytes)]
	[RequestFormLimits(MultipartBodyLengthLimit = MaxFileBytes + MultipartOverheadBytes)]
	[ProducesResponseType<FitIndexUploadResponse>(StatusCodes.Status201Created)]
	[ProducesResponseType<FitIndexUploadResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
	[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
	[ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
	public async Task<IActionResult> UploadAsync(CancellationToken cancellationToken)
	{
		if (_service is null)
		{
			return Problem(title: "No database is configured.", statusCode: StatusCodes.Status503ServiceUnavailable);
		}

		if (!Request.HasFormContentType)
		{
			return InvalidFile("The request is not multipart/form-data.");
		}

		// Read the form here (not through model binding) so that a body over the limits is answered with 413 on the real server too.
		IFormCollection form;
		try
		{
			form = await Request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
		}
		catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge)
		{
			return TooLarge();
		}
		catch (InvalidDataException ex) when (ex.Message.Contains("length limit", StringComparison.Ordinal))
		{
			return TooLarge();
		}
		catch (InvalidDataException)
		{
			return InvalidFile("The multipart body is malformed.");
		}

		var file = form.Files.GetFile("file");
		if (file is null || file.Length == 0)
		{
			return InvalidFile("The multipart field 'file' is missing or empty.");
		}

		if (file.Length > MaxFileBytes)
		{
			return TooLarge();
		}

		byte[] bytes;
		await using (var stream = file.OpenReadStream())
		{
			using var buffer = new MemoryStream((int)file.Length);
			await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
			bytes = buffer.ToArray();
		}

		FitIndexUploadResponse response;
		try
		{
			response = await _service.StoreAsync(bytes, cancellationToken).ConfigureAwait(false);
		}
		catch (FitIndexCsvException ex)
		{
			return InvalidFile(ex.Message);
		}
		catch (ProjectionIntegrityException ex)
		{
			// The message names the stored upload id only; the inner cause (file content, driver text) is deliberately not returned.
			return Problem(type: ReprocessController.IntegrityProblemType, title: "Reprocess failed.", detail: ex.Message, statusCode: StatusCodes.Status500InternalServerError);
		}

		return response.AlreadyStored ? Ok(response) : StatusCode(StatusCodes.Status201Created, response);
	}

	private ObjectResult TooLarge() => Problem(title: "The file is larger than 5 MiB.", statusCode: StatusCodes.Status413PayloadTooLarge);

	private ObjectResult InvalidFile(string detail) =>
		Problem(type: InvalidFileProblemType, title: "The file is not a valid FitIndex CSV.", detail: detail, statusCode: StatusCodes.Status400BadRequest);
}
