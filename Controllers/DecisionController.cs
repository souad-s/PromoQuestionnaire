using Microsoft.AspNetCore.Mvc;
using PromoQ.Models;
using PromoQ.Services;

namespace PromoQ.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DecisionController : ControllerBase
{
    private readonly DecisionEngineService _engine;

    public DecisionController(DecisionEngineService engine)
    {
        _engine = engine;
    }

    /// <summary>
    /// Start a new session: returns first question (no answers).
    /// </summary>
    [HttpGet("start")]
    public async Task<IActionResult> Start()
    {
        var res = await _engine.NextAsync(new Dictionary<int, bool>());
        return Ok(new { nextQuestion = res.NextQuestion, remainingRuleSets = res.RemainingRuleSets, promotions = res.MatchingPromotions });
    }

    /// <summary>
    /// Pass the full answers dictionary (QuestionId -> bool). The service is stateless,
    /// so the client should send all previous answers each time.
    /// </summary>
    [HttpPost("next")]
    public async Task<IActionResult> Next([FromBody] Dictionary<int, bool> answers)
    {
        var res = await _engine.NextAsync(answers ?? new Dictionary<int, bool>());
        return Ok(new { nextQuestion = res.NextQuestion, remainingRuleSets = res.RemainingRuleSets, promotions = res.MatchingPromotions });
    }
}
