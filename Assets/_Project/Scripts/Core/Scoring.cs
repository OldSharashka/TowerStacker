using System;
using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    /// <summary>两条计分规则的系数。默认 2:1，依据见开发文档 2.7 的模拟。</summary>
    public sealed class ScoringConfig
    {
        /// <summary>R1：正交相邻且数字相同。</summary>
        public int EdgeSamePoints = 2;

        /// <summary>R2：对角相邻且数字不同。</summary>
        public int DiagDiffPoints = 1;

        public static ScoringConfig Default => new ScoringConfig();

        public static ScoringConfig Even => new ScoringConfig { EdgeSamePoints = 1, DiagDiffPoints = 1 };
    }

    /// <summary>
    /// 一次计分的单条来源。按邻居逐条给出，
    /// 这是「相邻格逐个跳出得分」效果的数据基础（见文档 3.7.4）。
    /// </summary>
    public readonly struct ScoreContribution
    {
        /// <summary>给出这个分的邻居格。</summary>
        public readonly int SourceCellId;

        public readonly string RuleId;
        public readonly BigInteger Amount;
        public readonly int? SupportCellId;

        public ScoreContribution(int sourceCellId, string ruleId, BigInteger amount, int? supportCellId = null)
        {
            SourceCellId = sourceCellId;
            RuleId = ruleId;
            Amount = amount;
            SupportCellId = supportCellId;
        }

        public ScoreContribution WithAmount(BigInteger amount) =>
            new ScoreContribution(SourceCellId, RuleId, amount, SupportCellId);

        public override string ToString() => $"{RuleId}+{Amount}@{SourceCellId}";
    }

    /// <summary>同次结算中乘算前的来源，供演出使用。正式入账仍只取 Total。</summary>
    public sealed class ScoreMultiplier
    {
        public readonly IReadOnlyList<ScoreContribution> Sources;
        public readonly BigInteger Subtotal;
        public readonly BigInteger Factor;

        internal ScoreMultiplier(ScoreContribution[] sources, BigInteger subtotal, BigInteger factor)
        {
            Sources = sources;
            Subtotal = subtotal;
            Factor = factor;
        }
    }

    public sealed class ScoringResult
    {
        public readonly BigInteger Total;
        public readonly ScoreMultiplier Multiplier;
        public readonly IReadOnlyList<ScoreContribution> Contributions;
        public readonly IReadOnlyList<string> TriggeredCardIds;

        public ScoringResult(BigInteger total, IReadOnlyList<ScoreContribution> contributions,
            IReadOnlyList<string> triggeredCardIds = null, ScoreMultiplier multiplier = null)
        {
            Total = total;
            Multiplier = multiplier;
            Contributions = contributions;
            TriggeredCardIds = triggeredCardIds ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// 计分：只看刚放下那一格自己的一圈，逐个邻居按关系给分。
    /// 正交 + 同数 = R1；对角 + 异数 = R2；其余 0 分。
    /// </summary>
    public static class Scorer
    {
        public const string RuleOrthoSame = "R1.OrthoSame";
        public const string RuleDiagDiff = "R2.DiagDiff";

        public static ScoringResult Evaluate(
            BoardTopology topology,
            RunState run,
            int cellId,
            int value,
            ScoringConfig config)
        {
            var contributions = new List<ScoreContribution>(BoardTopology.MaxNeighbors);
            BigInteger total = 0;

            foreach (Neighbor neighbor in topology.Neighbors(cellId))
            {
                int neighborValue = run.ValueAt(neighbor.CellId);
                if (neighborValue == FaceState.Empty) continue;

                if (!neighbor.IsDiagonal)
                {
                    if (neighborValue == value)
                    {
                        contributions.Add(new ScoreContribution(neighbor.CellId, RuleOrthoSame, config.EdgeSamePoints));
                        total += config.EdgeSamePoints;
                    }
                }
                else
                {
                    if (neighborValue != value)
                    {
                        contributions.Add(new ScoreContribution(neighbor.CellId, RuleDiagDiff, config.DiagDiffPoints));
                        total += config.DiagDiffPoints;
                    }
                }
            }

            return new ScoringResult(total, contributions);
        }
    }
}
