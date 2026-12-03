using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    /// <summary>
    /// 计分管线：基础 R1/R2 → 加法类卡（含新规则/延迟）→ 乘法类卡。
    /// 按 Kind 分两遍，卡牌持有顺序不影响结果。
    /// 预览与正式结算必须都走这里。
    /// </summary>
    public static class ScoringPipeline
    {
        public static ScoringResult Evaluate(
            BoardTopology topology,
            RunState run,
            int cellId,
            int value,
            int dieIndex,
            ScoringConfig config,
            IReadOnlyList<ICardEffect> cards)
        {
            ScoringResult baseResult = Scorer.Evaluate(topology, run, cellId, value, config);
            var contributions = new List<ScoreContribution>(baseResult.Contributions);
            var context = new PlacementContext(topology, run, cellId, value, dieIndex);

            if (cards != null)
            {
                // 先算所有加法/规则类，再统一乘，避免持有顺序影响结果
                for (int i = 0; i < cards.Count; i++)
                {
                    ICardEffect card = cards[i];
                    if (card != null && card.Kind != CardKind.Multiply) card.Modify(context, contributions);
                }

                for (int i = 0; i < cards.Count; i++)
                {
                    ICardEffect card = cards[i];
                    if (card != null && card.Kind == CardKind.Multiply) card.Modify(context, contributions);
                }
            }

            BigInteger total = 0;
            for (int i = 0; i < contributions.Count; i++) total += contributions[i].Amount;

            return new ScoringResult(total, contributions);
        }
    }
}
