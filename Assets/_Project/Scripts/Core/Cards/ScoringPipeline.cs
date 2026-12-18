using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    /// <summary>
    /// 计分管线：基础 R1/R2 → 加法类卡 → 乘法类卡。联动卡决定生效等级与结算次数。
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
            IReadOnlyList<ICardEffect> cards,
            int? firstPlacedCell = null,
            bool includeCardActivations = false)
        {
            ScoringResult baseResult = Scorer.Evaluate(topology, run, cellId, value, config);
            var contributions = new List<ScoreContribution>(baseResult.Contributions);
            var context = new PlacementContext(topology, run, cellId, value, dieIndex, firstPlacedCell);

            var triggered = includeCardActivations ? new List<string>() : null;

            ScoreContribution[] sources = null;
            BigInteger subtotal = 0;
            if (cards != null)
            {
                bool hasMultiplier = false;
                bool hasReinforcement = false;
                bool echoFirstPlacement = false;
                foreach (ICardEffect card in cards)
                {
                    hasMultiplier |= card?.Kind == CardKind.Multiply;
                    hasReinforcement |= card?.Id == CardCatalog.ReinforcementId;
                    echoFirstPlacement |= dieIndex == 0 && card?.Id == CardCatalog.EchoId;
                }

                ApplyCards(cards, context, contributions, hasReinforcement, echoFirstPlacement, triggered, multiply: false);
                if (includeCardActivations && hasMultiplier)
                {
                    subtotal = Sum(contributions);
                    if (subtotal > 0) sources = contributions.ToArray();
                }
                ApplyCards(cards, context, contributions, hasReinforcement, echoFirstPlacement, triggered, multiply: true);
            }

            BigInteger total = Sum(contributions);
            ScoreMultiplier multiplier = null;
            if (sources != null && total > subtotal && total % subtotal == 0)
                multiplier = new ScoreMultiplier(sources, subtotal, total / subtotal);
            return new ScoringResult(total, contributions, triggered, multiplier);
        }

        private static void ApplyCards(IReadOnlyList<ICardEffect> cards, PlacementContext context,
            List<ScoreContribution> contributions, bool hasReinforcement, bool echoFirstPlacement,
            List<string> triggered, bool multiply)
        {
            foreach (ICardEffect card in cards)
            {
                if (card == null || card.Kind == CardKind.Support || (card.Kind == CardKind.Multiply) != multiply)
                    continue;

                int level = CardCatalog.EffectiveLevel(card.Id, card.Level, hasReinforcement);
                BigInteger before = triggered != null ? Sum(contributions) : BigInteger.Zero;
                card.Modify(context, contributions, level);
                BigInteger after = triggered != null ? Sum(contributions) : BigInteger.Zero;
                if (echoFirstPlacement) card.Modify(context, contributions, level);
                if (triggered == null || after <= before) continue;

                triggered.Add(card.Id);
                if (echoFirstPlacement && Sum(contributions) > after && !triggered.Contains(CardCatalog.EchoId))
                    triggered.Add(CardCatalog.EchoId);

                if (level != card.Level && !triggered.Contains(CardCatalog.ReinforcementId))
                {
                    CardDefinition definition = CardCatalog.Find(card.Id);
                    if (definition != null && definition.AmountAt(level) > definition.AmountAt(card.Level))
                        triggered.Add(CardCatalog.ReinforcementId);
                }
            }
        }

        private static BigInteger Sum(List<ScoreContribution> contributions)
        {
            BigInteger total = 0;
            foreach (ScoreContribution hit in contributions) total += hit.Amount;
            return total;
        }
    }
}
