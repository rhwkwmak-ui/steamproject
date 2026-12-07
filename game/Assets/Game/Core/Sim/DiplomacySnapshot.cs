using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Integer-only save DTOs (no doubles, so JSON round-trips exactly). Nation indices follow definition.leaders order.
    [Serializable] public sealed class PairSnapshot
    { public int a, b, tension, treaties; public long nonAggressionUntil, tradeChanged, pactChanged, allianceChanged, volume; public bool pending; public string reason; }
    [Serializable] public sealed class WarSnapshot
    { public int id, attacker, defender, cause, mediator, peaceOffer; public long attackers, defenders, sanctioners, left, start, mediationDeadline; public long[] lastAid; }
    [Serializable] public sealed class CallSnapshot
    { public int war, ally, caller; public long deadline; }
    [Serializable] public sealed class DiplomacySnapshot
    {
        public string[] nations;
        public int[] credibility, weariness, opinion, trust, sanction, giftBudget, coalition;
        public PairSnapshot[] pairs; public WarSnapshot[] wars; public CallSnapshot[] calls; public DiplomaticRecord[] log;
        public uint random; public int nextWarId; public long intervals;
    }

    internal static class DiplomacySave
    {
        internal static DiplomacySnapshot Capture(IntegratedWorld w)
        {
            var d = w.Diplomacy; int n = d.Count;
            var s = new DiplomacySnapshot
            {
                nations = new string[n], credibility = (int[])d.credibility.Clone(), weariness = (int[])d.weariness.Clone(), opinion = (int[])d.opinion.Clone(),
                trust = (int[])d.trust.Clone(), sanction = (int[])d.sanction.Clone(), giftBudget = (int[])d.giftBudget.Clone(), coalition = (int[])d.coalitionReported.Clone(),
                pairs = new PairSnapshot[d.pairs.Count], wars = new WarSnapshot[d.wars.Count], calls = new CallSnapshot[d.calls.Count], log = d.log.ToArray(),
                random = d.random, nextWarId = d.nextWarId, intervals = d.intervals
            };
            for (int i = 0; i < n; i++) s.nations[i] = w.Nations[i].Leader.id;
            for (int i = 0; i < d.pairs.Count; i++)
            {
                var p = d.pairs[i];
                s.pairs[i] = new PairSnapshot { a = p.A, b = p.B, tension = p.Tension, treaties = (int)p.Treaties, nonAggressionUntil = p.NonAggressionUntil, tradeChanged = p.lastChange[0], pactChanged = p.lastChange[1], allianceChanged = p.lastChange[2], volume = p.TradeVolume, pending = p.PendingFoodRequest, reason = p.LastReason };
            }
            for (int i = 0; i < d.wars.Count; i++)
            {
                var x = d.wars[i];
                s.wars[i] = new WarSnapshot { id = x.Id, attacker = x.Attacker, defender = x.Defender, cause = (int)x.Cause, mediator = x.Mediator, peaceOffer = x.PeaceOfferFrom, attackers = x.attackers, defenders = x.defenders, sanctioners = x.sanctioners, left = x.left, start = x.StartTick, mediationDeadline = x.MediationDeadline, lastAid = (long[])x.lastAid.Clone() };
            }
            for (int i = 0; i < d.calls.Count; i++) { var c = d.calls[i]; s.calls[i] = new CallSnapshot { war = c.WarId, ally = c.Ally, caller = c.Caller, deadline = c.Deadline }; }
            return s;
        }

        // Validates everything before writing into the fresh world's state; throws ArgumentException on any mismatch.
        internal static void Restore(IntegratedWorld w, DiplomacySnapshot s, long tick)
        {
            var d = w.Diplomacy; int n = d.Count; long all = (1L << n) - 1;
            if (s == null || s.nations == null || s.nations.Length != n || s.random == 0 || s.nextWarId < 1 || s.intervals < 0) throw new ArgumentException("Invalid diplomacy save.");
            for (int i = 0; i < n; i++) if (s.nations[i] != w.Nations[i].Leader.id) throw new ArgumentException("Diplomacy nation order changed.");
            Copy(s.credibility, d.credibility, 0, 100); Copy(s.weariness, d.weariness, 0, 100); Copy(s.opinion, d.opinion, 0, 100); Copy(s.trust, d.trust, 0, 100);
            Copy(s.sanction, d.sanction, 0, 3); Copy(s.giftBudget, d.giftBudget, 0, 10000); Copy(s.coalition, d.coalitionReported, 0, n);
            for (int i = 0; i < n; i++) if (d.sanction[i * n + i] != 0) throw new ArgumentException("Self sanction.");
            if (s.pairs == null || s.pairs.Length != d.pairs.Count) throw new ArgumentException("Invalid diplomacy pairs.");
            var seen = new HashSet<int>();
            foreach (var p in s.pairs)
            {
                if (p == null || p.a < 0 || p.b <= p.a || p.b >= n || !seen.Add(p.a * n + p.b) || p.tension < 0 || p.tension > 100 || p.treaties < 0 || p.treaties > 7 || p.volume < 0
                    || p.tradeChanged > tick || p.pactChanged > tick || p.allianceChanged > tick || p.nonAggressionUntil < 0 || (p.nonAggressionUntil > 0) != (((TreatyFlags)p.treaties & TreatyFlags.NonAggression) != 0)
                    || (p.reason != null && p.reason.Length > 4096)) throw new ArgumentException("Invalid diplomacy pair.");
                var pair = d.Pair(p.a, p.b);
                pair.Tension = p.tension; pair.Treaties = (TreatyFlags)p.treaties; pair.NonAggressionUntil = p.nonAggressionUntil; pair.TradeVolume = p.volume;
                pair.lastChange[0] = p.tradeChanged; pair.lastChange[1] = p.pactChanged; pair.lastChange[2] = p.allianceChanged; pair.PendingFoodRequest = p.pending; pair.LastReason = p.reason;
            }
            if (s.wars == null || s.calls == null || s.log == null || s.log.Length > DiplomacyState.LogLimit) throw new ArgumentException("Invalid diplomacy lists.");
            var ids = new HashSet<int>();
            foreach (var x in s.wars)
            {
                if (x == null || x.id < 1 || x.id >= s.nextWarId || !ids.Add(x.id) || x.attacker < 0 || x.attacker >= n || x.defender < 0 || x.defender >= n || x.attacker == x.defender
                    || x.cause < 0 || x.cause > 1 || x.mediator < -1 || x.mediator >= n || x.peaceOffer < -1 || x.peaceOffer >= n || x.start < 0 || x.start > tick || x.mediationDeadline < 0
                    || (x.attackers & ~all) != 0 || (x.defenders & ~all) != 0 || (x.attackers & x.defenders) != 0 || (x.attackers & War.Bit(x.attacker)) == 0 || (x.defenders & War.Bit(x.defender)) == 0
                    || (x.sanctioners & ~all) != 0 || (x.left & ~all) != 0 || (x.left & (x.attackers | x.defenders)) != 0 || x.lastAid == null || x.lastAid.Length != n) throw new ArgumentException("Invalid saved war.");
                var war = new War(x.id, x.attacker, x.defender, (WarCause)x.cause, x.start, n) { Mediator = x.mediator, MediationDeadline = x.mediationDeadline, PeaceOfferFrom = x.peaceOffer };
                war.attackers = x.attackers; war.defenders = x.defenders; war.sanctioners = x.sanctioners; war.left = x.left;
                for (int i = 0; i < n; i++) { if (x.lastAid[i] > tick) throw new ArgumentException("Invalid war aid tick."); war.lastAid[i] = x.lastAid[i]; }
                d.wars.Add(war);
            }
            foreach (var c in s.calls)
            {
                if (c == null || !ids.Contains(c.war) || c.ally < 0 || c.ally >= n || c.caller < 0 || c.caller >= n || c.ally == c.caller) throw new ArgumentException("Invalid alliance call.");
                d.calls.Add(new AllianceCall { WarId = c.war, Ally = c.ally, Caller = c.caller, Deadline = c.deadline });
            }
            foreach (var e in s.log)
            {
                if (e == null || e.tick < 0 || e.tick > tick || e.actor < -1 || e.actor >= n || e.target < -1 || e.target >= n || e.kind == null || e.text == null || e.text.Length > 4096) throw new ArgumentException("Invalid diplomacy log.");
                d.log.Add(e);
            }
            d.random = s.random; d.nextWarId = s.nextWarId; d.intervals = s.intervals;
            DiplomacyEngine.ComputePower(w);
        }
        private static void Copy(int[] source, int[] target, int min, int max)
        {
            if (source == null || source.Length != target.Length) throw new ArgumentException("Invalid diplomacy array length.");
            for (int i = 0; i < source.Length; i++) { if (source[i] < min || source[i] > max) throw new ArgumentException("Diplomacy value out of range."); target[i] = source[i]; }
        }

        // Version-1 saves (before diplomacy) only knew the player's 7 relations. Everything else starts from the rules.
        internal static void MigrateV1(IntegratedWorld w, RelationSnapshot[] relations, long tick)
        {
            var d = w.Diplomacy; int p = w.PlayerIndex; var seen = new HashSet<string>();
            foreach (var s in relations)
            {
                int o = s == null ? -1 : w.IndexOf(s.id);
                if (o < 0 || o == p || !seen.Add(s.id) || s.friendship < 0 || s.friendship > 100 || s.trust < 0 || s.trust > 100 || s.tension < 0 || s.tension > 100 || s.volume < 0 || s.changed > tick)
                    throw new ArgumentException("Invalid relationship save.");
                var pair = d.Pair(p, o);
                d.opinion[o * d.Count + p] = s.friendship; d.trust[o * d.Count + p] = s.trust;
                pair.Tension = s.tension; pair.Treaties = s.treaty ? TreatyFlags.Trade : TreatyFlags.None; pair.lastChange[0] = s.changed;
                pair.TradeVolume = s.volume; pair.LastReason = s.reason; pair.PendingFoodRequest = s.pending;
            }
            d.intervals = tick / w.Definition.diplomacy.intervalTicks;
        }
    }
}
