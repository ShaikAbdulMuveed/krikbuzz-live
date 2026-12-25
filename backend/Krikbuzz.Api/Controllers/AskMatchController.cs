using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId}/ask")]
public sealed class AskMatchController(
    AskMatchService askMatchService,
    GeminiAudioTranscriber transcriber,
    ILogger<AskMatchController> logger)
    : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AskMatchResponse>> Ask(
        string matchId,
        AskMatchRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var response = await askMatchService.AskAsync(matchId, request.Question, cancellationToken);
            return response is null ? NotFound() : Ok(response);
        }
        catch (AiProviderException exception)
        {
            logger.LogError(exception, "Ask-the-match AI is unavailable for match {MatchId}.", matchId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Ask the match is temporarily unavailable.",
                Detail = "Please retry your question shortly."
            });
        }

    }

    [HttpPost("voice")]
    [RequestSizeLimit(11 * 1024 * 1024)]
    public async Task<ActionResult<AskVoiceResponse>> AskVoice(
        string matchId,
        IFormFile audio,
        CancellationToken cancellationToken)
    {
        if (audio.Length == 0)
        {
            return BadRequest(new ProblemDetails { Title = "Record a voice question first." });
        }

        try
        {
            await using var stream = audio.OpenReadStream();
            var question = await transcriber.TranscribeAsync(
                stream,
                audio.ContentType,
                cancellationToken);
            var response = await askMatchService.AskAsync(
                matchId,
                question,
                cancellationToken);
            return response is null
                ? NotFound()
                : Ok(new AskVoiceResponse(question, response.Answer));
        }
        catch (AiProviderException exception)
        {
            logger.LogWarning(exception, "Voice Ask failed for match {MatchId}.", matchId);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Title = "Voice Ask is temporarily unavailable.",
                Detail = exception.Message
            });
        }
    }
}
