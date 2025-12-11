using System.ComponentModel.DataAnnotations.Schema;

namespace PromoQ.Models;

public enum Operator
{
    Unknown = 0,
    Equal = 1,
    GreaterThan = 2,
    LessThan = 3,
    In = 4,
    NotEqual = 5,
    NotIn = 6,
    GreaterThanOrEqual = 7,
    LessThanOrEqual = 8
}

public enum PromoValueType
{
    Unknown = 0,
    Int = 1,
    String = 2,
    Double = 3,
    IntList = 4,
    StringList = 5,
    DoubleList = 6,
    Boolean = 7,
    DateTime = 8
}

public class Condition
{
    /// <summary>
    /// Stable question id assigned by the preprocessor (runtime-stable).
    /// </summary>
    public int QuestionId { get; set; }

    public int VectorId { get; set; }
    public Operator Op { get; set; }
    public string RawValue { get; set; } = string.Empty;

    // If RawValue is CSV (IN operator), parsed tokens:
    public string[] RawValuesList { get; set; } = System.Array.Empty<string>();

    // Distinct ruleset ids that reference this condition
    public HashSet<string> RuleSets { get; } = new();

    // Friendly text for the UI
    public string QuestionText { get; set; } = string.Empty;

    // Signature used for deduplication across conditions
    public string Signature =>
        $"{VectorId}|{(int)Op}|{(RawValue ?? string.Empty).Trim().ToLowerInvariant()}";
}

public class QuestionDto
{
    public int QuestionId { get; set; }
    public int VectorId { get; set; }
    public string Text { get; set; } = string.Empty;
    public Operator Op { get; set; }
    public string RawValue { get; set; } = string.Empty;
}

public class DecisionResult
{
    public QuestionDto? NextQuestion { get; set; }
    public List<string> RemainingRuleSets { get; set; } = new();
    public List<int> MatchingPromotions { get; set; } = new();

    public DecisionResult(QuestionDto? q, List<string> remaining, List<int> promos)
    {
        NextQuestion = q;
        RemainingRuleSets = remaining;
        MatchingPromotions = promos;
    }
}