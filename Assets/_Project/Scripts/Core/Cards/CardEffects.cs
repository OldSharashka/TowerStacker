using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    internal abstract class CardEffectBase : ICardEffect
    {
        private readonly CardDefinition _definition;

        protected CardEffectBase(CardDefinition definition)
        {
            _definition = definition;
        }

        public string Id => _definition.Id;
        public string Name => _definition.Name;
        public string Describe(int effectiveLevel) => _definition.Describe(effectiveLevel);
        public int Level { get; private set; } = 1;
        protected BigInteger AmountAt(int effectiveLevel) => _definition.AmountAt(effectiveLevel);
        public CardKind Kind => _definition.Kind;

        public void Upgrade()
        {
            if (_definition.CanUpgrade) Level++;
        }

        public abstract void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel);

        protected void AddBonus(int cellId, List<ScoreContribution> contributions, int effectiveLevel,
            int? supportCellId = null)
        {
            contributions.Add(new ScoreContribution(cellId, "C." + Id, AmountAt(effectiveLevel), supportCellId));
        }
    }

    // Effects that change how the scoring cards are evaluated are handled by ScoringPipeline.
    internal sealed class SupportCard : CardEffectBase
    {
        public SupportCard(CardDefinition definition) : base(definition) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel) { }
    }

    internal sealed class ThirdDoubleCard : CardEffectBase
    {
        public ThirdDoubleCard() : base(CardCatalog.ThirdDouble) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            if (ctx.DieIndex != 2) return;

            BigInteger multiplier = AmountAt(effectiveLevel);
            for (int i = 0; i < contributions.Count; i++)
            {
                ScoreContribution c = contributions[i];
                contributions[i] = c.WithAmount(c.Amount * multiplier);
            }
        }
    }

    internal sealed class NeighborBonusCard : CardEffectBase
    {
        private readonly string _ruleId;

        public NeighborBonusCard(CardDefinition definition, string ruleId) : base(definition)
        {
            _ruleId = ruleId;
        }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            BigInteger bonus = AmountAt(effectiveLevel);
            for (int i = 0; i < contributions.Count; i++)
            {
                ScoreContribution hit = contributions[i];
                if (hit.RuleId == _ruleId)
                    contributions[i] = hit.WithAmount(hit.Amount + bonus);
            }
        }
    }

    internal sealed class ComboCard : CardEffectBase
    {
        public ComboCard() : base(CardCatalog.Combo) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            int edgeHits = 0;
            int diagonalHits = 0;
            BigInteger perHit = AmountAt(effectiveLevel);

            for (int i = 0; i < contributions.Count; i++)
            {
                ScoreContribution hit = contributions[i];
                int priorHits;
                if (hit.RuleId == Scorer.RuleOrthoSame) priorHits = edgeHits++;
                else if (hit.RuleId == Scorer.RuleDiagDiff) priorHits = diagonalHits++;
                else continue;

                contributions[i] = hit.WithAmount(hit.Amount + perHit * priorHits);
            }
        }
    }

    internal sealed class FirstPlusCard : CardEffectBase
    {
        public FirstPlusCard() : base(CardCatalog.FirstPlus) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            if (ctx.DieIndex == 0 && contributions.Exists(hit => hit.RuleId == Scorer.RuleOrthoSame))
                AddBonus(ctx.CellId, contributions, effectiveLevel);
        }
    }

    internal sealed class MixedBlockCard : CardEffectBase
    {
        public MixedBlockCard() : base(CardCatalog.MixedBlock) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            if (contributions.Exists(hit => hit.RuleId == Scorer.RuleOrthoSame) &&
                contributions.Exists(hit => hit.RuleId == Scorer.RuleDiagDiff))
                AddBonus(ctx.CellId, contributions, effectiveLevel);
        }
    }

    internal sealed class CrossFaceTradeCard : CardEffectBase
    {
        public CrossFaceTradeCard() : base(CardCatalog.CrossFaceTrade) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            FaceId face = Board.FaceOf(ctx.CellId);
            foreach (ScoreContribution hit in contributions)
            {
                if (hit.RuleId != Scorer.RuleOrthoSame && hit.RuleId != Scorer.RuleDiagDiff) continue;
                if (Board.FaceOf(hit.SourceCellId) == face) continue;

                AddBonus(ctx.CellId, contributions, effectiveLevel);
                return;
            }
        }
    }

    internal sealed class RelayCard : CardEffectBase
    {
        public RelayCard() : base(CardCatalog.Relay) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            if (ctx.DieIndex == 1 && ctx.FirstPlacedCell.HasValue &&
                ctx.Topology.AreAdjacent(ctx.CellId, ctx.FirstPlacedCell.Value, out bool diagonal) && !diagonal)
                AddBonus(ctx.CellId, contributions, effectiveLevel, ctx.FirstPlacedCell);
        }
    }

    internal sealed class ThreeColorCard : CardEffectBase
    {
        public ThreeColorCard() : base(CardCatalog.ThreeColor) { }

        public override void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel)
        {
            int firstOtherType = FaceState.Empty;
            foreach (ScoreContribution hit in contributions)
            {
                if (hit.RuleId != Scorer.RuleDiagDiff) continue;

                int otherType = ctx.Run.ValueAt(hit.SourceCellId);
                if (firstOtherType == FaceState.Empty)
                    firstOtherType = otherType;
                else if (firstOtherType != otherType)
                {
                    AddBonus(ctx.CellId, contributions, effectiveLevel);
                    return;
                }
            }
        }
    }
}
