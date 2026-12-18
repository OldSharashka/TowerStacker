using System;
using System.Collections.Generic;
using System.Numerics;

namespace Tower.Core
{
    public enum TurnPhase
    {
        NotStarted,
        Placing,
        TurnEnded,
        RunEnded,
    }

    /// <summary>一局的规则参数。改这些不需要改代码。</summary>
    public sealed class RunSettings
    {
        public int DicePerTurn = 3;
        public int DiceMax = 3;          // 值域 1..DiceMax
        public int RerollsPerTurn = 1;
        public int TurnsPerRound = 6;
        public int RoundsPerRun = 3;
        public int TargetScore = 170;

        /// <summary>是否启用卡牌（默认关，保证旧单测与无卡模拟不受影响）。</summary>
        public bool EnableCards;

        public int TurnsPerRun => TurnsPerRound * RoundsPerRun;   // 18
        public int TotalCells => TurnsPerRun * DicePerTurn;        // 54
    }

    public sealed class PlacementResult
    {
        public readonly int CellId;
        public readonly int Value;
        public readonly BigInteger Score;
        public readonly IReadOnlyList<ScoreContribution> Contributions;
        public readonly bool TurnCompleted;
        public readonly IReadOnlyList<string> TriggeredCardIds;
        public readonly ScoreMultiplier Multiplier;

        public PlacementResult(int cellId, int value, BigInteger score,
            IReadOnlyList<ScoreContribution> contributions, bool turnCompleted,
            IReadOnlyList<string> triggeredCardIds = null, ScoreMultiplier multiplier = null)
        {
            CellId = cellId;
            Value = value;
            Score = score;
            Contributions = contributions;
            TurnCompleted = turnCompleted;
            TriggeredCardIds = triggeredCardIds ?? Array.Empty<string>();
            Multiplier = multiplier;
        }
    }

    /// <summary>
    /// 一局的驱动：轮次队列、掷骰、放置、计分、结束判定。
    /// 这是纯 C#，不依赖 UnityEngine，可在 EditMode 测试里直接跑。
    /// </summary>
    public sealed class TowerRun
    {
        public const int CardChoiceInterval = 3;

        public RunState State { get; }
        public BoardTopology Topology { get; }
        public ScoringConfig Scoring { get; }
        public RunSettings Settings { get; }

        public TurnPhase Phase { get; private set; } = TurnPhase.NotStarted;
        public FaceId CurrentFace { get; private set; }
        public int RerollsLeft { get; private set; }
        public int PlacedThisTurn { get; private set; }
        public bool IsFinished => Phase == TurnPhase.RunEnded;
        public bool IsSuccess => State.TotalScore >= State.TargetScore;

        private readonly DeterministicRandom _random;
        private readonly int[] _dice;
        private readonly List<FaceId> _roundQueue = new List<FaceId>(Board.FaceCount);
        private TurnRecord _currentRecord;

        private readonly List<ICardEffect> _ownedCards = new List<ICardEffect>();
        private readonly List<CardDefinition> _offered = new List<CardDefinition>(3);

        public IReadOnlyList<int> Dice => _dice;

        /// <summary>本局持有的卡牌，同名卡共用一个效果实例。</summary>
        public IReadOnlyList<ICardEffect> OwnedCards => _ownedCards;

        /// <summary>当前待选的三张卡（没有待选时为空）。</summary>
        public IReadOnlyList<CardDefinition> OfferedCards => _offered;

        public bool HasPendingCardChoice { get; private set; }

        public int CardChoicesMade => State.CardHistory.Count;

        /// <summary>新回合开始（含开局第一回合）。</summary>
        public event Action<TowerRun> TurnStarted;

        /// <summary>每放置一颗骰子触发一次，携带逐邻居的得分明细。</summary>
        public event Action<PlacementResult> Placed;

        public event Action<TowerRun> RunFinished;

        public TowerRun(ulong seed, BoardTopology topology, ScoringConfig scoring, RunSettings settings)
        {
            Topology = topology ?? throw new ArgumentNullException(nameof(topology));
            Scoring = scoring ?? throw new ArgumentNullException(nameof(scoring));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));

            if (Settings.TurnsPerRound != Board.FaceCount)
            {
                throw new ArgumentException("每轮回合数必须等于面数（6）");
            }
            if (Settings.TurnsPerRun * Settings.DicePerTurn != Board.CellCount)
            {
                throw new ArgumentException("回合数 × 每回合放置数必须等于 54");
            }

            State = new RunState
            {
                Seed = seed,
                TargetScore = Settings.TargetScore,
            };
            _random = new DeterministicRandom(seed);
            _dice = new int[Settings.DicePerTurn];
        }

        public void Start()
        {
            if (Phase != TurnPhase.NotStarted)
            {
                throw new InvalidOperationException("这一局已经开始过了");
            }

            State.TurnIndex = 0;
            State.RoundIndex = 0;
            StartTurn();
        }

        private void StartTurn()
        {
            if (State.TurnIndex >= Settings.TurnsPerRun)
            {
                Finish();
                return;
            }

            State.RoundIndex = State.TurnIndex / Settings.TurnsPerRound;

            if (_roundQueue.Count == 0)
            {
                _roundQueue.Clear();
                for (int i = 0; i < Board.FaceCount; i++)
                {
                    _roundQueue.Add((FaceId)i);
                }
                _random.Shuffle(_roundQueue);
            }

            CurrentFace = _roundQueue[0];
            _roundQueue.RemoveAt(0);

            for (int i = 0; i < _dice.Length; i++)
            {
                _dice[i] = _random.NextInt(1, Settings.DiceMax);
            }

            RerollsLeft = Settings.RerollsPerTurn;
            PlacedThisTurn = 0;
            Phase = TurnPhase.Placing;

            _currentRecord = new TurnRecord
            {
                TurnIndex = State.TurnIndex,
                Face = CurrentFace,
                Dice = (int[])_dice.Clone(),
            };

            TryDrawCardChoice();
            TurnStarted?.Invoke(this);
        }

        /// <summary>
        /// 完成 3 个回合后首次选卡，之后每完成 3 个回合抽 3 张不重复的卡。
        /// 抽卡放在 StartTurn 里，随机序列与 UI 操作无关；同 seed 必然同一组。
        /// </summary>
        private void TryDrawCardChoice()
        {
            if (!Settings.EnableCards || State.TurnIndex == 0) return;
            if (State.TurnIndex % CardChoiceInterval != 0) return;

            _offered.Clear();
            var eligible = new List<CardDefinition>(CardCatalog.All.Count);
            foreach (CardDefinition definition in CardCatalog.All)
                if (definition.CanUpgrade || CardLevel(definition.Id) == 0)
                    eligible.Add(definition);

            while (_offered.Count < 3 && eligible.Count > 0)
            {
                int index = _random.NextInt(eligible.Count);
                _offered.Add(eligible[index]);
                eligible.RemoveAt(index);
            }

            HasPendingCardChoice = _offered.Count > 0;
        }

        public int CardLevel(string id)
        {
            return _ownedCards.Find(card => card.Id == id)?.Level ?? 0;
        }

        public int EffectiveCardLevel(string id)
        {
            return CardCatalog.EffectiveLevel(id, CardLevel(id), CardLevel(CardCatalog.ReinforcementId) > 0);
        }

        public int PreviewCardLevel(CardDefinition definition)
        {
            int baseLevel = CardLevel(definition.Id);
            int selectedLevel = baseLevel == 0 || definition.CanUpgrade ? baseLevel + 1 : baseLevel;
            return CardCatalog.EffectiveLevel(definition.Id, selectedLevel, CardLevel(CardCatalog.ReinforcementId) > 0);
        }

        /// <summary>收下当前选牌中的一张。已有同名卡时将其升一级。</summary>
        public bool ChooseCard(int offeredIndex)
        {
            if (!HasPendingCardChoice) return false;
            if (offeredIndex < 0 || offeredIndex >= _offered.Count) return false;

            CardDefinition definition = _offered[offeredIndex];
            ICardEffect effect = _ownedCards.Find(card => card.Id == definition.Id);
            bool wasUpgrade = effect != null;
            if (wasUpgrade && !definition.CanUpgrade) return false;
            if (effect == null)
            {
                effect = CardCatalog.Create(definition.Id);
                if (effect == null) return false;
                _ownedCards.Add(effect);
            }
            else
            {
                effect.Upgrade();
            }

            var record = new CardChoiceRecord
            {
                TurnIndex = State.TurnIndex,
                Offered = new string[_offered.Count],
                Chosen = definition.Id,
                LevelAfterChoice = EffectiveCardLevel(effect.Id),
                WasUpgrade = wasUpgrade,
            };
            for (int i = 0; i < _offered.Count; i++) record.Offered[i] = _offered[i].Id;
            State.CardHistory.Add(record);

            HasPendingCardChoice = false;
            _offered.Clear();
            return true;
        }

        /// <summary>按当前持有的卡牌算一次落子的得分；预览与正式结算共用。</summary>
        public ScoringResult EvaluatePlacement(int cellId, int value, int dieIndex, bool includeCardActivations = false)
        {
            int? firstPlacedCell = _currentRecord != null && _currentRecord.PlacedCells.Count > 0
                ? _currentRecord.PlacedCells[0]
                : (int?)null;
            return ScoringPipeline.Evaluate(Topology, State, cellId, value, dieIndex, Scoring, _ownedCards,
                firstPlacedCell, includeCardActivations);
        }

        /// <summary>预览：用当前这颗骰子的值算。</summary>
        public ScoringResult PreviewPlacement(int cellId, bool includeCardActivations = false)
        {
            int index = PlacedThisTurn;
            int value = index < _dice.Length ? _dice[index] : 0;
            return EvaluatePlacement(cellId, value, index, includeCardActivations);
        }

        /// <summary>
        /// 重掷：mask 的第 i 位对应第 i 颗骰子。每回合一次，且必须在放置任何骰子之前。
        /// </summary>
        public bool Reroll(int mask)
        {
            if (Phase != TurnPhase.Placing) return false;
            if (RerollsLeft <= 0) return false;
            if (PlacedThisTurn > 0) return false;
            if (mask == 0) return false;

            bool any = false;
            for (int i = PlacedThisTurn; i < _dice.Length; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                _dice[i] = _random.NextInt(1, Settings.DiceMax);
                any = true;
            }

            if (!any) return false;

            RerollsLeft--;
            _currentRecord.Dice = (int[])_dice.Clone();
            return true;
        }

        public PlacementResult Place(int cellId)
        {
            if (Phase != TurnPhase.Placing)
            {
                throw new InvalidOperationException($"当前阶段 {Phase} 不能放置");
            }
            if (cellId < 0 || cellId >= Board.CellCount)
            {
                throw new ArgumentOutOfRangeException(nameof(cellId));
            }
            if (Board.FaceOf(cellId) != CurrentFace)
            {
                throw new InvalidOperationException(
                    $"只能放在当前区域 {CurrentFace}，而 {cellId} 属于 {Board.FaceOf(cellId)}");
            }
            if (!State.IsEmpty(cellId))
            {
                throw new InvalidOperationException($"格 {cellId} 已经有数字 {State.ValueAt(cellId)}");
            }
            if (PlacedThisTurn >= _dice.Length)
            {
                throw new InvalidOperationException("本回合的骰子已经放完");
            }

            int dieIndex = PlacedThisTurn;
            int value = _dice[dieIndex];
            ScoringResult scoring = EvaluatePlacement(cellId, value, dieIndex, includeCardActivations: true);

            State.Place(cellId, value);
            State.TotalScore += scoring.Total;

            _currentRecord.PlacedCells.Add(cellId);
            _currentRecord.PlacedValues.Add(value);
            _currentRecord.Score += scoring.Total;
            _currentRecord.Cumulative = State.TotalScore;

            for (int i = 0; i < scoring.Contributions.Count; i++)
            {
                string rule = scoring.Contributions[i].RuleId;
                if (rule == Scorer.RuleOrthoSame) _currentRecord.EdgeSameHits++;
                else if (rule == Scorer.RuleDiagDiff) _currentRecord.DiagDiffHits++;
            }

            PlacedThisTurn++;
            bool turnCompleted = PlacedThisTurn >= _dice.Length;

            var result = new PlacementResult(
                cellId, value, scoring.Total, scoring.Contributions, turnCompleted,
                scoring.TriggeredCardIds, scoring.Multiplier);

            Placed?.Invoke(result);

            if (turnCompleted)
            {
                EndTurn();
            }

            return result;
        }

        /// <summary>
        /// 调试用：强制本回合某颗还没放的骰子点数（不消耗重掷次数）。
        /// </summary>
        public bool ForceDie(int index, int value)
        {
            if (Phase != TurnPhase.Placing) return false;
            if (index < PlacedThisTurn || index >= _dice.Length) return false;
            if (value < 1 || value > Settings.DiceMax) return false;

            _dice[index] = value;
            if (_currentRecord != null) _currentRecord.Dice = (int[])_dice.Clone();
            return true;
        }

        /// <summary>
        /// 调试用：把本回合剩下的骰子依次放到本面第一个空格。
        /// 只跳过一个回合——EndTurn 之后 TurnIndex 变了就停，不会连跳。
        /// </summary>
        public bool SkipTurn()
        {
            if (Phase != TurnPhase.Placing) return false;

            int targetTurn = State.TurnIndex;
            int guard = 0;

            while (Phase == TurnPhase.Placing
                   && State.TurnIndex == targetTurn
                   && guard++ < Board.CellsPerFace)
            {
                List<int> cells = EmptyCellsOnCurrentFace();
                if (cells.Count == 0) return false;
                Place(cells[0]);
            }

            return true;
        }

        private void EndTurn()
        {
            State.History.Add(_currentRecord);
            State.TurnIndex++;
            Phase = TurnPhase.TurnEnded;

            if (State.TurnIndex >= Settings.TurnsPerRun)
            {
                Finish();
                return;
            }

            StartTurn();
        }

        private void Finish()
        {
            Phase = TurnPhase.RunEnded;
            RunFinished?.Invoke(this);
        }

        /// <summary>当前面里可以放置的格（按 cellId 升序）。</summary>
        public List<int> EmptyCellsOnCurrentFace()
        {
            var list = new List<int>(Board.CellsPerFace);
            int baseId = (int)CurrentFace * Board.CellsPerFace;
            for (int i = 0; i < Board.CellsPerFace; i++)
            {
                if (State.IsEmpty(baseId + i)) list.Add(baseId + i);
            }
            return list;
        }
    }
}
