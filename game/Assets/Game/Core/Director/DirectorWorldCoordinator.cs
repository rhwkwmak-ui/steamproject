using System;
using System.Collections.Generic;

namespace LivingNation.ZeldaDirector
{
    public enum FrontierEnding { None, Expedition, Garrison }
    public enum RealmDirection { Manual, Prosperity, Expansion }
    [Flags]
    public enum ReservedDuty { None = 0, Research = 1, Hero = 2, Trade = 4, Army = 8 }

    [Serializable]
    public sealed class DirectorWorldSnapshot
    {
        public int SchemaVersion;
        public long TickCount;
        public uint RngState;
        public int PlayerFactionIndex;
        public int FrontierEnding;
        public int RealmDirection, RaceTechnology;
        public int Patrons, DrillLeft, DrillLevel;
        public bool EliteBeforeHarvest;
        public int ReservedDuties;
        public ChemistrySnapshot Chemistry;
        public TacticalSnapshot Tactical;
        public HeroExpeditionSnapshot Hero;
        public CivicMinisterSnapshot Civic;
        public CombatSpawnerSnapshot Spawners;
        public GrailHeroSnapshot GrailHeroes;
        public TribulationSnapshot Tribulation;
        public TerritorySnapshot Territory;
        public WarFrontSnapshot WarFront;
        public VictorySnapshot Victory;
        public KingdomProgressionSnapshot Progression;
    }

    public sealed class DirectorWorldCoordinator
    {
        public const int CurrentSchemaVersion = 1;

        public readonly DirectorRules Rules;
        public readonly DeterministicRng Rng;
        public readonly WorldChemistrySystem Chemistry;
        public readonly TacticalCommandSystem Tactical;
        public readonly HeroExpeditionSystem Hero;
        public readonly CivicVitalityAndMinisterSystem Civic;
        public readonly CombatSpawnerSystem Spawners;
        public readonly GrailHeroSystem GrailHeroes;
        public readonly TribulationWaveSystem Tribulation;
        public readonly TerritoryExpansionSystem Territory;
        public readonly NationWarFrontSystem WarFront;
        public readonly VictoryProgressSystem Victory;
        public readonly KingdomProgressionSystem Progression;
        public readonly CameraDirectorController CameraDirector;

        public ManagedStructure Keep
        {
            get { for(int i=0;i<Civic.Structures.Count;i++) if(Civic.Structures[i].IsCapitalCastle) return Civic.Structures[i]; return null; }
        }
        public int PlayerFactionIndex { get; private set; }
        public long TickCount { get; private set; }
        public FrontierEnding Ending { get; internal set; }
        public RealmDirection Direction { get; internal set; }
        public int RaceTechnology { get; internal set; }
        public int Patrons { get; internal set; }
        public int DrillLeft { get; internal set; }
        public int DrillLevel { get; internal set; }
        public int SpawnTier { get { return 1 + Civic.MilitaryResearchTier + DrillLevel; } }
        // Old saves with tier 2 already granted both benefits. Only new elite-first saves opt out.
        internal bool EliteBeforeHarvest;
        public bool HarvestResearched { get { return RaceTechnology > 0 && !EliteBeforeHarvest; } }
        public ReservedDuty ReservedDuties { get; internal set; }

        private readonly List<DirectorEvent> events = new List<DirectorEvent>();
        internal List<DirectorEvent> EventsBuffer { get { return events; } }

        public DirectorWorldCoordinator(
            DirectorRules rules,
            int mapWidth,
            int mapHeight,
            GridCoord castleCell,
            int playerFactionIndex,
            uint seed)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (playerFactionIndex < 0) throw new ArgumentOutOfRangeException("playerFactionIndex");

            Rules = rules;
            PlayerFactionIndex = playerFactionIndex;
            Rng = new DeterministicRng(seed);
            Chemistry = new WorldChemistrySystem(mapWidth, mapHeight, rules);
            Tactical = new TacticalCommandSystem(rules, Chemistry);
            Hero = new HeroExpeditionSystem(rules, Chemistry, Tactical, castleCell);
            Civic = new CivicVitalityAndMinisterSystem(rules, Tactical);
            Spawners = new CombatSpawnerSystem(rules, Chemistry, new GridCoord(Math.Max(0, castleCell.X - 6), Math.Max(0, castleCell.Y - 6)));
            GrailHeroes = new GrailHeroSystem();
            Tribulation = new TribulationWaveSystem();
            Territory = new TerritoryExpansionSystem();
            WarFront = new NationWarFrontSystem();
            Victory = new VictoryProgressSystem();
            Progression = new KingdomProgressionSystem();
            CameraDirector = new CameraDirectorController(castleCell.X + 0.5, castleCell.Y + 0.5);
        }

        public void EmitExternal(DirectorEvent ev)
        {
            events.Add(ev);
        }

        public void Tick(
            double dt,
            double hourOfDay,
            int populationUsed,
            int populationCap,
            int warFatigue,
            IResourceLedger playerLedger,
            string raceId = "human")
        {
            if (Tribulation.Fallen || !DirectorValidation.IsFinitePositive(dt)) return;
            string activeRace = string.IsNullOrEmpty(raceId) ? "human" : raceId;

            Chemistry.Update(dt, hourOfDay, Rng, events, TickCount);
            bool hasSanctuary = (Chemistry.FlagsAt(Hero.CastleCell) & CellElementFlags.SanctuaryLit) != 0;
            Civic.Update(dt, PlayerFactionIndex, populationUsed, populationCap, warFatigue, hasSanctuary, playerLedger, events, TickCount);
            Spawners.TrainedTier = SpawnTier;
            Spawners.CadenceMultiplier = Progression.SpawnerCadenceMultiplier(activeRace);
            Spawners.Update(dt, PlayerFactionIndex, activeRace, RaceTechnology >= 2, Tactical, events, TickCount);
            Tribulation.Progression = Progression;
            Tribulation.PlayerRaceId = activeRace;
            Tribulation.Update(dt, Hero.CastleCell, Chemistry.Width, Chemistry.Height, playerLedger, Rng, GrailHeroes, events, TickCount,Tactical,PlayerFactionIndex,Civic);
            if(Tribulation.Fallen) return;
            GrailHeroes.Progression = Progression;
            GrailHeroes.PlayerRaceId = activeRace;
            GrailHeroes.Update(dt, Hero.CastleCell, Tribulation, events, TickCount,Tactical,PlayerFactionIndex);
            Tactical.Allies=GrailHeroes;
            Tactical.Raid=Tribulation;
            Tactical.ActiveWarFront=WarFront;
            Tactical.Progression=Progression;
            Tactical.PlayerRaceId=activeRace;
            Tactical.KeepCell=Hero.CastleCell;
            Tactical.Update(dt, PlayerFactionIndex, playerLedger, events, TickCount, Civic.GetPolicy(MinisterDepartment.Defense));
            Hero.Update(dt, PlayerFactionIndex, playerLedger, events, TickCount);
            TickCount++;
        }

        public void DrainEvents(List<DirectorEvent> into)
        {
            if (into == null) throw new ArgumentNullException("into");
            into.AddRange(events);
            events.Clear();
        }

        public DirectorWorldSnapshot Capture()
        {
            return new DirectorWorldSnapshot
            {
                SchemaVersion = CurrentSchemaVersion,
                TickCount = TickCount,
                FrontierEnding = (int)Ending,
                RealmDirection = (int)Direction,
                RaceTechnology = RaceTechnology,
                Patrons = Patrons, DrillLeft = DrillLeft, DrillLevel = DrillLevel,
                EliteBeforeHarvest = EliteBeforeHarvest,
                ReservedDuties = (int)ReservedDuties,
                RngState = Rng.State,
                PlayerFactionIndex = PlayerFactionIndex,
                Chemistry = Chemistry.Capture(),
                Tactical = Tactical.Capture(),
                Hero = Hero.Capture(),
                Civic = Civic.Capture(),
                Spawners = Spawners.Capture(),
                GrailHeroes = GrailHeroes.Capture(),
                Tribulation = Tribulation.Capture(),
                Territory = Territory.Capture(),
                WarFront = WarFront.Capture(),
                Victory = Victory.Capture(),
                Progression = Progression.Capture()
            };
        }

        public static DirectorWorldCoordinator Restore(DirectorRules rules, DirectorWorldSnapshot save)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (save == null || save.SchemaVersion != CurrentSchemaVersion ||
                (uint)save.Patrons >= 64 || LivingNation.Core.Sim.IntegratedWorld.CountPatrons(save.Patrons) > 3 ||
                (uint)save.DrillLevel > 1 || (uint)save.DrillLeft > LivingNation.Core.Sim.IntegratedWorld.DrillDuration ||
                (save.DrillLevel == 1 && save.DrillLeft != 0) ||
                (save.EliteBeforeHarvest && save.RaceTechnology != 2) ||
                (save.ReservedDuties & ~(int)(ReservedDuty.Research | ReservedDuty.Hero | ReservedDuty.Trade | ReservedDuty.Army)) != 0 ||
                !Enum.IsDefined(typeof(RealmDirection), save.RealmDirection) || save.RaceTechnology < 0 || save.RaceTechnology > 2 ||
                save.TickCount < 0 || !Enum.IsDefined(typeof(FrontierEnding), save.FrontierEnding) || save.RngState == 0u || save.PlayerFactionIndex < 0 ||
                save.Chemistry == null || save.Tactical == null || save.Hero == null || save.Civic == null)
            {
                throw new ArgumentException("Unsupported or corrupted DirectorWorldSnapshot.");
            }

            var coordinator = new DirectorWorldCoordinator(
                rules,
                save.Chemistry.Width,
                save.Chemistry.Height,
                save.Hero.CastleCell,
                save.PlayerFactionIndex,
                save.RngState);

            coordinator.Chemistry.Restore(save.Chemistry);
            coordinator.Tactical.Restore(save.Tactical);
            coordinator.Hero.Restore(save.Hero);
            coordinator.Civic.Restore(save.Civic);
            if (save.Spawners != null) coordinator.Spawners.Restore(save.Spawners);
            if (save.GrailHeroes != null) coordinator.GrailHeroes.Restore(save.GrailHeroes);
            if (save.Tribulation != null) coordinator.Tribulation.Restore(save.Tribulation);
            if (save.Territory != null) coordinator.Territory.Restore(save.Territory);
            if (save.WarFront != null) coordinator.WarFront.Restore(save.WarFront);
            if (save.Victory != null) coordinator.Victory.Restore(save.Victory);
            if (save.Progression != null) coordinator.Progression.Restore(save.Progression);
            coordinator.Rng.Restore(save.RngState);
            coordinator.Patrons = save.Patrons;
            coordinator.DrillLevel = save.DrillLevel;
            coordinator.DrillLeft = save.DrillLeft;
            coordinator.TickCount = save.TickCount;
            coordinator.Ending = (FrontierEnding)save.FrontierEnding;
            coordinator.Direction = (RealmDirection)save.RealmDirection;
            coordinator.RaceTechnology = save.RaceTechnology;
            coordinator.EliteBeforeHarvest = save.EliteBeforeHarvest;
            coordinator.ReservedDuties = (ReservedDuty)save.ReservedDuties;
            coordinator.events.Clear();
            return coordinator;
        }
    }
}
