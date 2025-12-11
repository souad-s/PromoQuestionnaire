using Microsoft.EntityFrameworkCore;
using PromoQ.Domain.Database;
using PromoQ.Domain.Database.Entities;
using PromoQ.Models;

namespace PromoQ.Services;

public class PreprocessorService
{
    private readonly ILogger<PreprocessorService> _log;
    private readonly List<Condition> _conditions = new();
    private readonly Dictionary<int, Vector> _vectorLookup = new();

    public IReadOnlyList<Condition> Conditions => _conditions;
    public IReadOnlyCollection<string> AllRuleSetIds => _conditions.SelectMany(c => c.RuleSets).Distinct().ToList();

    public PreprocessorService(ILogger<PreprocessorService> log)
    {
        _log = log;
    }

    public async Task BuildAsync(AppDbContext db, CancellationToken ct = default)
    {
        _log.LogInformation("Preprocessor: loading vectors and active rules...");
        var curr = DateTime.Now;
        
        var vectors = await db.Vectors.AsNoTracking().ToListAsync(ct);
        _vectorLookup.Clear();
        foreach (var v in vectors) _vectorLookup[v.VectorId] = v;

        
        var activeRuleSets = await db.Promotions
            .AsNoTracking()
            .Where(p => p.Status == 1 && !string.IsNullOrEmpty(p.RuleSet))
            .Select(p => p.RuleSet!)
            .Distinct()
            .ToListAsync(ct);

        _log.LogInformation("Found {Count} active RuleSets from promotions.", activeRuleSets.Count);

        if (!activeRuleSets.Any())
        {
            _log.LogWarning("No active rulesets found. Preprocessor will be empty.");
            return;
        }

        
        var rules = await db.Rules
            .AsNoTracking()
            .Where(r => activeRuleSets.Contains(r.RuleSet))
            .ToListAsync(ct);

        // Group by (VectorId, Operator, NormalizedRawValue)
        var groups = rules
            .GroupBy(r => (r.VectorId, Op: (Operator)r.OperandId, Raw: NormalizeRaw(r.Value)))
            .ToList();

        _conditions.Clear();
        int qid = 1;
        foreach (var g in groups)
        {
            var raw = g.Key.Raw;
            var cond = new Condition
            {
                QuestionId = qid++,
                VectorId = g.Key.VectorId,
                Op = g.Key.Op,
                RawValue = raw,
                RawValuesList = ParseCsv(raw)
            };

            foreach (var rs in g.Select(x => x.RuleSet).Distinct())
                cond.RuleSets.Add(rs);

            var vectorName = _vectorLookup.TryGetValue(cond.VectorId, out var meta) ? meta.VectorName : $"Vector_{cond.VectorId}";
            cond.QuestionText = ComposeQuestionText(cond, vectorName);

            _conditions.Add(cond);
        }
        var last_curr = (DateTime.Now - curr).TotalSeconds;

        _log.LogInformation("Preprocessor: built {Count} conditions (questions)", _conditions.Count);
    }

    private static string NormalizeRaw(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var parts = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                        .Select(p => p.Trim())
                        .Where(p => p.Length > 0)
                        .OrderBy(p => p, StringComparer.OrdinalIgnoreCase);
        return string.Join(',', parts);
    }

    private static string[] ParseCsv(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return System.Array.Empty<string>();
        return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private static string ComposeQuestionText(Condition cond, string vectorName)
    {
        if (cond.Op == Operator.In)
            return $"Is your {vectorName} one of {cond.RawValue}?";

        if (cond.Op == Operator.Equal && cond.RawValuesList.Length == 1 && bool.TryParse(cond.RawValuesList[0], out var b))
            return $"Is your {vectorName} {b}?";

        return cond.Op switch
        {
            Operator.GreaterThanOrEqual => $"Is your {vectorName} greater than or equal to {cond.RawValue}?",
            Operator.GreaterThan => $"Is your {vectorName} greater than {cond.RawValue}?",
            Operator.LessThanOrEqual => $"Is your {vectorName} less than or equal to {cond.RawValue}?",
            Operator.LessThan => $"Is your {vectorName} less than {cond.RawValue}?",
            Operator.Equal => $"Is your {vectorName} equal to {cond.RawValue}?",
            _ => $"Does your {vectorName} match {cond.RawValue}?"
        };
    }
}
