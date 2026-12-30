using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;

// First-raid placement experiment on the shipped map: same realm, same army, only the placement differs.
internal static class FirstRaidTests
{
    private enum Plan { Idle, OnRoad, FarSide }
    private static int total, passed;
    private static readonly int[] Seats = { 0, 2, 4, 6 };
    private static readonly int[] Seeds = { 708, 2411, 77 };

    private static int Main(string[] args)
    {
        RealMapFixture.Open(args[0]);
        Run("first_raid_waits_three_minutes_and_announces_its_road", TestAnnouncement);
        Run("idle_realm_is_plundered_but_survives", TestIdle);
        Run("soldiers_posted_on_the_road_win", delegate { TestPlan(Plan.OnRoad, true); });
        Run("soldiers_posted_on_the_far_side_lose", delegate { TestPlan(Plan.FarSide, false); });
        Run("raid_continues_identically_after_restore", TestRestore);
        Run("older_save_gets_full_preparation_time", TestOlderSave);
        Run("posted_soldiers_defend_the_keep_again_afterwards", TestStandDown);
        Run("later_raids_keep_their_old_rules", TestLaterRaids);
        Console.WriteLine(passed + "/" + total + " first raid tests passed.");
        return passed == total ? 0 : 1;
    }

    private static void Run(string name, Action body)
    {
        total++;
        try { body(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception ex) { Console.WriteLine("FAIL " + name + ": " + ex.Message); }
    }
    private static void Expect(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    private static List<int> Army(IntegratedWorld w)
    {
        var ids = new List<int>();
        w.Director.Tactical.CollectFactionUnitIds(w.PlayerIndex, ids);
        return ids;
    }

    // Uses only what the player can do: at 2:20 give one hold-position order to everyone.
    private static void Place(IntegratedWorld w, Plan plan)
    {
        var keep = w.Director.Hero.CastleCell;
        var road = w.Director.Tribulation.ApproachRoute(keep);
        GridCoord post = road[0];
        for (int i = 0; i < road.Count; i++) if (road[i].DistanceSquared(keep) >= 36) post = road[i];
        if (plan == Plan.FarSide) post = new GridCoord(2 * keep.X - post.X, 2 * keep.Y - post.Y);
        int sent = w.Director.Tactical.IssueDefendPost(w.PlayerIndex, Army(w), post, 3, null, w.Director.TickCount);
        Expect(sent > 0, "No soldier accepted the post " + post.X + "," + post.Y);
    }

    private static IntegratedWorld Fight(int seat, int seed, Plan plan)
    {
        var w = RealMapFixture.Found(seat, seed);
        for (int i = 0; i < 4000 && w.Director.Tribulation.Stage == 1 && !w.Director.Tribulation.Fallen; i++)
        {
            if (i == 1400 && plan != Plan.Idle) Place(w, plan);
            w.Tick();
        }
        Expect(w.Director.Tribulation.Stage == 2, "The first raid did not end.");
        return w;
    }

    private static void TestAnnouncement()
    {
        var w = RealMapFixture.Found(0, 708); var raid = w.Director.Tribulation;
        w.Tick();
        var keep = w.Director.Hero.CastleCell;
        Expect(raid.HasApproach && raid.ApproachRoute(keep).Count >= 8, "The road must be known from the start.");
        for (int i = 1; i < 1795; i++) w.Tick();
        Expect(!raid.IsWaveActive, "The first raid came before three minutes.");
        for (int i = 0; i < 10; i++) w.Tick();
        Expect(raid.AssaultActive, "The first raid did not come at three minutes.");
        foreach (var m in raid.Monsters)
            Expect(Math.Abs(m.X - raid.Approach.X) < 6 && Math.Abs(m.Y - raid.Approach.Y) < 6, "Raiders must start together at the announced camp.");
    }

    private static void TestIdle()
    {
        foreach (int seat in Seats) foreach (int seed in Seeds)
        {
            var w = Fight(seat, seed, Plan.Idle); var raid = w.Director.Tribulation; string at = " seat " + seat + " seed " + seed;
            Expect(raid.LastRaidLost && raid.HighestClearedStage == 0, "Doing nothing must lose," + at);
            Expect(!raid.Fallen && w.Director.Keep.Durability >= 400, "The loss must not end the campaign," + at);
            bool told = false;
            for (int i = 0; i < 20; i++) w.Tick();
            foreach (var e in w.Chronicle.Entries) if (e.kind == "RaidLost") told = true;
            Expect(told, "The chronicle must record the loss," + at);
        }
    }

    private static void TestPlan(Plan plan, bool win)
    {
        foreach (int seat in Seats) foreach (int seed in Seeds)
        {
            var raid = Fight(seat, seed, plan).Director.Tribulation;
            Expect(raid.LastRaidLost != win && (raid.HighestClearedStage == 1) == win, plan + " seat " + seat + " seed " + seed + " keepDamage " + raid.LastKeepDamage);
        }
    }

    private static string Trace(DirectorWorldCoordinator d)
    {
        var text = new System.Text.StringBuilder();
        text.Append(d.Tribulation.Stage).Append('|').Append(d.Tribulation.KeepDamage).Append('|').Append(d.Tribulation.LastRaidLost);
        foreach (var m in d.Tribulation.Monsters) text.Append('|').Append(m.Hp).Append(',').Append(m.X.ToString("R")).Append(',').Append(m.Y.ToString("R"));
        return text.ToString();
    }

    private static void TestRestore()
    {
        var w = RealMapFixture.Found(0, 708);
        for (int i = 0; i < 1850; i++) { if (i == 1400) Place(w, Plan.OnRoad); w.Tick(); }
        Expect(w.Director.Tribulation.AssaultActive, "Expected to save during the charge.");
        var copy = new TribulationWaveSystem();
        copy.Restore(w.Director.Tribulation.Capture());
        Expect(copy.AssaultActive && copy.Approach.Equals(w.Director.Tribulation.Approach), "The announced road was lost on load.");
        var again = DirectorWorldCoordinator.Restore(w.Director.Rules, w.Director.Capture());
        Expect(Trace(again) == Trace(w.Director), "Restored raid differs.");
        foreach (var u in again.Tactical.Units)
            Expect(u.HoldsPost == w.Director.Tactical.FindUnit(u.Id).HoldsPost, "A posted soldier lost its post on load.");
    }

    private static void TestOlderSave()
    {
        var old = new TribulationWaveSystem().Capture();
        old.HasApproach = false; old.CountdownSeconds = 12;
        var raid = new TribulationWaveSystem(); raid.Restore(old);
        Expect(raid.CountdownSeconds == TribulationWaveSystem.FirstCountdownSeconds, "Old save must not meet the new raid unprepared.");
        old.Stage = 2; raid.Restore(old);
        Expect(raid.CountdownSeconds == 12, "Later raids must keep their saved countdown.");
    }

    private static void TestStandDown()
    {
        foreach (int seat in Seats)
        {
            var w = Fight(seat, 708, Plan.OnRoad);
            foreach (var u in w.Director.Tactical.Units)
                Expect(u.FactionIndex != w.PlayerIndex || !u.DirectOrder || u.Order != TacticalOrderKind.DefendPost, "A soldier stayed rooted on the empty road, seat " + seat);
            for (int i = 0; i < 7000 && !w.Director.Tribulation.Fallen; i++) w.Tick();
            Expect(!w.Director.Tribulation.Fallen && w.Director.Keep.Durability >= 200, "Winning the first raid must not weaken later defence, seat " + seat + " keep " + w.Director.Keep.Durability);
        }
    }

    private static void TestLaterRaids()
    {
        var w = Fight(0, 708, Plan.OnRoad); var d = w.Director; var map = w.Player.City.Map;
        Expect(d.Tribulation.ApproachRoute(d.Hero.CastleCell).Count == 0, "The road must disappear after the first raid.");
        d.Tribulation.TriggerWaveNow(d.Hero.CastleCell, map.Width, map.Height, d.Rng, null, 0);
        Expect(!d.Tribulation.AssaultActive && d.Tribulation.Monsters.Count == 7 && d.Tribulation.Monsters[0].MaxHp < 120, "Second raid changed.");
    }
}
