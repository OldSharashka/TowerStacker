using System.Collections.Generic;

namespace Tower.Core
{
    /// <summary>首测卡池。</summary>
    public static class CardCatalog
    {
        public const string ThirdDoubleId = "third_double";
        public const string DiagDiffId = "diag_diff";
        public const string EdgePlusId = "edge_plus";
        public const string ComboId = "combo";
        public const string FirstPlusId = "first_plus";
        public const string MixedBlockId = "mixed_block";
        public const string CrossFaceTradeId = "cross_face_trade";
        public const string RelayId = "relay";
        public const string ThreeColorId = "three_color";
        public const string EchoId = "echo";
        public const string ReinforcementId = "reinforcement";

        public static readonly CardDefinition ThirdDouble = new CardDefinition(
            ThirdDoubleId, "第三颗翻倍", CardKind.Multiply, 1,
            amount => $"本回合第 3 栋建筑得分 ×{amount}");

        public static readonly CardDefinition DiagDiff = new CardDefinition(
            DiagDiffId, "角异数", CardKind.ModifyRule, 1,
            amount => $"每个角相邻的异类建筑额外 +{amount}");

        public static readonly CardDefinition EdgePlus = new CardDefinition(
            EdgePlusId, "边同数", CardKind.ModifyRule, 1,
            amount => $"每个边相邻的同类建筑额外 +{amount}");

        public static readonly CardDefinition Combo = new CardDefinition(
            ComboId, "连击", CardKind.ModifyRule, 1,
            amount => $"每次落子，同边与异角各自计次。每类第 2 次起依次 +{amount}、+{2 * amount}、+{3 * amount}……");

        public static readonly CardDefinition FirstPlus = new CardDefinition(
            FirstPlusId, "首栋加分", CardKind.ModifyRule, 2,
            amount => $"首栋建筑命中边邻同类时 +{amount}");

        public static readonly CardDefinition MixedBlock = new CardDefinition(
            MixedBlockId, "混合街区", CardKind.AddRule, 3,
            amount => $"同一次落子同时命中同类边邻和异类角邻，额外 +{amount}");

        public static readonly CardDefinition CrossFaceTrade = new CardDefinition(
            CrossFaceTradeId, "跨面通商", CardKind.AddRule, 3,
            amount => $"本次落子至少有一条基础得分来自另一面，额外 +{amount}");

        public static readonly CardDefinition Relay = new CardDefinition(
            RelayId, "接棒", CardKind.AddRule, 3,
            amount => $"本回合第二栋贴边放在第一栋旁，额外 +{amount}，任意类型均可");

        public static readonly CardDefinition ThreeColor = new CardDefinition(
            ThreeColorId, "三色交会", CardKind.AddRule, 4,
            amount => $"落子时，角邻同时有另外两种建筑，额外 +{amount}");

        public static readonly CardDefinition Echo = new CardDefinition(
            EchoId, "回响", CardKind.Support, 0,
            _ => "每回合首栋落地时，已触发的其他计分卡额外结算一次", canUpgrade: false);

        public static readonly CardDefinition Reinforcement = new CardDefinition(
            ReinforcementId, "强化", CardKind.Support, 0,
            _ => "其他卡牌生效等级 +1，之后获得的牌也生效", canUpgrade: false);

        public static readonly IReadOnlyList<CardDefinition> All = new List<CardDefinition>
        {
            ThirdDouble, DiagDiff, EdgePlus, Combo, FirstPlus,
            MixedBlock, CrossFaceTrade, Relay, ThreeColor, Echo, Reinforcement,
        };

        public static ICardEffect Create(string id)
        {
            switch (id)
            {
                case ThirdDoubleId: return new ThirdDoubleCard();
                case DiagDiffId: return new NeighborBonusCard(DiagDiff, Scorer.RuleDiagDiff);
                case EdgePlusId: return new NeighborBonusCard(EdgePlus, Scorer.RuleOrthoSame);
                case ComboId: return new ComboCard();
                case FirstPlusId: return new FirstPlusCard();
                case MixedBlockId: return new MixedBlockCard();
                case CrossFaceTradeId: return new CrossFaceTradeCard();
                case RelayId: return new RelayCard();
                case ThreeColorId: return new ThreeColorCard();
                case EchoId: return new SupportCard(Echo);
                case ReinforcementId: return new SupportCard(Reinforcement);
                default: return null;
            }
        }

        public static int EffectiveLevel(string id, int baseLevel, bool hasReinforcement)
        {
            return baseLevel + (baseLevel > 0 && hasReinforcement && id != ReinforcementId ? 1 : 0);
        }

        public static CardDefinition Find(string id)
        {
            foreach (CardDefinition card in All)
                if (card.Id == id) return card;
            return null;
        }
    }
}
