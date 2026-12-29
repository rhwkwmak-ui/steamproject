using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    // One remembered event. `cause` is the id of the earlier entry that led to it (0: none), so the
    // reader can walk back from an outcome to its origin. nation/other are nation indices, -1 for none.
    [Serializable] public sealed class ChronicleEntry
    { public int id, cause, weight, nation, other; public long tick; public string kind, text; }

    // Long memory of the realm. Unlike IntegratedWorld.News (a 64 line ticker) it survives a whole
    // campaign: when full, the oldest entry of the lowest weight is dropped first.
    public sealed class KingdomChronicle
    {
        public const int Limit = 160;
        private readonly List<ChronicleEntry> entries = new List<ChronicleEntry>();
        public readonly ReadOnlyCollection<ChronicleEntry> Entries;
        internal int nextId = 1;

        internal KingdomChronicle() { Entries = entries.AsReadOnly(); }

        internal ChronicleEntry Add(long tick, string kind, string text, int weight, int nation, int other, ChronicleEntry cause)
        {
            var entry = new ChronicleEntry { id = nextId++, tick = tick, kind = kind, text = text, weight = weight, nation = nation, other = other, cause = cause == null ? 0 : cause.id };
            entries.Add(entry);
            if (entries.Count > Limit)
            {
                int drop = 0;
                for (int i = 1; i < entries.Count - 1; i++) if (entries[i].weight < entries[drop].weight) drop = i;
                entries.RemoveAt(drop);
            }
            return entry;
        }

        public ChronicleEntry Find(int id)
        {
            for (int i = entries.Count - 1; i >= 0 && id > 0; i--) if (entries[i].id == id) return entries[i];
            return null;
        }

        // Newest entry not older than `since` whose kind is listed and which involves nation `a`
        // (and `b` too, when b >= 0).
        internal ChronicleEntry Latest(long since, int a, int b, params string[] kinds)
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.tick < since) return null;
                if (Array.IndexOf(kinds, e.kind) < 0) continue;
                if (e.nation != a && e.other != a) continue;
                if (b >= 0 && e.nation != b && e.other != b) continue;
                return e;
            }
            return null;
        }

        // The entry followed by its known causes, newest first.
        public List<ChronicleEntry> Trace(ChronicleEntry entry)
        {
            var chain = new List<ChronicleEntry>();
            while (entry != null && chain.Count < 12) { chain.Add(entry); entry = Find(entry.cause); }
            return chain;
        }

        // The most important entries of nation `a`, in the order they happened.
        public List<ChronicleEntry> Highlights(int a, int count)
        {
            var best = new List<ChronicleEntry>();
            for (int weight = 3; weight >= 1 && best.Count < count; weight--)
                for (int i = entries.Count - 1; i >= 0 && best.Count < count; i--)
                    if (entries[i].weight == weight && (entries[i].nation == a || entries[i].other == a)) best.Add(entries[i]);
            best.Sort((x, y) => x.id.CompareTo(y.id));
            return best;
        }

        internal ChronicleEntry[] Capture()
        {
            var copy = new ChronicleEntry[entries.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = Copy(entries[i]);
            return copy;
        }

        internal void Restore(ChronicleEntry[] saved, int next, long tick, int nations)
        {
            if (saved == null || saved.Length > Limit || next < 1) throw new ArgumentException("Invalid chronicle.");
            entries.Clear(); int last = 0;
            foreach (var e in saved)
            {
                if (e == null || e.id <= last || e.id >= next || e.cause < 0 || e.cause >= e.id || e.tick < 0 || e.tick > tick ||
                    e.nation < -1 || e.nation >= nations || e.other < -1 || e.other >= nations || string.IsNullOrEmpty(e.kind) || e.text == null || e.text.Length > 4096)
                    throw new ArgumentException("Invalid chronicle entry.");
                last = e.id; entries.Add(Copy(e));
            }
            nextId = next;
        }

        private static ChronicleEntry Copy(ChronicleEntry e)
        { return new ChronicleEntry { id = e.id, cause = e.cause, weight = e.weight, nation = e.nation, other = e.other, tick = e.tick, kind = e.kind, text = e.text }; }
    }
}
