using System;
using System.Collections.Generic;
using System.Diagnostics;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Diplomacy load scene (docs/35). Run: tools/test-core.ps1 -Benchmark. Not pass/fail; compare runs on the same PC.
// 8 nations, AI on, 30 game minutes, two wars and one collapsing reputation forced at the start.
internal static class WorldBench
{
    private static void Report(string name, double value, string unit) { Console.WriteLine("BENCH " + name + " " + value.ToString("0.0000") + " " + unit); }

    public static int Main()
    {
        var w = new IntegratedWorld(DiplomacyFixture.World(), DiplomacyFixture.Definitions(), DiplomacyFixture.Map(), 0);
        DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
        DiplomacyEngine.DeclareWar(w, 7, 4, WarCause.Unprovoked);
        w.Diplomacy.credibility[5] = 12;
        for (int t = 0; t < 200; t++) w.Tick(); // warm-up (JIT)

        const int ticks = 18000; int interval = w.Definition.diplomacy.intervalTicks;
        var all = new List<double>(ticks); var diplomacy = new List<double>(ticks / interval + 1);
        int gen0 = GC.CollectionCount(0); long memory = GC.GetTotalMemory(true);
        var watch = new Stopwatch();
        for (int t = 0; t < ticks; t++)
        {
            watch.Restart(); w.Tick(); watch.Stop();
            double ms = watch.Elapsed.TotalMilliseconds; all.Add(ms);
            if (w.TickCount % interval == 0) diplomacy.Add(ms);
        }
        int collections = GC.CollectionCount(0) - gen0;
        all.Sort(); diplomacy.Sort();
        double sum = 0; foreach (double v in all) sum += v;
        double dsum = 0; foreach (double v in diplomacy) dsum += v;
        Report("world8_avg_tick", sum / all.Count, "ms");
        Report("world8_p95_tick", all[(int)(all.Count * 0.95)], "ms");
        Report("world8_max_tick", all[all.Count - 1], "ms");
        Report("world8_diplomacy_interval_avg", dsum / diplomacy.Count, "ms");
        Report("world8_diplomacy_interval_p95", diplomacy[(int)(diplomacy.Count * 0.95)], "ms");
        Report("world8_gen0_collections_30min", collections, "count");
        Report("world8_managed_memory_delta", (GC.GetTotalMemory(true) - memory) / 1024.0, "KiB");
        int wars = 0, sanctions = 0, aid = 0, joins = 0;
        foreach (var e in w.Diplomacy.Log) { if (e.kind == "WarDeclared") wars++; if (e.kind == "SanctionChanged") sanctions++; if (e.kind == "AidSent") aid++; if (e.kind == "WarJoined") joins++; }
        Console.WriteLine("BENCH_INFO last_" + DiplomacyState.LogLimit + "_records wars=" + wars + " joins=" + joins + " sanctions=" + sanctions + " aid=" + aid + " active_wars=" + w.Diplomacy.Wars.Count);
        return 0;
    }
}
