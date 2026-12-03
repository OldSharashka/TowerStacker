using System.Collections.Generic;

namespace Tower.Core
{
    /// <summary>白盒卡池：6 张。新增卡只需在这里登记 + 在 Create 里加一个分支。</summary>
    public static class CardCatalog
    {
        public const string ThirdDoubleId = "third_double";
        public const string DiagSameId = "diag_same";
        public const string EmptyBonusId = "empty_bonus";
        public const string EdgePlusId = "edge_plus";
        public const string ComboId = "combo";
        public const string FirstPlusId = "first_plus";

        /// <summary>卡牌贡献的规则 id（视图层拼来源文案时用）。</summary>
        public const string DiagSameRule = "C.DiagSame";
        public const string EmptyBonusRule = "C.EmptyBonus";
        public const string FirstPlusRule = "C.FirstPlus";

        public static readonly CardDefinition ThirdDouble = new CardDefinition(
            ThirdDoubleId, "第三颗翻倍", CardKind.Multiply, 2,
            amount => $"本回合第 3 栋建筑得分 ×{amount}");

        public static readonly CardDefinition DiagSame = new CardDefinition(
            DiagSameId, "斜同数", CardKind.AddRule, 1,
            amount => $"每个角相邻的同类建筑 +{amount}");

        public static readonly CardDefinition EmptyBonus = new CardDefinition(
            EmptyBonusId, "空手补偿", CardKind.Delayed, 6,
            amount => $"上回合 0 分时，首栋建筑 +{amount}");

        public static readonly CardDefinition EdgePlus = new CardDefinition(
            EdgePlusId, "边同数", CardKind.ModifyRule, 1,
            amount => $"每个边相邻的同类建筑额外 +{amount}");

        public static readonly CardDefinition Combo = new CardDefinition(
            ComboId, "连击", CardKind.ModifyRule, 2,
            amount => $"连续 2 次边邻同类后，下次连续命中 +{amount}");

        public static readonly CardDefinition FirstPlus = new CardDefinition(
            FirstPlusId, "首栋加分", CardKind.ModifyRule, 2,
            amount => $"首栋建筑命中边邻同类时 +{amount}");

        public static readonly IReadOnlyList<CardDefinition> All = new List<CardDefinition>
        {
            ThirdDouble,
            DiagSame,
            EmptyBonus,
            EdgePlus,
            Combo,
            FirstPlus,
        };

        public static ICardEffect Create(string id)
        {
            switch (id)
            {
                case ThirdDoubleId: return new ThirdDoubleCard();
                case DiagSameId: return new DiagSameCard();
                case EmptyBonusId: return new EmptyBonusCard();
                case EdgePlusId: return new EdgePlusCard();
                case ComboId: return new ComboCard();
                case FirstPlusId: return new FirstPlusCard();
                default: return null;
            }
        }

        public static CardDefinition Find(string id)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Id == id) return All[i];
            }
            return null;
        }
    }
}
