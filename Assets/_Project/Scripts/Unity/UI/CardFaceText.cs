using Tower.Core;

namespace Tower.Unity.View
{
    // Only the short copy lives here. The catalog supplies every level-dependent value.
    internal static class CardFaceText
    {
        internal static string Category(CardKind kind)
        {
            switch (kind)
            {
                case CardKind.AddRule: return "附加规则";
                case CardKind.Multiply: return "倍率";
                case CardKind.Support: return "联动";
                default: return "基础强化";
            }
        }

        internal static string Condition(CardDefinition card)
        {
            switch (card.Id)
            {
                case CardCatalog.EdgePlusId: return "每个贴边的同类街区";
                case CardCatalog.DiagDiffId: return "每个斜角的异类街区";
                case CardCatalog.ThirdDoubleId: return "本回合第 3 栋得分";
                case CardCatalog.ComboId: return "同边、异角各从第2次起";
                case CardCatalog.FirstPlusId: return "回合首栋与同类贴边";
                case CardCatalog.MixedBlockId: return "同时命中同边和异角";
                case CardCatalog.CrossFaceTradeId: return "有跨面基础得分";
                case CardCatalog.RelayId: return "第 2 栋贴边接首栋";
                case CardCatalog.ThreeColorId: return "斜角集齐另两类街区";
                case CardCatalog.EchoId: return "首栋触发的其他计分牌";
                case CardCatalog.ReinforcementId: return "其他卡牌的生效等级";
                default: return card.Name;
            }
        }

        internal static string Value(CardDefinition card, int level)
        {
            if (card.Id == CardCatalog.EchoId) return "再结算一次";
            if (card.Id == CardCatalog.ReinforcementId) return "+1";
            return (card.Kind == CardKind.Multiply ? "×" : "+") + card.AmountAt(level);
        }

        internal static string Gain(CardDefinition card, int level, int current, bool compact)
        {
            if (compact && card.Kind == CardKind.Support)
                return card.Id == CardCatalog.EchoId ? "+1次" : "+1级";
            string value = Value(card, level);
            if (compact) return value;
            if (current > 0) return Value(card, current) + " → " + value;
            if (card.Id == CardCatalog.ComboId) return "每次递增 " + value;
            return card.Kind == CardKind.AddRule || card.Kind == CardKind.ModifyRule
                ? "额外 " + value : value;
        }

        internal static string Example(CardDefinition card, int level)
        {
            var n = card.AmountAt(level);
            switch (card.Id)
            {
                case CardCatalog.EdgePlusId: return $"贴边有 2 个同类街区，这张牌额外加 {2*n} 分。";
                case CardCatalog.DiagDiffId: return $"斜角有 2 个异类街区，这张牌额外加 {2*n} 分。";
                case CardCatalog.ThirdDoubleId: return $"第三栋在倍率前得 5 分，结算为 {5*n} 分。";
                case CardCatalog.ComboId: return $"同一次落子有 3 个同类边邻，依次额外 +0、+{n}、+{2*n}。异类角邻另计。";
                case CardCatalog.FirstPlusId: return $"回合首栋同时贴边两个同类街区，也只额外加 {n} 分。";
                case CardCatalog.MixedBlockId: return $"例如商住区贴边商住区，斜角有温室，额外加 {n} 分。";
                case CardCatalog.CrossFaceTradeId: return $"有一处或多处跨面基础得分，这张牌都只额外加 {n} 分。";
                case CardCatalog.RelayId: return $"第二栋与首栋贴边，即使类型不同也额外加 {n} 分。";
                case CardCatalog.ThreeColorId: return $"商住区的斜角同时有工业区和生态区，额外加 {n} 分。";
                case CardCatalog.EchoId: return "每回合首栋触发边同数时，再加一次该牌的奖励。基础分只计一次。";
                case CardCatalog.ReinforcementId: return "已有和以后取得的其他牌都生效。例如三级边同数将按四级结算。";
                default: return card.Describe(level);
            }
        }
    }
}
