using System;
using System.Collections.Generic;
using System.Text;
using LivingNation.Core;
using LivingNation.Core.Sim;

// Diplomacy and 대외신인도 contract (docs/35). Nation indices: 0 human.m (player) 1 human.f 2 elf.m 3 elf.f 4 druid.m 5 druid.f 6 zerg.m 7 zerg.f
internal static class DiplomacyTests
{
    private static int total, failures;
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    private static void Test(string name, Action test) { total++; try { test(); Console.WriteLine("PASS " + name); } catch (Exception e) { failures++; Console.WriteLine("FAIL " + name + ": " + e.Message); } }

    private static readonly string[] Calm = { "pragmatic", "peaceful", "peaceful", "military", "peaceful", "merchant", "peaceful", "pragmatic" };
    private static IntegratedWorld World() { return World(DiplomacyFixture.RealPersonalities); }
    private static IntegratedWorld World(string[] personalities) { return new IntegratedWorld(DiplomacyFixture.World(personalities), DiplomacyFixture.Definitions(), DiplomacyFixture.Map(), 0); }
    private static void Intervals(IntegratedWorld w, int count) { for (int i = 0; i < count * w.Definition.diplomacy.intervalTicks; i++) w.Tick(); }
    private static string Id(IntegratedWorld w, int n) { return w.Nations[n].Leader.id; }
    private static int Cred(IntegratedWorld w, int n) { return w.Diplomacy.Credibility(n); }
    private static bool Logged(IntegratedWorld w, string kind, int actor, int target)
    { foreach (var e in w.Diplomacy.Log) if (e.kind == kind && (actor < 0 || e.actor == actor) && (target < 0 || e.target == target)) return true; return false; }
    private static long Gold(IntegratedWorld w) { long v = w.ExchangeGold + w.FeesCollected; foreach (var n in w.Nations) v += n.City.Stock.Amount("gold"); return v; }
    private static string Describe(WorldSnapshot s)
    {
        var d = s.diplomacy; var b = new StringBuilder();
        b.Append(s.tick).Append('|').Append(s.nextEvent).Append('|').Append(d.random).Append('|').Append(d.nextWarId).Append('|').Append(d.intervals).Append('|');
        foreach (var a in new[] { d.credibility, d.weariness, d.opinion, d.trust, d.sanction, d.giftBudget, d.coalition }) { foreach (int v in a) b.Append(v).Append(','); b.Append('|'); }
        foreach (var p in d.pairs) b.Append(p.a).Append(p.b).Append(p.tension).Append(p.treaties).Append(p.nonAggressionUntil).Append(p.tradeChanged).Append(p.pactChanged).Append(p.allianceChanged).Append(p.volume).Append(p.pending).Append(p.reason).Append(';');
        foreach (var x in d.wars) { b.Append(x.id).Append(x.attacker).Append(x.defender).Append(x.cause).Append(x.mediator).Append(x.peaceOffer).Append(x.attackers).Append(x.defenders).Append(x.sanctioners).Append(x.left).Append(x.start).Append(x.mediationDeadline); foreach (long t in x.lastAid) b.Append(t).Append(','); b.Append(';'); }
        foreach (var c in d.calls) b.Append(c.war).Append(c.ally).Append(c.caller).Append(c.deadline).Append(';');
        foreach (var e in d.log) b.Append(e.tick).Append(e.kind).Append(e.actor).Append(e.target).Append(e.credibility).Append(e.text).Append(';');
        foreach (var n in s.nations) { foreach (var r in n.city.resources) b.Append(r.id).Append(r.amount).Append(','); b.Append(';'); }
        foreach (var c in s.companies) b.Append(c.price).Append(c.fundamental.ToString("R")).Append(c.risk.ToString("R")).Append(';');
        return b.ToString();
    }

    public static int Main()
    {
        Test("unprovoked_war_costs_credibility_blocks_trade_and_calls_allies", delegate
        {
            var w = World(Calm); w.AiEnabled = false; DiplomacyEngine.Sign(w, 2, 4, TreatyKind.Alliance, false);
            int bystander = w.Diplomacy.Opinion(6, 0); string reason;
            Check(w.DeclareWar(Id(w, 2), out reason), reason);
            Check(Cred(w, 0) == 40, "Unprovoked war should cost 20 credibility, got " + Cred(w, 0));
            Check(!w.Trade(Id(w, 2), "food", 20, "gold", 5, out reason) && reason.Contains("전쟁"), "Trade with enemy allowed: " + reason);
            Check(w.Diplomacy.CallFor(4) != null && w.Diplomacy.CallFor(4).Caller == 2, "Ally of victim not called");
            Check(w.Diplomacy.Opinion(6, 0) < bystander, "Bystanders not outraged");
            Check(w.News[w.News.Count - 1].kind == "WarDeclared" && w.News[w.News.Count - 1].target == Id(w, 2), "No war headline");
        });
        Test("breaking_pact_and_attacking_ally_stack_penalties", delegate
        {
            var w = World(Calm); w.AiEnabled = false; string reason; WarCause cause; int called;
            Check(w.ProposeTreaty(Id(w, 2), TreatyKind.NonAggression, out reason), reason);
            DiplomacyEngine.Sign(w, 0, 4, TreatyKind.Alliance, false);
            Check(w.PreviewWar(Id(w, 2), out cause, out called) == 35 && cause == WarCause.Unprovoked, "Pact breach preview wrong");
            Check(w.PreviewWar(Id(w, 4), out cause, out called) == 45, "Ally betrayal preview wrong");
            Check(w.DeclareWar(Id(w, 2), out reason) && Cred(w, 0) == 25, "Pact breach penalty not applied: " + Cred(w, 0));
            Check(!w.Diplomacy.Pact(0, 2), "Pact survived war");
        });
        Test("tariff_demands_better_terms_than_normal_trade", delegate
        {
            var a = World(Calm); var b = World(Calm); a.AiEnabled = b.AiEnabled = false; string reason;
            DiplomacyEngine.SetSanction(b, 2, 0, SanctionTier.Tariff, null);
            Check(a.Trade(Id(a, 2), "food", 20, "gold", 11, out reason), "Normal trade rejected: " + reason);
            Check(!b.Trade(Id(b, 2), "food", 20, "gold", 11, out reason) && reason.Contains("제재"), "Tariff ignored: " + reason);
            DiplomacyEngine.SetSanction(b, 2, 0, SanctionTier.Embargo, null);
            Check(!b.Trade(Id(b, 2), "food", 40, "gold", 1, out reason) && reason.Contains("금수"), "Embargo ignored: " + reason);
        });
        Test("low_credibility_triggers_graduated_collective_sanctions", delegate
        {
            var w = World(); w.Diplomacy.credibility[0] = 10;
            Intervals(w, 1);
            for (int n = 1; n < 8; n++) Check(w.Diplomacy.Sanction(n, 0) <= SanctionTier.Warning, "Sanction jumped more than one step");
            Check(w.Diplomacy.Sanctioners(0, SanctionTier.Warning) >= 3, "No collective warning");
            Intervals(w, 2);
            Check(w.Diplomacy.Sanctioners(0, SanctionTier.Embargo) >= w.Definition.diplomacy.coalitionSize, "No embargo coalition: " + w.Diplomacy.Sanctioners(0, SanctionTier.Embargo));
            Check(Logged(w, "SanctionCoalition", -1, 0), "Coalition not announced");
            string reason; int embargoer = -1; for (int n = 1; n < 8; n++) if (w.Diplomacy.Sanction(n, 0) == SanctionTier.Embargo && w.Diplomacy.WarBetween(n, 0) == null) { embargoer = n; break; }
            Check(embargoer > 0 && !w.Trade(Id(w, embargoer), "food", 40, "gold", 1, out reason), "Embargo did not block trade");
        });
        Test("sanctions_lift_gradually_with_hysteresis", delegate
        {
            var w = World(Calm); w.Diplomacy.credibility[0] = 30; Intervals(w, 3);
            int tariff = w.Diplomacy.Sanctioners(0, SanctionTier.Tariff); Check(tariff >= 3, "Expected tariffs, got " + tariff);
            w.Diplomacy.credibility[0] = 37; Intervals(w, 2);
            Check(w.Diplomacy.Sanctioners(0, SanctionTier.Tariff) == tariff, "Lifted before margin");
            w.Diplomacy.credibility[0] = 60; Intervals(w, 1);
            Check(w.Diplomacy.Sanctioners(0, SanctionTier.Tariff) == 0 && w.Diplomacy.Sanctioners(0, SanctionTier.Warning) >= 1, "Should step down to warning first");
            Intervals(w, 2);
            Check(w.Diplomacy.Sanctioners(0, SanctionTier.Warning) == 0, "Sanctions not fully lifted");
        });
        Test("victim_support_uses_all_four_forms", delegate
        {
            var w = World(new[] { "pragmatic", "peaceful", "peaceful", "military", "peaceful", "merchant", "peaceful", "pragmatic" });
            DiplomacyEngine.Sign(w, 2, 4, TreatyKind.Alliance, false);
            w.Diplomacy.opinion[1 * 8 + 2] = 70; w.Diplomacy.opinion[4 * 8 + 2] = 70;
            int victimFood = w.Nations[2].City.Stock.Amount("food"); long gold = Gold(w);
            var war = DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
            Intervals(w, 1);
            Check(war.OnDefenderSide(4) && Logged(w, "WarJoined", 4, -1), "Ally did not honor the call");
            Check(Cred(w, 4) == 64, "Honoring the call should add credibility, got " + Cred(w, 4));
            Check(Logged(w, "AidSent", 1, 2) && w.Nations[2].City.Stock.Amount("food") > victimFood, "Friend sent no aid");
            Check(Logged(w, "MediationStarted", -1, 3), "No mediation attempt");
            Check(Logged(w, "MediationRefused", 3, -1) && Cred(w, 3) == 32, "Aggressor refusal not penalized: " + Cred(w, 3));
            Check(war.sanctioners != 0, "Nobody chose to sanction the aggressor");
            Intervals(w, 2);
            Check(w.Diplomacy.Sanctioners(3, SanctionTier.Tariff) >= 1, "War sanctions not applied");
            long upkeep = 0; // war costs are an explicit sink; everything else conserves gold
            foreach (var e in w.Diplomacy.Log) if (e.kind == "WarJoined") upkeep++;
            Check(Gold(w) < gold && Gold(w) >= gold - 3 * w.Definition.diplomacy.warGoldCost * (2 + upkeep), "Gold changed beyond war upkeep");
        });
        Test("player_alliance_call_refusal_and_timeout", delegate
        {
            var a = World(Calm); a.AiEnabled = false; DiplomacyEngine.Sign(a, 0, 2, TreatyKind.Alliance, false); DiplomacyEngine.DeclareWar(a, 3, 2, WarCause.Unprovoked);
            string reason; Check(a.PlayerCall() != null, "Player not called");
            Check(a.AnswerAllianceCall(false, out reason) && Cred(a, 0) == 45 && !a.Diplomacy.Allied(0, 2), "Refusal not penalized");
            var b = World(Calm); b.AiEnabled = false; DiplomacyEngine.Sign(b, 0, 2, TreatyKind.Alliance, false); DiplomacyEngine.DeclareWar(b, 3, 2, WarCause.Unprovoked);
            for (int t = 0; t <= b.Definition.diplomacy.allianceCallTicks + b.Definition.diplomacy.intervalTicks; t++) b.Tick();
            // −15 at the deadline; slow recovery (+1 every 6 intervals) may already have started.
            Check(b.PlayerCall() == null && !b.Diplomacy.Allied(0, 2) && Logged(b, "AllianceCallRefused", 0, 2) && Cred(b, 0) <= 46, "Timeout not treated as refusal: " + Cred(b, 0));
            var c = World(Calm); c.AiEnabled = false; DiplomacyEngine.Sign(c, 0, 2, TreatyKind.Alliance, false); var war = DiplomacyEngine.DeclareWar(c, 3, 2, WarCause.Unprovoked);
            Check(c.AnswerAllianceCall(true, out reason) && war.OnDefenderSide(0) && Cred(c, 0) == 64, "Accepting call failed");
        });
        Test("peace_needs_weariness_or_reparation_and_moves_exact_gold", delegate
        {
            var w = World(Calm); w.AiEnabled = false; string reason;
            Check(w.DeclareWar(Id(w, 2), out reason), reason);
            Check(!w.ProposePeace(Id(w, 2), 0, out reason), "Fresh enemy accepted white peace");
            int mine = w.Player.City.Stock.Amount("gold"), theirs = w.Nations[2].City.Stock.Amount("gold"); long all = Gold(w);
            Check(w.ProposePeace(Id(w, 2), 200, out reason), "Reparation refused: " + reason);
            Check(w.Player.City.Stock.Amount("gold") == mine - 200 && w.Nations[2].City.Stock.Amount("gold") == theirs + 200 && Gold(w) == all, "Reparation not exact");
            Check(w.Diplomacy.Wars.Count == 0 && w.Diplomacy.Pact(0, 2), "No truce after peace");
            Check(!w.ProposePeace(Id(w, 2), 0, out reason), "Peace without war accepted");
        });
        Test("ai_war_has_upkeep_weariness_and_ends_in_truce", delegate
        {
            var w = World(new[] { "pragmatic", "merchant", "pragmatic", "military", "merchant", "merchant", "pragmatic", "pragmatic" });
            int gold = w.Nations[3].City.Stock.Amount("gold");
            var war = DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
            int intervals = 0; while (w.Diplomacy.FindWar(war.Id) != null && intervals < 120) { Intervals(w, 1); intervals++; }
            Check(w.Diplomacy.FindWar(war.Id) == null, "War never ended");
            Check(w.Nations[3].City.Stock.Amount("gold") < gold, "No war upkeep paid");
            Check(w.Diplomacy.Pact(2, 3) || Logged(w, "TreatyExpired", -1, -1), "No truce after war");
            Check(Logged(w, "PeaceMade", 3, 2), "Peace not recorded");
        });
        Test("opportunistic_war_emerges_after_visible_tension", delegate
        {
            var w = World(new[] { "pragmatic", "peaceful", "peaceful", "military", "peaceful", "peaceful", "peaceful", "peaceful" });
            w.Nations[2].City.Stock.SetStartingAmount("gold", 0); w.Nations[2].City.Stock.SetStartingAmount("iron", 0);
            long tensionTick = -1, warTick = -1;
            for (int i = 0; i < 120 && warTick < 0; i++)
            {
                Intervals(w, 1);
                foreach (var e in w.Diplomacy.Log) { if (e.kind == "TensionRising" && e.actor == 3 && tensionTick < 0) tensionTick = e.tick; if (e.kind == "WarDeclared" && e.actor == 3 && e.target == 2) warTick = e.tick; }
            }
            Check(warTick > 0, "Military leader never attacked the weak, isolated nation");
            Check(tensionTick > 0 && tensionTick < warTick, "War was not telegraphed by rising tension");
        });
        Test("ai_food_trade_happens_and_embargo_blocks_it", delegate
        {
            var open = World(Calm); open.Nations[2].City.Stock.SetStartingAmount("food", 0);
            Intervals(open, 1);
            Check(open.Nations[2].City.Stock.Amount("food") > 0 && Logged(open, "AiTrade", 2, -1), "Hungry AI did not import food");
            var closed = World(Calm); closed.Nations[2].City.Stock.SetStartingAmount("food", 0); closed.Diplomacy.credibility[2] = 5;
            for (int n = 1; n < 8; n++) if (n != 2) DiplomacyEngine.SetSanction(closed, n, 2, SanctionTier.Embargo, null);
            Intervals(closed, 1);
            Check(!Logged(closed, "AiTrade", 2, -1), "Embargoed AI still imported food");
        });
        Test("save_roundtrip_continues_identically", delegate
        {
            var a = World(); string reason;
            DiplomacyEngine.Sign(a, 0, 2, TreatyKind.Alliance, false); a.Trade(Id(a, 1), "food", 20, "gold", 5, out reason);
            DiplomacyEngine.DeclareWar(a, 7, 2, WarCause.Unprovoked); a.Diplomacy.credibility[5] = 25;
            Intervals(a, 7);
            var b = IntegratedWorld.Restore(a.Definition, a.Player.City.Definitions, DiplomacyFixture.Map(), a.Capture());
            Check(Describe(a.Capture()) == Describe(b.Capture()), "Restore changed state");
            for (int t = 0; t < 2000; t++) { a.Tick(); b.Tick(); }
            Check(Describe(a.Capture()) == Describe(b.Capture()), "Futures diverged after restore");
        });
        Test("version1_save_migrates_player_relations", delegate
        {
            var w = World(Calm); w.AiEnabled = false; string reason;
            Check(w.NegotiateTreaty(Id(w, 2), true, out reason), reason); w.Trade(Id(w, 2), "food", 20, "gold", 11, out reason);
            var old = w.Capture(); old.version = 1; old.diplomacy = null; old.relations = new RelationSnapshot[w.Relationships.Count];
            for (int i = 0; i < w.Relationships.Count; i++) { var r = w.Relationships[i]; old.relations[i] = new RelationSnapshot { id = r.Other, reason = r.LastReason, friendship = r.Friendship, trust = r.Trust, tension = r.Tension, treaty = r.TradeTreaty, pending = r.PendingFoodRequest, changed = r.LastTreatyChange, volume = r.TradeVolume }; }
            var m = IntegratedWorld.Restore(w.Definition, w.Player.City.Definitions, DiplomacyFixture.Map(), old);
            var before = w.Relation(Id(w, 2)); var after = m.Relation(Id(m, 2));
            Check(after.TradeTreaty && after.Friendship == before.Friendship && after.Trust == before.Trust && after.TradeVolume == before.TradeVolume && after.LastReason == before.LastReason, "Relation lost in migration");
            Check(m.Diplomacy.Wars.Count == 0 && m.Capture().version == IntegratedWorld.SaveVersion, "Migration state wrong");
            Check(m.Company(Id(m, 0) + ".co").Fundamental == w.Company(Id(w, 0) + ".co").Fundamental, "Market changed by migration");
        });
        Test("corrupt_diplomacy_saves_rejected", delegate
        {
            var w = World(Calm); DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
            var bad1 = w.Capture(); bad1.diplomacy.credibility[0] = 101;
            var bad2 = w.Capture(); bad2.diplomacy.wars[0].defender = bad2.diplomacy.wars[0].attacker;
            var bad3 = w.Capture(); bad3.diplomacy.nations[1] = "nobody";
            var bad4 = w.Capture(); bad4.diplomacy.sanction[9] = 3; // 1 → 1 self sanction
            foreach (var bad in new[] { bad1, bad2, bad3, bad4 })
            {
                bool rejected = false; try { IntegratedWorld.Restore(w.Definition, w.Player.City.Definitions, DiplomacyFixture.Map(), bad); } catch (ArgumentException) { rejected = true; }
                Check(rejected, "Corrupt diplomacy accepted");
            }
        });
        Test("aid_treaties_and_sanctions_never_mint_gold", delegate
        {
            var w = World(Calm); w.AiEnabled = false; long gold = Gold(w); string reason;
            Check(w.SendAid(Id(w, 2), "gold", 50, out reason), reason);
            Check(w.NegotiateTreaty(Id(w, 2), true, out reason), reason);
            Check(w.SetSanction(Id(w, 5), SanctionTier.Embargo, out reason) && w.SetSanction(Id(w, 5), SanctionTier.None, out reason), reason);
            Check(Gold(w) == gold, "Gold minted or destroyed by diplomacy");
            Check(w.DeclareWar(Id(w, 5), out reason), reason); long before = Gold(w); Intervals(w, 1);
            Check(Gold(w) == before - 2 * w.Definition.diplomacy.warGoldCost, "War upkeep should be the only sink");
        });
        Test("gift_opinion_gain_is_capped_per_interval", delegate
        {
            var w = World(Calm); w.AiEnabled = false; string reason; int before = w.Diplomacy.Opinion(2, 0);
            Check(w.SendAid(Id(w, 2), "gold", 300, out reason), reason); w.SendAid(Id(w, 2), "gold", 300, out reason);
            Check(w.Diplomacy.Opinion(2, 0) - before == w.Definition.diplomacy.giftOpinionCap, "Gift opinion not capped");
            Intervals(w, 1); int mid = w.Diplomacy.Opinion(2, 0);
            Check(w.SendAid(Id(w, 2), "gold", 50, out reason) && w.Diplomacy.Opinion(2, 0) > mid, "Budget did not reset next interval");
        });
        Test("market_risk_rises_for_nations_at_war_or_sanctioned", delegate
        {
            var a = World(Calm); var b = World(Calm); a.AiEnabled = b.AiEnabled = false; string reason;
            Check(a.DeclareWar(Id(a, 2), out reason), reason);
            for (int t = 0; t < a.Definition.marketIntervalTicks; t++) { a.Tick(); b.Tick(); }
            Check(a.Company("elf.m.co").PoliticalRisk > b.Company("elf.m.co").PoliticalRisk, "Enemy company risk unchanged");
            Check(a.Company("human.m.co").PoliticalRisk > b.Company("human.m.co").PoliticalRisk, "Aggressor company risk unchanged");
            Check(a.Company("druid.m.co").PoliticalRisk == b.Company("druid.m.co").PoliticalRisk, "Uninvolved company changed");
        });
        Test("ai_treaties_form_and_alliances_emerge_between_traders", delegate
        {
            var w = World(new[] { "pragmatic", "merchant", "peaceful", "peaceful", "merchant", "peaceful", "merchant", "peaceful" });
            Intervals(w, 160);
            int trade = 0, alliances = 0; foreach (var p in w.Diplomacy.Pairs) { if (p.A != 0 && p.Has(TreatyFlags.Trade)) trade++; if (p.Has(TreatyFlags.Alliance)) alliances++; }
            Check(trade >= 3, "AI nations did not sign trade treaties: " + trade);
            Check(alliances >= 1, "No alliance emerged among friendly traders");
        });
        Test("separate_peace_is_final_no_rejoin_loop", delegate
        {
            var w = World(Calm); var war = DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
            DiplomacyEngine.Join(w, war, 4, false, "test", false); w.Diplomacy.weariness[4] = 90;
            Intervals(w, 30);
            int joins = 0; foreach (var e in w.Diplomacy.Log) if (e.kind == "WarJoined" && e.actor == 4) joins++;
            Check(war.HasLeft(4) || w.Diplomacy.FindWar(war.Id) == null, "Tired joiner never left");
            Check(joins <= 1 && !war.Involves(4), "Joiner rejoined the same war after a separate peace");
        });
        Test("punitive_coalition_is_one_war_not_many", delegate
        {
            var w = World(new[] { "pragmatic", "military", "pragmatic", "military", "pragmatic", "pragmatic", "military", "pragmatic" });
            w.Diplomacy.credibility[5] = 5; for (int n = 1; n < 8; n++) if (n != 5) DiplomacyEngine.SetSanction(w, n, 5, SanctionTier.Tariff, null);
            int most = 0, punitive = 0;
            for (int i = 0; i < 40; i++)
            {
                Intervals(w, 1); int against = 0;
                foreach (var war in w.Diplomacy.Wars) if (war.Culprit == 5) against++;
                if (against > most) most = against;
            }
            foreach (var e in w.Diplomacy.Log) if (e.kind == "WarDeclared" && e.target == 5) punitive++;
            Check(punitive >= 1, "No punitive war against a collapsed reputation");
            Check(most == 1, "Several separate wars against the same nation: " + most);
        });
        Test("player_attacking_an_aggressor_joins_the_coalition_without_penalty", delegate
        {
            var w = World(Calm); w.AiEnabled = false; var war = DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked); string reason; WarCause cause; int called; bool joins;
            Check(w.PreviewWar(Id(w, 3), out cause, out called, out joins) == 0 && joins, "Preview should show a penalty-free coalition join");
            Check(w.DeclareWar(Id(w, 3), out reason) && war.OnDefenderSide(0) && Cred(w, 0) == 60 && w.Diplomacy.Wars.Count == 1, "Did not join the existing war: " + reason);
        });
        Test("voluntary_join_against_a_pact_partner_costs_credibility", delegate
        {
            var w = World(Calm); w.AiEnabled = false; string reason;
            Check(w.ProposeTreaty(Id(w, 3), TreatyKind.NonAggression, out reason) || true, reason);
            DiplomacyEngine.Sign(w, 0, 3, TreatyKind.NonAggression, false);
            var war = DiplomacyEngine.DeclareWar(w, 3, 2, WarCause.Unprovoked);
            Check(w.DeclareWar(Id(w, 3), out reason) && war.OnDefenderSide(0) && Cred(w, 0) == 45 && !w.Diplomacy.Pact(0, 3), "Pact breach while joining not penalized: " + Cred(w, 0));
        });
        Console.WriteLine((total - failures) + "/" + total + " diplomacy tests passed.");
        return failures == 0 ? 0 : 1;
    }
}
