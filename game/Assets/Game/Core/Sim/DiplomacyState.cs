using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    [Flags] public enum TreatyFlags { None = 0, Trade = 1, NonAggression = 2, Alliance = 4 }
    public enum TreatyKind { Trade = 0, NonAggression = 1, Alliance = 2 }
    public enum SanctionTier { None = 0, Warning = 1, Tariff = 2, Embargo = 3 }
    // Unprovoked: 침략. Punitive: 대외신인도가 무너진 국가에 대한 응징(정당한 전쟁, 신인도 감점 없음).
    public enum WarCause { Unprovoked = 0, Punitive = 1 }

    // Symmetric state of one unordered nation pair (A < B). Directed feelings live in DiplomacyState arrays.
    public sealed class NationPair
    {
        public readonly int A, B;
        public int Tension { get; internal set; }
        public TreatyFlags Treaties { get; internal set; }
        public long NonAggressionUntil { get; internal set; }
        public long TradeVolume { get; internal set; }
        public string LastReason { get; internal set; }
        // Only used for player pairs: the AI side asked the player for food.
        public bool PendingFoodRequest { get; internal set; }
        internal readonly long[] lastChange = { -1000000, -1000000, -1000000 };
        internal NationPair(int a, int b) { A = a; B = b; LastReason = "아직 협상하지 않았습니다."; }
        public bool Has(TreatyFlags flag) { return (Treaties & flag) != 0; }
        public long LastChange(TreatyKind kind) { return lastChange[(int)kind]; }
        public int Other(int nation) { return nation == A ? B : A; }
    }

    // A diplomatic/economic war. Sides are bit masks of nation indices (at most 62 nations).
    public sealed class War
    {
        public int Id { get; internal set; }
        public int Attacker { get; internal set; }
        public int Defender { get; internal set; }
        public WarCause Cause { get; internal set; }
        public long StartTick { get; internal set; }
        public int Mediator { get; internal set; }
        public long MediationDeadline { get; internal set; }
        public int PeaceOfferFrom { get; internal set; }
        internal long attackers, defenders, sanctioners, left; // left: nations that made a separate peace (never rejoin)
        internal readonly long[] lastAid;
        internal War(int id, int attacker, int defender, WarCause cause, long tick, int nations)
        {
            Id = id; Attacker = attacker; Defender = defender; Cause = cause; StartTick = tick; Mediator = -1; PeaceOfferFrom = -1;
            attackers = Bit(attacker); defenders = Bit(defender); lastAid = new long[nations];
            for (int i = 0; i < nations; i++) lastAid[i] = -1000000;
        }
        internal static long Bit(int nation) { return 1L << nation; }
        public bool OnAttackerSide(int n) { return (attackers & Bit(n)) != 0; }
        public bool OnDefenderSide(int n) { return (defenders & Bit(n)) != 0; }
        public bool Involves(int n) { return ((attackers | defenders) & Bit(n)) != 0; }
        public bool Opposed(int a, int b) { return (OnAttackerSide(a) && OnDefenderSide(b)) || (OnDefenderSide(a) && OnAttackerSide(b)); }
        public bool IsLeader(int n) { return n == Attacker || n == Defender; }
        public int LeaderOpposing(int n) { return OnAttackerSide(n) ? Defender : Attacker; }
        public bool SanctionedBy(int n) { return (sanctioners & Bit(n)) != 0; }
        public bool HasLeft(int n) { return (left & Bit(n)) != 0; }
        // Culprit: the side the world blames. Wronged: the side others may support.
        public int Culprit { get { return Cause == WarCause.Punitive ? Defender : Attacker; } }
        public int Wronged { get { return Cause == WarCause.Punitive ? Attacker : Defender; } }
        public int CountSide(bool attackerSide)
        { long m = attackerSide ? attackers : defenders; int c = 0; while (m != 0) { m &= m - 1; c++; } return c; }
    }

    // A defender called its ally into a war. Unanswered calls are refused at the deadline.
    public sealed class AllianceCall
    {
        public int WarId { get; internal set; }
        public int Ally { get; internal set; }
        public int Caller { get; internal set; }
        public long Deadline { get; internal set; }
    }

    // Past diplomatic events (SOURCE-004 "과거 외교 사건"). actor/target are nation indices, -1 for none.
    [Serializable] public sealed class DiplomaticRecord
    { public long tick; public string kind; public int actor, target, credibility; public string text; }

    // Single owner of every diplomatic value. Flat arrays keep lookups O(1) and ticks allocation-free.
    public sealed class DiplomacyState
    {
        public const int LogLimit = 96;
        public readonly int Count;
        internal readonly int[] credibility, weariness, opinion, trust, giftBudget, power, coalitionReported;
        internal readonly int[] sanction;
        private readonly NationPair[] lookup;
        internal readonly List<NationPair> pairs = new List<NationPair>();
        internal readonly List<War> wars = new List<War>();
        internal readonly List<AllianceCall> calls = new List<AllianceCall>();
        internal readonly List<DiplomaticRecord> log = new List<DiplomaticRecord>();
        public readonly ReadOnlyCollection<NationPair> Pairs;
        public readonly ReadOnlyCollection<War> Wars;
        public readonly ReadOnlyCollection<AllianceCall> Calls;
        public readonly ReadOnlyCollection<DiplomaticRecord> Log;
        internal uint random;
        internal int nextWarId = 1;
        internal long intervals;

        internal DiplomacyState(int count, DiplomacyRules rules, int seed)
        {
            if (count < 2 || count > 62) throw new ArgumentOutOfRangeException("count");
            Count = count;
            credibility = new int[count]; weariness = new int[count]; power = new int[count]; coalitionReported = new int[count];
            opinion = new int[count * count]; trust = new int[count * count]; giftBudget = new int[count * count]; sanction = new int[count * count];
            lookup = new NationPair[count * count];
            for (int i = 0; i < count; i++) credibility[i] = rules.startCredibility;
            for (int i = 0; i < count * count; i++) { opinion[i] = rules.startOpinion; trust[i] = rules.startTrust; giftBudget[i] = rules.giftOpinionCap; }
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                { var p = new NationPair(a, b); pairs.Add(p); lookup[a * count + b] = p; lookup[b * count + a] = p; }
            Pairs = pairs.AsReadOnly(); Wars = wars.AsReadOnly(); Calls = calls.AsReadOnly(); Log = log.AsReadOnly();
            random = unchecked((uint)seed * 2654435761u) ^ 0x9E3779B9u; if (random == 0) random = 1;
        }

        public int Credibility(int n) { return credibility[n]; }
        public int Weariness(int n) { return weariness[n]; }
        public int Power(int n) { return power[n]; }
        // Directed: how `from` feels about / trusts `to`.
        public int Opinion(int from, int to) { return opinion[from * Count + to]; }
        public int Trust(int from, int to) { return trust[from * Count + to]; }
        public SanctionTier Sanction(int from, int to) { return (SanctionTier)sanction[from * Count + to]; }
        public SanctionTier StrongestSanction(int a, int b)
        { int x = sanction[a * Count + b], y = sanction[b * Count + a]; return (SanctionTier)(x > y ? x : y); }
        public NationPair Pair(int a, int b) { return lookup[a * Count + b]; }
        public bool Allied(int a, int b) { return a != b && lookup[a * Count + b].Has(TreatyFlags.Alliance); }
        public bool Pact(int a, int b) { return a != b && lookup[a * Count + b].Has(TreatyFlags.NonAggression); }
        public War WarBetween(int a, int b) { foreach (var w in wars) if (w.Opposed(a, b)) return w; return null; }
        public War FindWar(int id) { foreach (var w in wars) if (w.Id == id) return w; return null; }
        public int ActiveWars(int n) { int c = 0; foreach (var w in wars) if (w.Involves(n)) c++; return c; }
        public bool IsCulprit(int n) { foreach (var w in wars) if (w.Culprit == n) return true; return false; }
        // Started an unprovoked war that is still running (blocks credibility recovery).
        public bool IsAggressor(int n) { foreach (var w in wars) if (w.Cause == WarCause.Unprovoked && w.Attacker == n) return true; return false; }
        // The war in which `n` is the side the world blames, if any.
        public War WarBlaming(int n) { foreach (var w in wars) if (w.Culprit == n) return w; return null; }
        public bool Mediating(int n) { foreach (var w in wars) if (w.Mediator == n && w.MediationDeadline > 0) return true; return false; }
        public int Alliances(int n) { int c = 0; for (int o = 0; o < Count; o++) if (o != n && Allied(n, o)) c++; return c; }
        public int Sanctioners(int target, SanctionTier minimum)
        { int c = 0; for (int o = 0; o < Count; o++) if (o != target && sanction[o * Count + target] >= (int)minimum) c++; return c; }
        public long TradeVolume(int n) { long v = 0; for (int o = 0; o < Count; o++) if (o != n) v += lookup[n * Count + o].TradeVolume; return v; }
        public AllianceCall CallFor(int ally) { foreach (var c in calls) if (c.Ally == ally) return c; return null; }

        // Extra market risk for a nation's companies: wars, sanction pressure and lost credibility.
        public double NationRisk(int n, DiplomacyRules rules)
        {
            double risk = 0; foreach (var w in wars) if (w.Involves(n)) risk += rules.warRisk;
            int weight = 0; for (int o = 0; o < Count; o++) if (o != n) weight += sanction[o * Count + n];
            risk += rules.sanctionRisk * weight / (3.0 * (Count - 1));
            if (credibility[n] < rules.credibilityBaseline) risk += rules.credibilityRisk * (rules.credibilityBaseline - credibility[n]) / 100.0;
            return risk;
        }

        // Credibility band the world reacts to. Actual sanctions also depend on each nation's willingness.
        public static SanctionTier BandTier(int credibility, DiplomacyRules rules)
        {
            if (credibility < rules.embargoBelow) return SanctionTier.Embargo;
            if (credibility < rules.tariffBelow) return SanctionTier.Tariff;
            if (credibility < rules.warnBelow) return SanctionTier.Warning;
            return SanctionTier.None;
        }
        public static string BandName(int credibility, DiplomacyRules rules)
        {
            switch (BandTier(credibility, rules))
            {
                case SanctionTier.Embargo: return "국제적 고립";
                case SanctionTier.Tariff: return "매우 낮음";
                case SanctionTier.Warning: return "낮음";
            }
            return credibility >= 80 ? "매우 높음" : credibility >= rules.credibilityBaseline ? "높음" : "보통";
        }
        internal int Next(int max)
        { random ^= random << 13; random ^= random >> 17; random ^= random << 5; return (int)(random % (uint)max); }
    }
}
