using System;
using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    /// <summary>卡牌类型：新增规则 / 修改数值 / 乘区 / 联动。</summary>
    public enum CardKind
    {
        AddRule,
        ModifyRule,
        Multiply,
        Support,
    }

    /// <summary>卡牌的基础数据与随等级变化的效果说明。</summary>
    public sealed class CardDefinition
    {
        public readonly string Id;
        public readonly string Name;
        public readonly CardKind Kind;
        public readonly bool CanUpgrade;

        private readonly int _amountPerCard;
        private readonly Func<BigInteger, string> _describe;

        public CardDefinition(string id, string name, CardKind kind, int amountPerCard,
            Func<BigInteger, string> describe, bool canUpgrade = true)
        {
            Id = id;
            Name = name;
            _describe = describe;
            _amountPerCard = amountPerCard;
            Kind = kind;
            CanUpgrade = canUpgrade;
        }

        public BigInteger AmountAt(int level) =>
            (BigInteger)_amountPerCard * level + (Kind == CardKind.Multiply ? 1 : 0);

        public string Describe(int level) => _describe(AmountAt(level));
    }

    /// <summary>一次落子的上下文，交给卡牌修改得分用。预览和正式结算共用。</summary>
    public readonly struct PlacementContext
    {
        public readonly BoardTopology Topology;
        public readonly RunState Run;
        public readonly int CellId;
        public readonly int Value;
        public readonly int DieIndex;
        public readonly int? FirstPlacedCell;

        public PlacementContext(BoardTopology topology, RunState run, int cellId, int value, int dieIndex,
            int? firstPlacedCell)
        {
            Topology = topology;
            Run = run;
            CellId = cellId;
            Value = value;
            DieIndex = dieIndex;
            FirstPlacedCell = firstPlacedCell;
        }
    }

    /// <summary>
    /// 卡牌效果在本局内持续生效，再次获得同名卡时升级。
    /// 预览和正式放置共用 Modify，效果只读取棋盘和当前回合。
    /// </summary>
    public interface ICardEffect
    {
        string Id { get; }
        string Name { get; }
        string Describe(int effectiveLevel);
        CardKind Kind { get; }

        int Level { get; }
        void Upgrade();

        /// <summary>向基础贡献里追加/修改；不得修改自身状态。</summary>
        void Modify(PlacementContext ctx, List<ScoreContribution> contributions, int effectiveLevel);
    }

    /// <summary>一次三选一的记录，供复现与导出。</summary>
    public sealed class CardChoiceRecord
    {
        public int TurnIndex;
        public string[] Offered;
        public string Chosen;
        public int LevelAfterChoice;
        public bool WasUpgrade;
    }
}
