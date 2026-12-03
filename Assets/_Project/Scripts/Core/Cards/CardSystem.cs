using System;
using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    /// <summary>卡牌类型：新增规则 / 修改数值 / 乘区 / 延迟收益。</summary>
    public enum CardKind
    {
        AddRule,
        ModifyRule,
        Multiply,
        Delayed,
    }

    /// <summary>卡牌的基础数据与随叠加份数变化的效果说明。</summary>
    public sealed class CardDefinition
    {
        public readonly string Id;
        public readonly string Name;
        public readonly CardKind Kind;

        private readonly int _amountPerCard;
        private readonly Func<BigInteger, string> _describe;

        public CardDefinition(string id, string name, CardKind kind, int amountPerCard, Func<BigInteger, string> describe)
        {
            Id = id;
            Name = name;
            _describe = describe;
            _amountPerCard = amountPerCard;
            Kind = kind;
        }

        public BigInteger AmountAt(int stacks) => Kind == CardKind.Multiply
            ? BigInteger.Pow(_amountPerCard, stacks)
            : (BigInteger)_amountPerCard * stacks;

        public string Describe(int stacks) => _describe(AmountAt(stacks));
    }

    /// <summary>一次落子的上下文，交给卡牌修改得分用。预览和正式结算共用。</summary>
    public readonly struct PlacementContext
    {
        public readonly BoardTopology Topology;
        public readonly RunState Run;
        public readonly int CellId;
        public readonly int Value;
        public readonly int DieIndex;

        public PlacementContext(BoardTopology topology, RunState run, int cellId, int value, int dieIndex)
        {
            Topology = topology;
            Run = run;
            CellId = cellId;
            Value = value;
            DieIndex = dieIndex;
        }
    }

    /// <summary>
    /// 卡牌效果在本局内持续生效，同名卡累加份数。
    /// Modify 只读状态（预览会调用它），状态更新放在 OnPlacementScored。
    /// </summary>
    public interface ICardEffect
    {
        string Id { get; }
        string Name { get; }
        string Text { get; }
        CardKind Kind { get; }

        int StackCount { get; }
        void AddStack();

        /// <summary>向基础贡献里追加/修改；不得修改自身状态。</summary>
        void Modify(PlacementContext ctx, List<ScoreContribution> contributions);

        /// <summary>正式落子结算后更新状态（连击计数等）。预览不会调用。</summary>
        void OnPlacementScored(PlacementContext ctx, ScoringResult result);
    }

    /// <summary>一次三选一的记录，供复现与导出。</summary>
    public sealed class CardChoiceRecord
    {
        public int TurnIndex;
        public string[] Offered;
        public string Chosen;
        public int StackCount;
    }
}
