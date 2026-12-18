using System.Collections.Generic;
using System.Numerics;
using System.Linq;
using NUnit.Framework;
using Tower.Core;

namespace Tower.Tests
{
    /// <summary>首测卡牌池的抽取、升级和计分测试。</summary>
    public class CardTests
    {
        private BoardTopology _topo;

        [SetUp]
        public void SetUp()
        {
            _topo = BoardTopology.Build();
        }

        private TowerRun NewRun(bool cards, ulong seed = 42UL)
        {
            return new TowerRun(seed, _topo, ScoringConfig.Default,
                new RunSettings { EnableCards = cards });
        }

        private static ICardEffect[] Cards(params string[] ids)
        {
            var list = new ICardEffect[ids.Length];
            for (int i = 0; i < ids.Length; i++) list[i] = CardCatalog.Create(ids[i]);
            return list;
        }

        private void PlayUntilChoice(TowerRun run)
        {
            int guard = 0;
            while (!run.HasPendingCardChoice && !run.IsFinished && guard++ < 400)
            {
                List<int> cells = run.EmptyCellsOnCurrentFace();
                if (cells.Count == 0) break;
                run.Place(cells[0]);
            }
        }

        [Test]
        public void CardsDisabled_NoChoice()
        {
            TowerRun run = NewRun(false);
            run.Start();
            Assert.IsFalse(run.HasPendingCardChoice);
            Assert.AreEqual(0, run.CardChoicesMade);
        }

        [Test]
        public void CardsEnabled_FirstOfferAfterThreeCompletedTurns()
        {
            TowerRun run = NewRun(true);
            run.Start();

            for (int placed = 0; placed < 3 * run.Settings.DicePerTurn; placed++)
            {
                Assert.IsFalse(run.HasPendingCardChoice);
                Assert.IsEmpty(run.OfferedCards);
                run.Place(run.EmptyCellsOnCurrentFace()[0]);
            }

            Assert.AreEqual(3, run.State.TurnIndex);
            Assert.IsTrue(run.HasPendingCardChoice);
            Assert.AreEqual(3, run.OfferedCards.Count);

            var ids = new HashSet<string>();
            foreach (CardDefinition card in run.OfferedCards) ids.Add(card.Id);
            Assert.AreEqual(3, ids.Count, "一次三选一里不应有重复卡");
        }

        [Test]
        public void SameSeed_DrawsSameCards()
        {
            TowerRun a = NewRun(true, 777UL);
            TowerRun b = NewRun(true, 777UL);
            a.Start();
            b.Start();
            PlayUntilChoice(a);
            PlayUntilChoice(b);

            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(a.OfferedCards[i].Id, b.OfferedCards[i].Id);
            }
        }

        [Test]
        public void ChooseCard_KeepsAllCardsAndUpgradesDuplicates()
        {
            TowerRun run = NewRun(true);
            run.Start();
            var expected = new Dictionary<string, int>();
            PlayUntilChoice(run);

            while (!run.IsFinished)
            {
                Assert.IsTrue(run.HasPendingCardChoice);
                CardDefinition choice = run.OfferedCards[0];
                expected.TryGetValue(choice.Id, out int held);
                expected[choice.Id] = held + 1;

                int preview = run.PreviewCardLevel(choice);
                Assert.IsTrue(run.ChooseCard(0));
                Assert.IsFalse(run.HasPendingCardChoice);
                Assert.IsFalse(run.ChooseCard(0));
                Assert.AreEqual(held + 1, run.CardLevel(choice.Id));
                Assert.AreEqual(preview, run.EffectiveCardLevel(choice.Id));
                Assert.AreEqual(preview, run.State.CardHistory[run.CardChoicesMade - 1].LevelAfterChoice);
                PlayUntilChoice(run);
            }

            Assert.AreEqual(5, run.CardChoicesMade);
            Assert.AreEqual(expected.Count, run.OwnedCards.Count);
            foreach (ICardEffect card in run.OwnedCards)
            {
                Assert.AreEqual(expected[card.Id], card.Level);
                Assert.AreEqual(CardCatalog.Find(card.Id).Describe(card.Level), card.Describe(card.Level));
            }
        }

        [Test]
        public void LongerRun_StillOffersCardsAfterSixChoices()
        {
            var settings = new RunSettings { EnableCards = true, RoundsPerRun = 9, DicePerTurn = 1 };
            var run = new TowerRun(42UL, _topo, ScoringConfig.Default, settings);
            run.Start();
            PlayUntilChoice(run);

            while (!run.IsFinished)
            {
                Assert.IsTrue(run.ChooseCard(0));
                PlayUntilChoice(run);
            }

            Assert.AreEqual(17, run.CardChoicesMade);
            int held = 0;
            foreach (ICardEffect card in run.OwnedCards) held += card.Level;
            Assert.AreEqual(17, held);
        }

        [Test]
        public void CardsAreDrawnAfterEveryThreeCompletedTurns()
        {
            TowerRun run = NewRun(true);
            run.Start();

            PlayUntilChoice(run);
            while (!run.IsFinished)
            {
                Assert.IsTrue(run.ChooseCard(0));
                PlayUntilChoice(run);
            }

            var turns = new List<int>();
            foreach (CardChoiceRecord record in run.State.CardHistory) turns.Add(record.TurnIndex);

            CollectionAssert.AreEqual(new[] { 3, 6, 9, 12, 15 }, turns);
        }

        [Test]
        public void ThirdDouble_DoublesThirdDieOnly()
        {
            var state = new RunState();
            state.Place(Board.CellId(FaceId.Front, 0, 1), 2);
            state.Place(Board.CellId(FaceId.Front, 1, 0), 2);

            int cell = Board.CellId(FaceId.Front, 1, 1);
            ICardEffect[] cards = Cards(CardCatalog.ThirdDoubleId);

            BigInteger first = ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default, cards).Total;
            BigInteger third = ScoringPipeline.Evaluate(_topo, state, cell, 2, 2, ScoringConfig.Default, cards).Total;

            Assert.AreEqual(new BigInteger(4), first, "第一颗不变");
            Assert.AreEqual(new BigInteger(8), third, "第三颗翻倍");
        }

        [Test]
        public void DiagDiff_OnlyBoostsDifferentDiagonalAndUpgrades()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            int different = Board.CellId(FaceId.Front, 0, 0);
            state.Place(different, 3);
            state.Place(Board.CellId(FaceId.Front, 2, 2), 2);
            var cards = Cards(CardCatalog.DiagDiffId);
            cards[0].Upgrade();

            ScoringResult result = Score(state, cell, 2, cards);
            Assert.AreEqual(new BigInteger(3), result.Total);
            Assert.AreEqual(different, result.Contributions.Single().SourceCellId);
        }

        [Test]
        public void EdgePlus_AddsOnePerOrthoSame()
        {
            var state = new RunState();
            state.Place(Board.CellId(FaceId.Front, 0, 1), 2);

            int cell = Board.CellId(FaceId.Front, 1, 1);
            BigInteger without = ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default, null).Total;
            BigInteger with = ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default,
                Cards(CardCatalog.EdgePlusId)).Total;

            Assert.AreEqual(new BigInteger(2), without);
            Assert.AreEqual(new BigInteger(3), with);
        }


        [Test]
        public void FirstPlus_OnlyFirstDieWithR1Hit()
        {
            var state = new RunState();
            state.Place(Board.CellId(FaceId.Front, 0, 1), 2);

            int cell = Board.CellId(FaceId.Front, 1, 1);
            ICardEffect[] cards = Cards(CardCatalog.FirstPlusId);

            BigInteger first = ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default, cards).Total;
            BigInteger second = ScoringPipeline.Evaluate(_topo, state, cell, 2, 1, ScoringConfig.Default, cards).Total;

            Assert.AreEqual(new BigInteger(4), first, "第一颗：R1 2 分 + 卡 2 分");
            Assert.AreEqual(new BigInteger(2), second, "第二颗不触发");
        }

        [TestCase(1)]
        [TestCase(2)]
        public void Combo_CountsEdgeAndDiagonalHitsIndependently(int level)
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 1, 0), 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            state.Place(Board.CellId(FaceId.Front, 0, 2), 3);
            state.Place(Board.CellId(FaceId.Front, 2, 2), 2);
            state.Place(Board.CellId(FaceId.Front, 2, 0), 1);
            var cards = Cards(CardCatalog.MixedBlockId, CardCatalog.ComboId);
            if (level == 2) cards[1].Upgrade();

            ScoringResult result = Score(state, cell, 1, cards);
            CollectionAssert.AreEqual(new[] { 2, 2 + level }, result.Contributions
                .Where(hit => hit.RuleId == Scorer.RuleOrthoSame).Select(hit => (int)hit.Amount));
            CollectionAssert.AreEqual(new[] { 1, 1 + level, 1 + 2 * level }, result.Contributions
                .Where(hit => hit.RuleId == Scorer.RuleDiagDiff).Select(hit => (int)hit.Amount));
            Assert.AreEqual(new BigInteger(7 + 4 * level + 3), result.Total);
            Assert.AreEqual(result.Total, Score(state, cell, 1, cards).Total, "预览不改变命中计数");
        }


        [TestCase(CardCatalog.EdgePlusId, 3, 11)]
        [TestCase(CardCatalog.FirstPlusId, 6, 20)]
        public void AdditiveEffects_UseCardLevel(string id, int threeCopiesBonus, int levelNineTotal)
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 2);
            var cards = Cards(id);

            for (int count = 1; count < 3; count++) cards[0].Upgrade();
            Assert.AreEqual(new BigInteger(2 + threeCopiesBonus),
                ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default, cards).Total);

            for (int count = 3; count < 9; count++) cards[0].Upgrade();
            Assert.AreEqual(new BigInteger(levelNineTotal),
                ScoringPipeline.Evaluate(_topo, state, cell, 2, 0, ScoringConfig.Default, cards).Total);
        }

        [Test]
        public void ThirdDouble_IncreasesLinearlyAndMultipliesAdditiveBonuses()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 1, 0), 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            var cards = Cards(CardCatalog.ThirdDoubleId, CardCatalog.EdgePlusId,
                CardCatalog.ComboId, CardCatalog.MixedBlockId);
            cards[0].Upgrade();
            cards[1].Upgrade();

            Assert.AreEqual(new BigInteger(13), Score(state, cell, 1, cards).Total);
            Assert.AreEqual(new BigInteger(39), Score(state, cell, 1, cards, 2).Total);
            cards[0].Upgrade();
            Assert.AreEqual(new BigInteger(52), Score(state, cell, 1, cards, 2).Total);
            StringAssert.Contains("×4", cards[0].Describe(cards[0].Level));
        }

        [Test]
        public void PresentationKeepsTheOriginalSourcesAndCreditsOnlyTheFinalScore()
        {
            TowerRun run = NewRun(true);
            run.Start();
            var cards = Cards(CardCatalog.ThirdDoubleId, CardCatalog.EdgePlusId,
                CardCatalog.ComboId, CardCatalog.MixedBlockId);
            cards[0].Upgrade();
            cards[1].Upgrade();
            ((List<ICardEffect>)run.OwnedCards).AddRange(cards);
            int center = Board.CellId(run.CurrentFace, 1, 1);
            run.State.Place(Board.CellId(run.CurrentFace, 0, 0), 2);
            for (int i = 0; i < 3; i++) run.ForceDie(i, 1);
            run.Place(Board.CellId(run.CurrentFace, 0, 1));
            run.Place(Board.CellId(run.CurrentFace, 1, 0));
            BigInteger before = run.State.TotalScore;
            var preview = run.PreviewPlacement(center, includeCardActivations: true);
            var placed = run.Place(center);
            Assert.AreEqual(new BigInteger(39), placed.Score);
            Assert.AreEqual(preview.Total, placed.Score);
            Assert.AreEqual(before + placed.Score, run.State.TotalScore);
            CollectionAssert.AreEqual(preview.TriggeredCardIds, placed.TriggeredCardIds);
            Assert.AreEqual(new BigInteger(13), placed.Multiplier.Subtotal);
            Assert.AreEqual(new BigInteger(3), placed.Multiplier.Factor);
            Assert.AreEqual(4, placed.Multiplier.Sources.Count);
            for (int i = 0; i < placed.Contributions.Count; i++)
                Assert.AreEqual(placed.Multiplier.Sources[i].Amount * 3, placed.Contributions[i].Amount);
        }

        [Test]
        public void NoMultiplierForZeroOrAnUntriggeredCard()
        {
            int center = Board.CellId(FaceId.Front, 1, 1);
            var cards = Cards(CardCatalog.ThirdDoubleId);
            var state = new RunState();
            Assert.IsNull(ScoringPipeline.Evaluate(_topo, state, center, 1, 2, ScoringConfig.Default,
                cards, includeCardActivations: true).Multiplier);
            state.Place(Board.CellId(FaceId.Front, 1, 0), 1);
            Assert.IsNull(ScoringPipeline.Evaluate(_topo, state, center, 1, 0, ScoringConfig.Default,
                cards, includeCardActivations: true).Multiplier);
        }

        [Test]
        public void MixedBlock_RequiresBothBasicHitTypesAndPaysOnce()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 1, 0), 1);
            var cards = Cards(CardCatalog.MixedBlockId);
            cards[0].Upgrade();
            Assert.AreEqual(new BigInteger(4), Score(state, cell, 1, cards).Total);

            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            state.Place(Board.CellId(FaceId.Front, 2, 2), 2);
            AssertBonus(Score(state, cell, 1, cards), CardCatalog.MixedBlockId, cell, 6, 12);
        }

        [Test]
        public void CrossFaceTrade_RequiresScoringCrossFaceNeighborAndPaysOnce()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 0, 1);
            int ownEdge = _topo.Neighbors(cell).First(n => !n.IsDiagonal && Board.FaceOf(n.CellId) == FaceId.Front).CellId;
            int crossEdge = _topo.Neighbors(cell).First(n => !n.IsDiagonal && Board.FaceOf(n.CellId) != FaceId.Front).CellId;
            int crossDiagonal = _topo.Neighbors(cell).First(n => n.IsDiagonal && Board.FaceOf(n.CellId) != FaceId.Front).CellId;
            var cards = Cards(CardCatalog.CrossFaceTradeId);
            cards[0].Upgrade();

            state.Place(ownEdge, 1);
            state.Place(crossEdge, 2);
            Assert.AreEqual(new BigInteger(2), Score(state, cell, 1, cards).Total);

            state.Place(crossDiagonal, 2);
            AssertBonus(Score(state, cell, 1, cards), CardCatalog.CrossFaceTradeId, cell, 6, 9);
            AssertBonus(Score(state, cell, 2, cards), CardCatalog.CrossFaceTradeId, cell, 6, 8);
        }

        [Test]
        public void Relay_UsesActualFirstPlacementInPreviewAndScoring()
        {
            TowerRun run = RunWithChoices(new[] { CardCatalog.RelayId });
            int choice = run.OfferedCards.ToList().FindIndex(c => c.Id == CardCatalog.RelayId);
            Assert.IsTrue(run.ChooseCard(choice));
            run.OwnedCards.Single().Upgrade();

            FaceId face = run.CurrentFace;
            int first = Board.CellId(face, 1, 1);
            run.ForceDie(0, 1);
            run.ForceDie(1, 2);
            run.ForceDie(2, 3);
            Assert.AreEqual(BigInteger.Zero, run.Place(first).Score);
            int second = Board.CellId(face, 1, 2);
            CollectionAssert.IsEmpty(run.PreviewPlacement(Board.CellId(face, 0, 0)).Contributions
                .Where(hit => hit.RuleId == "C." + CardCatalog.RelayId));
            ScoringResult relayPreview = run.PreviewPlacement(second, includeCardActivations: true);
            ScoreContribution relayHit = relayPreview.Contributions.Single(hit => hit.RuleId == "C." + CardCatalog.RelayId);
            Assert.AreEqual(new BigInteger(6), relayHit.Amount);
            Assert.AreEqual(second, relayHit.SourceCellId);
            Assert.AreEqual(first, relayHit.SupportCellId);
            CollectionAssert.AreEqual(new[] { CardCatalog.RelayId }, relayPreview.TriggeredCardIds);
            PlacementResult placed = run.Place(second);
            Assert.AreEqual(relayPreview.Total, placed.Score);
            CollectionAssert.IsEmpty(run.PreviewPlacement(Board.CellId(face, 0, 1)).Contributions
                .Where(hit => hit.RuleId == "C." + CardCatalog.RelayId));
            run.Place(Board.CellId(face, 0, 1));
            Assert.AreEqual(0, run.PlacedThisTurn);
            int nextCell = run.EmptyCellsOnCurrentFace()[0];
            CollectionAssert.IsEmpty(run.EvaluatePlacement(nextCell, 2, 1).Contributions
                .Where(hit => hit.RuleId == "C." + CardCatalog.RelayId));
        }

        [Test]
        public void ThreeColor_RequiresTwoDistinctOtherTypesOnDiagonals()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            state.Place(Board.CellId(FaceId.Front, 0, 2), 2);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 3);
            var cards = Cards(CardCatalog.ThreeColorId);
            cards[0].Upgrade();
            Assert.AreEqual(new BigInteger(2), Score(state, cell, 1, cards).Total);

            state.Place(Board.CellId(FaceId.Front, 2, 2), 3);
            AssertBonus(Score(state, cell, 1, cards), CardCatalog.ThreeColorId, cell, 8, 11);
        }

        [Test]
        public void CardCatalog_ContainsElevenCards()
        {
            Assert.AreEqual(11, CardCatalog.All.Count);
            foreach (CardDefinition definition in CardCatalog.All)
                Assert.AreEqual(definition.Id, CardCatalog.Create(definition.Id).Id);
            Assert.IsNull(CardCatalog.Find("empty_bonus"));
            Assert.IsNull(CardCatalog.Find("diag_same"));
        }

        [Test]
        public void Echo_RepeatsEachTriggeredCardOnFirstPlacementOnly()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            var cards = Cards(CardCatalog.EchoId, CardCatalog.ThirdDoubleId, CardCatalog.RelayId,
                CardCatalog.EdgePlusId, CardCatalog.FirstPlusId, CardCatalog.MixedBlockId);

            ScoringResult first = Score(state, cell, 1, cards);
            Assert.AreEqual(new BigInteger(15), first.Total, "3 基础 + 2 × (1 边同数 + 2 首栋 + 3 混合)");
            Assert.AreEqual(2, first.Contributions.Count(hit => hit.RuleId == "C." + CardCatalog.FirstPlusId));
            Assert.AreEqual(2, first.Contributions.Count(hit => hit.RuleId == "C." + CardCatalog.MixedBlockId));
            Assert.AreEqual(first.Total, Score(state, cell, 1, cards).Total);
            Assert.AreEqual(new BigInteger(7), Score(state, cell, 1, cards, 1).Total);
            Assert.AreEqual(new BigInteger(14), Score(state, cell, 1, cards, 2).Total);
        }

        [Test]
        public void Reinforcement_AppliesToBothScoringPassesAndDoesNotUpgradeEchoEffect()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            var cards = Cards(CardCatalog.ThirdDoubleId, CardCatalog.EchoId, CardCatalog.EdgePlusId,
                CardCatalog.ReinforcementId, CardCatalog.MixedBlockId);

            Assert.AreEqual(new BigInteger(19), Score(state, cell, 1, cards).Total, "3 + 2 × (2 + 6)");
            Assert.AreEqual(new BigInteger(33), Score(state, cell, 1, cards, 2).Total, "(3 + 2 + 6) × 3");
            Assert.AreEqual(new BigInteger(19), Score(state, cell, 1, cards.Reverse().ToArray()).Total);
        }

        [Test]
        public void Reinforcement_BoostsOwnedCardsAndFutureSelectionsWithoutChangingBaseLevels()
        {
            var choices = new[] { CardCatalog.EdgePlusId, CardCatalog.ReinforcementId, CardCatalog.DiagDiffId };
            TowerRun run = RunWithChoices(choices);
            Assert.AreEqual(1, run.CardLevel(CardCatalog.EdgePlusId));
            Assert.AreEqual(2, run.EffectiveCardLevel(CardCatalog.EdgePlusId));
            Assert.AreEqual(1, run.EffectiveCardLevel(CardCatalog.ReinforcementId));
            Assert.AreEqual(2, run.PreviewCardLevel(CardCatalog.DiagDiff));
            Assert.AreEqual(3, run.PreviewCardLevel(CardCatalog.EdgePlus));

            int index = run.OfferedCards.ToList().FindIndex(card => card.Id == CardCatalog.DiagDiffId);
            Assert.IsTrue(run.ChooseCard(index));
            Assert.AreEqual(1, run.CardLevel(CardCatalog.DiagDiffId));
            Assert.AreEqual(2, run.EffectiveCardLevel(CardCatalog.DiagDiffId));
            Assert.AreEqual(2, run.State.CardHistory.Last().LevelAfterChoice);
            Assert.IsFalse(run.State.CardHistory.Last().WasUpgrade);
        }

        [TestCase(CardCatalog.EchoId)]
        [TestCase(CardCatalog.ReinforcementId)]
        public void UniqueCards_DisappearFromAllLaterOffers(string id)
        {
            TowerRun run = RunWithChoices(new[] { id });
            int index = run.OfferedCards.ToList().FindIndex(card => card.Id == id);
            Assert.IsTrue(run.ChooseCard(index));
            Assert.IsFalse(CardCatalog.Find(id).CanUpgrade);
            run.OwnedCards.Single().Upgrade();
            Assert.AreEqual(1, run.CardLevel(id));

            while (!run.IsFinished)
            {
                PlayUntilChoice(run);
                if (run.IsFinished) break;
                Assert.AreEqual(3, run.OfferedCards.Count);
                Assert.IsFalse(run.OfferedCards.Any(card => card.Id == id));
                Assert.IsTrue(run.ChooseCard(0));
            }

            Assert.AreEqual(5, run.CardChoicesMade);
        }

        // Return a run immediately before its final requested pick.
        private TowerRun RunWithChoices(IReadOnlyList<string> ids)
        {
            for (ulong seed = 1; seed <= 512; seed++)
            {
                TowerRun candidate = NewRun(true, seed);
                candidate.Start();
                PlayUntilChoice(candidate);
                for (int i = 0; i < ids.Count; i++)
                {
                    int index = candidate.OfferedCards.ToList().FindIndex(card => card.Id == ids[i]);
                    if (index < 0) break;
                    if (i == ids.Count - 1) return candidate;
                    candidate.ChooseCard(index);
                    PlayUntilChoice(candidate);
                }
            }

            Assert.Fail("No seed offered the required cards.");
            return null;
        }

        [Test]
        public void DragPreview_RecordsCardsThatIncreaseScoreIncludingEchoAndReinforcement()
        {
            var state = new RunState();
            int cell = Board.CellId(FaceId.Front, 1, 1);
            state.Place(Board.CellId(FaceId.Front, 0, 1), 1);
            state.Place(Board.CellId(FaceId.Front, 0, 0), 2);
            var cards = Cards(CardCatalog.EdgePlusId, CardCatalog.MixedBlockId, CardCatalog.EchoId,
                CardCatalog.ReinforcementId, CardCatalog.ThirdDoubleId, CardCatalog.ThreeColorId, CardCatalog.ComboId);

            ScoringResult first = ScoringPipeline.Evaluate(_topo, state, cell, 1, 0, ScoringConfig.Default,
                cards, includeCardActivations: true);
            CollectionAssert.AreEquivalent(new[] { CardCatalog.EdgePlusId, CardCatalog.MixedBlockId,
                CardCatalog.EchoId, CardCatalog.ReinforcementId }, first.TriggeredCardIds);
            Assert.AreEqual(Score(state, cell, 1, cards).Total, first.Total);

            ScoringResult third = ScoringPipeline.Evaluate(_topo, state, cell, 1, 2, ScoringConfig.Default,
                cards, includeCardActivations: true);
            CollectionAssert.AreEquivalent(new[] { CardCatalog.EdgePlusId, CardCatalog.MixedBlockId,
                CardCatalog.ThirdDoubleId, CardCatalog.ReinforcementId }, third.TriggeredCardIds);
            Assert.AreEqual(Score(state, cell, 1, cards, 2).Total, third.Total);
            Assert.IsNull(first.Multiplier);
            Assert.AreEqual(new BigInteger(3), third.Multiplier.Factor);
            Assert.AreEqual(third.Total, third.Multiplier.Subtotal * third.Multiplier.Factor);

            ScoringResult empty = ScoringPipeline.Evaluate(_topo, new RunState(), cell, 1, 0,
                ScoringConfig.Default, cards, includeCardActivations: true);
            Assert.IsEmpty(empty.TriggeredCardIds);
        }

        private ScoringResult Score(RunState state, int cell, int type, ICardEffect[] cards, int dieIndex = 0)
        {
            return ScoringPipeline.Evaluate(_topo, state, cell, type, dieIndex, ScoringConfig.Default, cards);
        }

        private static void AssertBonus(ScoringResult result, string cardId, int cell, int bonus, int total)
        {
            ScoreContribution cardHit = result.Contributions.Single(hit => hit.RuleId == "C." + cardId);
            Assert.AreEqual(new BigInteger(bonus), cardHit.Amount);
            Assert.AreEqual(cell, cardHit.SourceCellId);
            Assert.AreEqual(new BigInteger(total), result.Total);
        }

        [Test]
        public void Preview_EqualsActualWithCards()
        {
            TowerRun run = NewRun(true);
            run.Start();
            PlayUntilChoice(run);
            Assert.IsTrue(run.ChooseCard(0));

            int guard = 0;
            while (!run.IsFinished && guard++ < 200)
            {
                List<int> cells = run.EmptyCellsOnCurrentFace();
                BigInteger preview = -1;
                int chosen = -1;

                foreach (int cell in cells)
                {
                    BigInteger total = run.PreviewPlacement(cell).Total;
                    if (total > preview)
                    {
                        preview = total;
                        chosen = cell;
                    }
                }

                if (preview > 0)
                {
                    BigInteger actual = run.Place(chosen).Score;
                    Assert.AreEqual(preview, actual, "预览必须等于实际得分（含卡牌加成）");
                    return;
                }

                run.Place(cells[0]);
            }

            Assert.Fail("一整局没找到有分的落点");
        }
    }
}
