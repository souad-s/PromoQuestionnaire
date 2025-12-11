using Microsoft.EntityFrameworkCore;
using PromoQ.Domain.Database;
using PromoQ.Models;

namespace PromoQ.Services;


public class DecisionEngineService
{
    private readonly AppDbContext _db;
    private readonly PreprocessorService _pp;

    public DecisionEngineService(AppDbContext db, PreprocessorService preprocessor)
    {
        _db = db;
        _pp = preprocessor;
    }

  
    public async Task<DecisionResult> NextAsync(Dictionary<int, bool>? answers)
    {
        answers ??= new Dictionary<int, bool>();

        // 1) Build set of answered signatures to prevent asking the same question again
        var answeredSignatures = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        
        // Track vectors that are fully resolved by TRUE + EQUAL
        var resolvedVectors = new HashSet<int>();

        foreach (var (qid, answer) in answers)
        {
            var cond = _pp.Conditions.FirstOrDefault(c => c.QuestionId == qid);
            if (cond != null)
            {
                answeredSignatures.Add(cond.Signature);
                // TRUE + EQUAL 
                if (answer && cond.Op == Operator.Equal) // or (int)cond.Op == 1
                    resolvedVectors.Add(cond.VectorId);
            }
               
        }

        var remainingRulesets = ComputeRemainingRuleSets(answers);

        if (!remainingRulesets.Any())
            return new DecisionResult(null, new List<string>(), new List<int>());

        // 3) Collect unanswered conditions in remaining rulesets excluding already (asked signatures) and (equal with true answrer)
        var unanswered = _pp.Conditions
            .Where(c => c.RuleSets.Overlaps(remainingRulesets))
            .Where(c => !answers.ContainsKey(c.QuestionId))
            .Where(c => !answeredSignatures.Contains(c.Signature))
            .Where(c => !resolvedVectors.Contains(c.VectorId))
            .ToList();

        // If no more questions -> return promotions
        //if (!unanswered.Any())
        //{
        var promos = await GetMatchingPromotionsAsync(remainingRulesets);
             new DecisionResult(null, remainingRulesets.ToList(), promos);
        //}

        // 4) Merge equivalent conditions by signature 
        var merged = unanswered
            .GroupBy(c => c.Signature, StringComparer.OrdinalIgnoreCase)
            .Select(g => MergeGroup(g.ToList()))
            .ToList();

        // 5) Pick best question by information gain (entropy)
        var best = PickBestByInformationGain(merged, remainingRulesets);

        if (best == null)
        {
            var f = merged.First();
            var dtoF = new QuestionDto
            {
                QuestionId = f.QuestionId,
                VectorId = f.VectorId,
                Op = f.Op,
                RawValue = f.RawValue,
                Text = f.QuestionText
            };
            return new DecisionResult(dtoF, remainingRulesets.ToList(), promos);
        }

        var dto = new QuestionDto
        {
            QuestionId = best.QuestionId,
            VectorId = best.VectorId,
            Op = best.Op,
            RawValue = best.RawValue,
            Text = best.QuestionText
        };

        return new DecisionResult(dto, remainingRulesets.ToList(), promos);
    }

    private Condition MergeGroup(List<Condition> group)
    {
        var first = group.First();
        var merged = new Condition
        {
            QuestionId = first.QuestionId,
            VectorId = first.VectorId,
            Op = first.Op,
            RawValue = first.RawValue,
            RawValuesList = first.RawValuesList,
            QuestionText = first.QuestionText
        };

        foreach (var c in group)
            foreach (var rs in c.RuleSets)
                merged.RuleSets.Add(rs);

        if (merged.Op == Operator.In)
        {
            var union = group.SelectMany(x => x.RawValuesList).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            merged.RawValuesList = union;
            merged.RawValue = string.Join(",", union);
            merged.QuestionText = $"Is your vector {merged.VectorId} one of {merged.RawValue}?";
        }

        return merged;
    }

    private HashSet<string> ComputeRemainingRuleSets(Dictionary<int, bool> answers)
    {
        var all = _pp.Conditions.SelectMany(c => c.RuleSets).Distinct().ToList();
        var remaining = new HashSet<string>(all);

        if (!answers.Any()) return remaining;

        // A ruleset survives unless any answered condition belonging to it was answered NO.
        var survivors = new List<string>();
        foreach (var rs in all)
        {
            var rsConds = _pp.Conditions.Where(c => c.RuleSets.Contains(rs)).ToList();
            bool disqualified = false;
            foreach (var cond in rsConds)
            {
                if (answers.TryGetValue(cond.QuestionId, out var ans))
                {
                    if (!ans) // user answered NO to a condition that this ruleset requires
                    {
                        disqualified = true;
                        break;
                    }
                }
            }
            if (!disqualified) survivors.Add(rs);
        }

        return survivors.ToHashSet();
    }

    // option a
    //private Condition? PickBestByInformationGain(List<Condition> options, HashSet<string> remaining)
    //{
    //    if (!options.Any() || remaining.Count <= 1) return options.FirstOrDefault();

    //    // entropy before: assume uniform over remaining rulesets -> H = log2(n)
    //    double entropyBefore = Math.Log2(remaining.Count);

    //    double bestGain = double.MinValue;
    //    Condition? best = null;

    //    foreach (var cond in options)
    //    {
    //        int yesCount = cond.RuleSets.Count(rs => remaining.Contains(rs));
    //        int noCount = remaining.Count - yesCount;

    //        if (yesCount == 0 || noCount == 0) continue;

    //        double pYes = (double)yesCount / remaining.Count;
    //        double pNo = 1 - pYes;

    //        double entYes = EntropyForProportion(pYes);
    //        double entNo = EntropyForProportion(pNo);

    //        double expected = pYes * entYes + pNo * entNo;
    //        double gain = entropyBefore - expected;

    //        if (gain > bestGain)
    //        {
    //            bestGain = gain;
    //            best = cond;
    //        }
    //    }

    //    return best;
    //}

    // Binary entropy for proportion p
    //private double EntropyForProportion(double p)
    //{
    //    if (p <= 0 || p >= 1) return 0;
    //    return -p * Math.Log2(p) - (1 - p) * Math.Log2(1 - p);
    //}


    private Condition? PickBestByInformationGain(List<Condition> options, HashSet<string> remaining,
    IDictionary<string, double>? rulesetWeights = null, double questionCostAlpha = 0.0)
    {
        // rulesetWeights: optional map ruleSetId -> weight (default 1.0 each)
        // questionCostAlpha: 0 => ignore cost, >0 penalize expensive questions (cost must be provided per-condition if used)

        if (options == null || options.Count == 0 || remaining.Count <= 1)
            return options.FirstOrDefault();

        // prepare weights for remaining rulesets
        rulesetWeights ??= remaining.ToDictionary(r => r, r => 1.0);
        double totalWeight = remaining.Sum(rs => rulesetWeights.TryGetValue(rs, out var w) ? w : 1.0);

        // EntropyBefore computed from actual distribution over remaining ruleSets (using weights)
        double entropyBefore = EntropyOfDistribution(remaining.Select(rs => rulesetWeights.TryGetValue(rs, out var w) ? w : 1.0).ToList());

        double bestScore = double.MinValue;
        Condition? best = null;

        foreach (var cond in options)
        {
            // Determine how remaining ruleSets split for this condition
            // For binary questions (IN / Equal / etc.) we model two branches: YES (condition holds) and NO.
            var yesList = cond.RuleSets.Where(rs => remaining.Contains(rs)).ToList();
            double yesWeight = yesList.Sum(rs => rulesetWeights.TryGetValue(rs, out var w) ? w : 1.0);
            double noWeight = totalWeight - yesWeight;

            // If splitting produces empty branch, skip (no information)
            if (yesWeight <= 0 || noWeight <= 0) continue;

            // Build distributions inside each branch:
            // For "yes" branch: distribution of individual ruleSets weights (normalized by yesWeight)
            var yesDist = yesList.Select(rs => rulesetWeights.TryGetValue(rs, out var w) ? w : 1.0).ToList();
            var noList = remaining.Except(yesList).ToList();
            var noDist = noList.Select(rs => rulesetWeights.TryGetValue(rs, out var w) ? w : 1.0).ToList();

            double entYes = EntropyOfDistribution(yesDist);
            double entNo = EntropyOfDistribution(noDist);

            // expected entropy after asking this question
            double expected = (yesWeight / totalWeight) * entYes + (noWeight / totalWeight) * entNo;

            double infoGain = entropyBefore - expected;

            // compute split info (for Gain Ratio), avoid log(0)
            double splitInfo = -SafeLog2(yesWeight / totalWeight) * (yesWeight / totalWeight)
                             - SafeLog2(noWeight / totalWeight) * (noWeight / totalWeight);
            // if splitInfo == 0, set ratio to infoGain (avoid div by zero)
            double gainRatio = splitInfo > 0 ? infoGain / splitInfo : infoGain;

            // Optional: if Condition has a 'Cost' property, penalize by cost^alpha
            double cost = (cond is ICostlyCondition cc) ? Math.Max(0.0001, cc.Cost) : 1.0;
            double penalizedScore = gainRatio / Math.Pow(cost, questionCostAlpha);

            // Tie-breaker heuristics: prefer questions that touch more remaining ruleSets
            // and prefer smaller RawValue (shorter text) — pack into score
            double coverageBonus = (double)yesList.Count / Math.Max(1, remaining.Count); // 0..1
            double lengthPenalty = 1.0 / (1.0 + (cond.RawValue?.Length ?? 0) / 50.0); // 1..~0

            double finalScore = penalizedScore + 0.1 * coverageBonus + 0.01 * lengthPenalty;

            if (finalScore > bestScore)
            {
                bestScore = finalScore;
                best = cond;
            }
        }

        return best;
    }

    // Helpers:
    private static double SafeLog2(double x)
    {
        if (x <= 0) return 0.0;
        return Math.Log(x, 2);
    }

    // Entropy given a list of positive (non-negative) weights
    private static double EntropyOfDistribution(List<double> weights)
    {
        double sum = weights.Sum();
        if (sum <= 0) return 0;
        double h = 0.0;
        foreach (var w in weights)
        {
            if (w <= 0) continue;
            double p = w / sum;
            h -= p * Math.Log2(p);
        }
        return h;
    }

    // optional interface if you want per-question cost
    public interface ICostlyCondition
    {
        double Cost { get; }
    }


    private async Task<List<int>> GetMatchingPromotionsAsync(HashSet<string> remaining)
    {
        if (!remaining.Any()) return new List<int>();
        var promos = await _db.Promotions
            .AsNoTracking()
            .Where(p => p.RuleSet != null && remaining.Contains(p.RuleSet))
            .Select(p => p.PromotionId)
            .ToListAsync();
        return promos;
    }
}
