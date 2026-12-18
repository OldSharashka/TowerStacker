using System.Collections.Generic;
using System.Numerics;
using Tower.Core;
using UnityEngine;

namespace Tower.Unity.View
{
    // All times are relative to this placement. A new drag can take the HUD back
    // while the previous placement's world labels finish independently.
    internal sealed class ScoreSequence
    {
        internal enum Tier { None, Basic, Spark, Ring, Converge }

        internal static Tier Strength(BigInteger score) =>
            score >= 20 ? Tier.Converge : score >= 10 ? Tier.Ring :
            score >= 5 ? Tier.Spark : score > 0 ? Tier.Basic : Tier.None;

        private readonly PlacementResult result;
        private readonly float start;
        private readonly float interval;
        private readonly float multiplyAt;
        private readonly List<string> lit = new();
        private readonly string[] sums;
        private readonly string formula;
        private int shown = -1;
        internal readonly float Resolve;
        internal readonly float End;
        internal readonly Tier Level;
        internal IReadOnlyList<ScoreContribution> Sources => result.Multiplier?.Sources ?? result.Contributions;
        internal float HitAt(int index) => PlacementLanding.ScoreStart + index * interval;

        internal ScoreSequence(PlacementResult placement, float spacing)
        {
            result = placement;
            start = Time.time;
            interval = spacing;
            Level = Strength(result.Score);
            float lastHit = HitAt(Sources.Count - 1);
            multiplyAt = lastHit + .14f;
            Resolve = result.Multiplier == null ? lastHit + (Sources.Count > 1 ? .065f : 0f) : multiplyAt + .19f;
            End = Resolve + (result.Multiplier == null ? .35f : .43f);

            sums = new string[Sources.Count];
            BigInteger running = 0;
            for (int i = 0; i < Sources.Count; i++)
            {
                running += Sources[i].Amount;
                sums[i] = $"+{running}";
            }
            if (result.Multiplier != null)
                formula = $"{result.Multiplier.Subtotal} × {result.Multiplier.Factor}";
        }

        // The list is restricted to cards recorded by Core. Folded bonuses share
        // the matching source beat; separate C.* entries keep their own beat.
        private void LightCards(CardBarView bar, int hit, bool multiply)
        {
            if (!bar || result.TriggeredCardIds.Count == 0) return;
            if (multiply || hit == 0) lit.Clear();
            var rule = Sources[hit].RuleId;
            foreach (var id in result.TriggeredCardIds)
            {
                if (lit.Contains(id)) continue;
                bool multiplier = CardCatalog.Find(id)?.Kind == CardKind.Multiply;
                if (multiplier)
                {
                    if (multiply) lit.Add(id);
                    continue;
                }
                if (multiply) continue;
                if (rule == "C." + id ||
                    id == CardCatalog.EdgePlusId && rule == Scorer.RuleOrthoSame ||
                    id == CardCatalog.DiagDiffId && rule == Scorer.RuleDiagDiff ||
                    id == CardCatalog.ComboId && HasPriorHit(hit, rule))
                    lit.Add(id);
            }
            if (lit.Count > 0)
            {
                foreach (var id in result.TriggeredCardIds)
                    if (!lit.Contains(id) && (id == CardCatalog.ReinforcementId || !multiply && id == CardCatalog.EchoId))
                        lit.Add(id);
            }
            bar.HighlightTriggeredCards(lit);
        }

        private bool HasPriorHit(int hit, string rule)
        {
            if (rule != Scorer.RuleOrthoSame && rule != Scorer.RuleDiagDiff) return false;
            for (int i = 0; i < hit; i++)
                if (Sources[i].RuleId == rule) return true;
            return false;
        }

        internal bool Tick(HudView hud, CardBarView bar, TowerAudio audio)
        {
            float age = Time.time - start;
            if (age >= End) return false;
            if (age < PlacementLanding.ScoreStart) return true;

            int index = 0;
            while (index + 1 < Sources.Count && age >= HitAt(index + 1)) index++;
            bool multiply = formula != null && age >= multiplyAt;
            bool final = age >= Resolve;
            int stage = final ? Sources.Count + 1 : multiply ? Sources.Count : index;
            if (stage != shown)
            {
                if (multiply && shown < Sources.Count) audio?.PlayContribution(true, .88f);
                for (int i = shown + 1; i <= index; i++) LightCards(bar, i, false);
                if (multiply && shown < Sources.Count) LightCards(bar, index, true);
                shown = stage;
                string label = multiply ? formula : final ? "本次得分" : "小计";
                string value = final ? $"+{result.Score}" : multiply ? string.Empty : sums[index];
                hud.SetReceipt(label, value, multiply, final, Level);
            }
            float beat = final ? Resolve : multiply ? multiplyAt : PlacementLanding.ScoreStart;
            float t = Mathf.Clamp01((age - beat) / .21f);
            float punch = final && Level >= Tier.Spark ? (Level == Tier.Converge ? .22f : .13f) : .045f;
            hud.AnimateReceipt(Mathf.Clamp01((End - age) / .095f), 1 + punch * Mathf.Sin(t * Mathf.PI) * (1 - .45f*t));
            return true;
        }
    }
}