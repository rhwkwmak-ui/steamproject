using System.IO;
using LivingNation.Core.Sim;
using LivingNation.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace LivingNation.Tests
{
    // Real Resources data + JSON persistence for diplomacy (docs/35). Core rules are covered by tests/Core/DiplomacyTests.cs.
    public sealed class DiplomacyIntegrationTests
    {
        private static IntegratedWorld Create(int player = 0)
        { var s = GameDataLoader.LoadFromResources(); return new IntegratedWorld(IntegratedPersistence.LoadDefinition(), s.Definitions, s.Map, player); }

        [Test] public void RealDiplomacyDataLoadsForEveryLeader()
        {
            var definition = IntegratedPersistence.LoadDefinition();
            Assert.That(definition.diplomacy, Is.Not.Null);
            Assert.That(definition.diplomacy.personalities.Length, Is.EqualTo(4));
            for (int i = 0; i < 8; i++)
            {
                var w = Create(i);
                Assert.That(w.Diplomacy.Count, Is.EqualTo(8)); Assert.That(w.Diplomacy.Pairs.Count, Is.EqualTo(28));
                Assert.That(w.Diplomacy.Credibility(i), Is.EqualTo(definition.diplomacy.startCredibility));
            }
        }

        [Test] public void DiplomacyStateSurvivesJsonRoundTripAndContinuesIdentically()
        {
            var w = Create(); string reason;
            Assert.That(w.ProposeTreaty("elf.m", TreatyKind.NonAggression, out reason), Is.True, reason);
            Assert.That(w.SetSanction("druid.f", SanctionTier.Tariff, out reason), Is.True, reason);
            Assert.That(w.SendAid("human.f", "gold", 50, out reason), Is.True, reason);
            Assert.That(w.DeclareWar("zerg.f", out reason), Is.True, reason);
            for (int t = 0; t < 600; t++) w.Tick();
            var setup = GameDataLoader.LoadFromResources(); var clock = new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame);
            string json = IntegratedPersistence.Encode(w, clock); SimClock restoredClock;
            Assert.That(JsonUtility.FromJson<IntegratedSave>(json).schema, Is.EqualTo(IntegratedPersistence.Schema));
            var restored = IntegratedPersistence.Decode(json, setup, w.Definition, out restoredClock);
            Assert.That(JsonUtility.ToJson(restored.Capture()), Is.EqualTo(JsonUtility.ToJson(w.Capture())));
            for (int t = 0; t < 1500; t++) { w.Tick(); restored.Tick(); }
            Assert.That(JsonUtility.ToJson(restored.Capture()), Is.EqualTo(JsonUtility.ToJson(w.Capture())), "Diplomacy diverged after JSON round-trip.");
        }

        [Test] public void Schema2SaveMigratesWithPlayerRelations()
        {
            var w = Create(); string reason;
            Assert.That(w.NegotiateTreaty("elf.m", true, out reason), Is.True, reason);
            for (int t = 0; t < 120; t++) w.Tick();
            var setup = GameDataLoader.LoadFromResources(); var clock = new SimClock(10, 10);
            var save = JsonUtility.FromJson<IntegratedSave>(IntegratedPersistence.Encode(w, clock));
            // Rebuild exactly what schema 2 (world v1) stored: the player's 7 relations and no diplomacy block.
            save.schema = 2; save.contentHash = IntegratedPersistence.ContentHash(2); save.world.version = 1; save.world.diplomacy = null;
            save.world.relations = new RelationSnapshot[w.Relationships.Count];
            for (int i = 0; i < w.Relationships.Count; i++)
            { var r = w.Relationships[i]; save.world.relations[i] = new RelationSnapshot { id = r.Other, reason = r.LastReason, friendship = r.Friendship, trust = r.Trust, tension = r.Tension, treaty = r.TradeTreaty, pending = r.PendingFoodRequest, changed = r.LastTreatyChange, volume = r.TradeVolume }; }
            SimClock migratedClock;
            var migrated = IntegratedPersistence.Decode(JsonUtility.ToJson(save), setup, w.Definition, out migratedClock);
            Assert.That(migrated.Relation("elf.m").TradeTreaty, Is.True);
            Assert.That(migrated.Relation("elf.m").Friendship, Is.EqualTo(w.Relation("elf.m").Friendship));
            Assert.That(migrated.Capture().version, Is.EqualTo(IntegratedWorld.SaveVersion));
            for (int t = 0; t < 300; t++) migrated.Tick();
            Assert.That(migrated.Diplomacy.Count, Is.EqualTo(8));
        }

        // Real fixture: the experimental save GPT created on 2026-11-24 (saves/, Git-excluded). Skipped when absent.
        [Test] public void ExistingLocalSaveStillLoads()
        {
            if (!File.Exists(IntegratedPersistence.SavePath)) Assert.Ignore("No local save at " + IntegratedPersistence.SavePath);
            string json = File.ReadAllText(IntegratedPersistence.SavePath);
            var header = JsonUtility.FromJson<IntegratedSave>(json);
            if (header.contentHash != IntegratedPersistence.ContentHash(header.schema)) Assert.Inconclusive("Local save was made with different content; it is rejected by design.");
            var setup = GameDataLoader.LoadFromResources(); SimClock clock;
            var world = IntegratedPersistence.Decode(json, setup, IntegratedPersistence.LoadDefinition(), out clock);
            Assert.That(world.Nations.Count, Is.EqualTo(8));
            Assert.That(world.Diplomacy.Pairs.Count, Is.EqualTo(28));
            for (int t = 0; t < 200; t++) world.Tick();
        }

        [Test] public void CorruptDiplomacyJsonLeavesCurrentWorldUntouched()
        {
            var w = Create(); var setup = GameDataLoader.LoadFromResources(); var clock = new SimClock(10, 5);
            var save = JsonUtility.FromJson<IntegratedSave>(IntegratedPersistence.Encode(w, clock));
            save.world.diplomacy.credibility[0] = 999;
            string before = JsonUtility.ToJson(w.Capture()); SimClock ignored;
            Assert.Throws<System.ArgumentException>(() => IntegratedPersistence.Decode(JsonUtility.ToJson(save), setup, w.Definition, out ignored));
            Assert.That(JsonUtility.ToJson(w.Capture()), Is.EqualTo(before));
        }
    }
}
