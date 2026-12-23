using Krikbuzz.Api.Contracts;
using Krikbuzz.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace Krikbuzz.Api.Controllers;

[ApiController]
[Route("api/matches/{matchId}/ask")]
public sealed class AskMatchController(AskMatchService askMatchService, ILogger<AskMatchController> logger)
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
}
