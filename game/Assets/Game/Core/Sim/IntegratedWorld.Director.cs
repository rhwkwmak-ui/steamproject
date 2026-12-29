using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    public sealed class StockpileLedgerAdapter : IResourceLedger
    {
        private readonly Stockpile stockpile;

        public StockpileLedgerAdapter(Stockpile stockpile)
        {
            if (stockpile == null) throw new ArgumentNullException("stockpile");
            this.stockpile = stockpile;
        }

        public int Amount(string resourceId)
        {
            return stockpile.Amount(resourceId);
        }

        public int Capacity(string resourceId)
        {
            return stockpile.Capacity(resourceId);
        }

        public bool CanAfford(IList<LedgerCost> costs, out string missingResourceId)
        {
            missingResourceId = null;
            if (costs == null || costs.Count == 0) return true;
            var converted = new ResourceAmount[costs.Count];
            for (int i = 0; i < costs.Count; i++)
                converted[i] = new ResourceAmount(costs[i].ResourceId, costs[i].Amount);
            return stockpile.CanAfford(converted, out missingResourceId);
        }

        public bool TrySpend(IList<LedgerCost> costs, out string missingResourceId)
        {
            missingResourceId = null;
            if (costs == null || costs.Count == 0) return true;
            var converted = new ResourceAmount[costs.Count];
            for (int i = 0; i < costs.Count; i++)
                converted[i] = new ResourceAmount(costs[i].ResourceId, costs[i].Amount);
            return stockpile.TrySpend(converted, out missingResourceId);
        }

        public int Deposit(string resourceId, int amount)
        {
            return stockpile.Deposit(resourceId, amount);
        }
    }

    public sealed partial class IntegratedWorld
    {
        private DirectorWorldCoordinator director;
        private DirectorRules directorRules;
        private StockpileLedgerAdapter playerDirectorLedger;
        private string[] cachedNationRaces;

        public bool HasDirector { get { return director != null; } }
        public DirectorWorldCoordinator Director { get { return director; } }
        public IResourceLedger PlayerDirectorLedger { get { return playerDirectorLedger; } }

        public void StartDirector(int seed)
        {
            if (HasDirector) throw new InvalidOperationException("Director systems already initialized.");
            directorRules = DirectorRules.CreateDefaultExperimental();
            GameSimulation city = Player.City;
            playerDirectorLedger = new StockpileLedgerAdapter(city.Stock);

            GridCoord castle = FindCastleGridCoord(city, Player.Race.castle);
            director = new DirectorWorldCoordinator(
                directorRules,
                city.Map.Width,
                city.Map.Height,
                castle,
                PlayerIndex,
                (uint)(seed == 0 ? 20261207 : Math.Abs(seed)));

            director.Tactical.UseCityNavigation(city.Map, city.Paths);
            director.GrailHeroes.UseCityNavigation(city.Map, city.Paths);
            director.Tribulation.UseCityNavigation(city.Map, city.Paths);
            SyncDirectorTopology();
            SeedInitialDirectorWorld(city, castle);
            BeginLedger(null);
            BeginLife(null);
        }

        internal DirectorWorldSnapshot CaptureDirector()
        {
            return HasDirector ? director.Capture() : null;
        }

        internal void RestoreDirector(DirectorWorldSnapshot snapshot)
        {
            if (snapshot == null) return;
            directorRules = DirectorRules.CreateDefaultExperimental();
            playerDirectorLedger = new StockpileLedgerAdapter(Player.City.Stock);
            director = DirectorWorldCoordinator.Restore(directorRules, snapshot);
            ApplyPatrons();
            if (director.Progression != null) director.Tactical.ResumeDoctrine(PlayerIndex, Player.Race.id, director.Progression, snapshot.Tactical);
            director.Tactical.UseCityNavigation(Player.City.Map, Player.City.Paths);
            director.GrailHeroes.UseCityNavigation(Player.City.Map, Player.City.Paths);
            director.Tribulation.UseCityNavigation(Player.City.Map, Player.City.Paths);
        }

        private static GridCoord FindCastleGridCoord(GameSimulation city, string castleId)
        {
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                Building b = city.Buildings[i];
                if (b.Def.Id == castleId || b.Def.Id == "town_center")
                    return new GridCoord(b.Origin.X + b.Def.Size / 2, b.Origin.Y + b.Def.Size / 2);
            }
            return new GridCoord(city.Map.Width / 2, city.Map.Height / 2);
        }

        private void SeedInitialDirectorWorld(GameSimulation city, GridCoord castle)
        {
            int castleRegion = FindNearPassableRegion(city, castle);

            // Spawn 1 Melee Vanguard + 1 Ranged Support flanking the castle courtyard (combined arms from Day 1).
            CombatUnitDef meleeDef = directorRules.FindCombatUnitByRole(Player.Race.id, CombatUnitRole.Melee);
            CombatUnitDef rangedDef = directorRules.FindCombatUnitByRole(Player.Race.id, CombatUnitRole.Ranged);
            GridCoord guardSpot1 = FindReachableCellNear(city, new GridCoord(castle.X - 4, castle.Y - 1), castleRegion, castle, 2);
            GridCoord guardSpot2 = FindReachableCellNear(city, new GridCoord(castle.X - 1, castle.Y - 4), castleRegion, castle, 2);
            CombatUnit g1 = director.Tactical.SpawnCombatUnit(PlayerIndex, meleeDef.Id, guardSpot1, guardSpot1);
            CombatUnit g2 = director.Tactical.SpawnCombatUnit(PlayerIndex, rangedDef.Id, guardSpot2, guardSpot2);
            director.Tactical.IssueDefendPost(PlayerIndex, new int[] { g1.Id }, guardSpot1, 4, null, 0, true);
            director.Tactical.IssueDefendPost(PlayerIndex, new int[] { g2.Id }, guardSpot2, 4, null, 0, true);

            // Place 3 Zelda-style field curiosity landmarks on reachable outer sectors of the map.
            GridCoord ruinCell = FindReachableCellNear(city, new GridCoord(5, Math.Max(4, city.Map.Height - 7)), castleRegion, castle, 6);
            GridCoord shrineCell = FindReachableCellNear(city, new GridCoord(Math.Max(4, city.Map.Width - 7), 6), castleRegion, castle, 6);
            GridCoord dragonCell = FindReachableCellNear(city, new GridCoord(Math.Max(5, city.Map.Width - 6), Math.Max(5, city.Map.Height - 6)), castleRegion, castle, 8);

            director.Hero.AddLandmark("ruin_ancient_forge", ruinCell);
            director.Hero.AddLandmark("shrine_wind_crest", shrineCell);
            director.Hero.AddLandmark("boss_ember_dragon", dragonCell);

            // Place 2 strategic frontier capture zones guarded by hostile raiders (distance >= 8 from castle).
            GridCoord westZone = FindReachableCellNear(city, new GridCoord(6, 7), castleRegion, castle, 7);
            GridCoord eastZone = FindReachableCellNear(city, new GridCoord(Math.Max(6, city.Map.Width - 7), Math.Max(6, city.Map.Height / 2 + 4)), castleRegion, castle, 7);

            director.Tactical.AddCaptureZone("서북 광맥 요충지", westZone, 2, -1);
            director.Tactical.AddCaptureZone("동부 변경 봉화대", eastZone, 2, -1);

            int hostileFaction = (PlayerIndex + 1) % Nations.Count;
            CombatUnit r1 = director.Tactical.SpawnCombatUnit(hostileFaction, "raider_hostile", westZone, westZone);
            r1.Policy = RetreatPolicy.HoldToLast;
            director.Tactical.IssueDefendPost(hostileFaction, new int[] { r1.Id }, westZone, 2, null, 0);

            CombatUnit r2 = director.Tactical.SpawnCombatUnit(hostileFaction, "raider_bowman", eastZone, eastZone);
            r2.Policy = RetreatPolicy.HoldToLast;
            director.Tactical.IssueDefendPost(hostileFaction, new int[] { r2.Id }, eastZone, 2, null, 0);

            // Seed the Castle Keep as a live StarCraft Blood-style combat spawner targeting the western frontier zone.
            CombatSpawnerBuilding keepSpawner = director.Spawners.AddSpawner(
                PlayerIndex,
                CombatSpawnerKind.CastleKeep,
                Player.Race.name + " 본성 병영",
                castle,
                CombatUnitRole.Melee,
                westZone,
                14.0);
            director.Spawners.SetGlobalAttackZone(westZone, 3, PlayerIndex, null, null, 0);
            keepSpawner.UseGlobalAttackZone = true;
        }

        public const int EliteUnlockGoldCost = 120;
        public const int EliteUnlockIronCost = 15;
        public const int HarvestGoldCost = 75;
        public const int HarvestFoodCost = 10;

        public bool TryUnlockEliteDoctrine(out string message)
        {
            if (!HasDirector)
            {
                message = "전술 시스템이 초기화되지 않았습니다.";
                return false;
            }
            if (director.RaceTechnology >= 2)
            {
                CombatUnitDef unlocked = directorRules.FindCombatUnit(Player.Race.id + "_elite");
                message = (unlocked != null ? unlocked.DisplayName : "정예 병종") + " 편제가 이미 해금되어 있습니다.";
                return false;
            }
            var costs = new List<LedgerCost>
            {
                new LedgerCost("gold", EliteUnlockGoldCost),
                new LedgerCost("iron", EliteUnlockIronCost)
            };
            string missing;
            if (!playerDirectorLedger.TrySpend(costs, out missing))
            {
                message = "정예 병종 해금 자원 부족 (" + missing + ") · 필요 금 " + EliteUnlockGoldCost + " · 철 " + EliteUnlockIronCost;
                return false;
            }
            director.EliteBeforeHarvest = !director.HarvestResearched;
            director.RaceTechnology = 2;
            CombatUnitDef eliteDef = directorRules.FindCombatUnit(Player.Race.id + "_elite");
            string eliteName = eliteDef != null ? eliteDef.DisplayName : "종족 정예";
            message = "[" + eliteName + "] 정예 병종 연구 완료! 이제 즉시 소집할 수 있습니다.";
            return true;
        }

        public bool TryResearchTechnology(string techId, out string message)
        {
            if (!HasDirector)
            {
                message = "연구 시스템이 초기화되지 않았습니다.";
                return false;
            }
            if (techId == "drill") return BeginDrill(out message);
            if (techId == "heritage")
            {
                if (director.HarvestResearched)
                {
                    message = "[" + HeritageStudy + "] 기술은 이미 연구가 완료되었습니다.";
                    return false;
                }
                string missing;
                if (!playerDirectorLedger.TrySpend(new LedgerCost[] { new LedgerCost("gold", HarvestGoldCost), new LedgerCost("food", HarvestFoodCost) }, out missing))
                {
                    message = HeritageStudy + " 연구 자원 부족 (" + missing + ") · 필요 금화 75 · 식량 10";
                    return false;
                }
                director.EliteBeforeHarvest = false;
                director.RaceTechnology = Math.Max(1, director.RaceTechnology);
                message = "기술 연구 완료: [" + HeritageStudy + "] (식량 시설 생산량 영구 증폭!)";
                return true;
            }
            if (techId == "elite")
            {
                return TryUnlockEliteDoctrine(out message);
            }
            if (techId == "racial_apex")
            {
                return TryResearchRacialApex(out message);
            }
            return director.Civic.TryDirectResearchBranch(techId, PlayerIndex, playerDirectorLedger, out message);
        }

        public bool TryResearchRacialApex(out string message)
        {
            if (!HasDirector || director.Progression == null)
            {
                message = "연구 시스템이 초기화되지 않았습니다.";
                return false;
            }
            bool prereq = director.RaceTechnology > 0
                || director.Civic.EconomyResearchTier > 0
                || director.Civic.MilitaryResearchTier > 0
                || director.Civic.CivicResearchTier > 0;
            return director.Progression.TryResearchRacialApex(
                Player.Race.id,
                prereq,
                director.Hero.CastleCell,
                playerDirectorLedger,
                director.EventsBuffer,
                director.TickCount,
                out message);
        }

        public bool TryPickKingdomBoon(int slotIndex, out string message)
        {
            if (!HasDirector || director.Progression == null)
            {
                message = "축복 시스템이 초기화되지 않았습니다.";
                return false;
            }
            return director.Progression.PickBoon(
                slotIndex,
                director.Keep,
                director.Hero.CastleCell,
                director.EventsBuffer,
                director.TickCount,
                out message);
        }

        public void SetCampaignOath(CampaignOathKind oath)
        {
            if (!HasDirector || director.Progression == null) return;
            director.Progression.SetCampaignOath(oath);
        }

        public bool TryResolveDiplomaticIncident(int choiceIndex, out string message)
        {
            if (!HasDirector || director.Progression == null || !director.Progression.HasPendingIncident)
            {
                message = "처리할 외교 사건이 없습니다.";
                return false;
            }
            DiplomaticIncidentKind asked = (DiplomaticIncidentKind)director.Progression.ActiveIncident.Kind;
            DiplomaticIncidentResolution res;
            bool ok = director.Progression.ResolveActiveIncident(
                choiceIndex,
                playerDirectorLedger,
                director.Hero.CastleCell,
                director.EventsBuffer,
                director.TickCount,
                out res);
            message = res != null ? res.Summary : "외교 선택을 처리할 수 없습니다.";
            if (!ok || res == null) return false;
            // Relief really arrives: the food leaves our granary and reaches theirs.
            if (asked == DiplomaticIncidentKind.FamineReliefCall && choiceIndex < 2 && res.NationIndex >= 0 && res.NationIndex < Nations.Count && res.NationIndex != PlayerIndex)
                Nations[res.NationIndex].City.Stock.Deposit("food", choiceIndex == 0 ? 45 : 35);

            if (Diplomacy != null && res.NationIndex >= 0 && res.NationIndex < Nations.Count && res.NationIndex != PlayerIndex)
            {
                if (res.OpinionDelta != 0) DiplomacyEngine.Opinion(this, res.NationIndex, PlayerIndex, res.OpinionDelta);
                if (res.TrustDelta != 0) DiplomacyEngine.Trust(this, res.NationIndex, PlayerIndex, res.TrustDelta);
                if (res.CredibilityDelta != 0) DiplomacyEngine.Credibility(this, PlayerIndex, res.CredibilityDelta);
                if (res.TensionDelta != 0) DiplomacyEngine.Tension(this, PlayerIndex, res.NationIndex, res.TensionDelta);
                DiplomacyEngine.Record(this, "RoyalEnvoy", PlayerIndex, res.NationIndex, res.CredibilityDelta, res.Summary, false);
            }
            if (res.HappinessDelta != 0) director.Civic.AdjustHappiness(res.HappinessDelta);
            if (res.MoraleDelta != 0 || res.HealAllUnits)
                director.Tactical.BoostFactionMoraleAndHealth(PlayerIndex, res.MoraleDelta, res.HealAllUnits);
            return true;
        }

        private static int FindNearPassableRegion(GameSimulation city, GridCoord anchor)
        {
            for (int r = 0; r <= 6; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        Cell c = new Cell(anchor.X + dx, anchor.Y + dy);
                        if (city.Map.IsPassable(c))
                        {
                            int reg = city.Map.RegionOf(c);
                            if (reg != 0) return reg;
                        }
                    }
                }
            }
            return 0;
        }

        public GridCoord FindSpawnNearCastle()
        {
            GameSimulation city = Player.City;
            GridCoord castle = director != null ? director.Hero.CastleCell : FindCastleGridCoord(city, Player.Race.castle);
            int region = FindNearPassableRegion(city, castle);
            return FindReachableCellNear(city, new GridCoord(castle.X, castle.Y + 2), region, castle, 1);
        }

        private static GridCoord ClampToMap(GameSimulation city, GridCoord c)
        {
            int x = Math.Max(0, Math.Min(city.Map.Width - 1, c.X));
            int y = Math.Max(0, Math.Min(city.Map.Height - 1, c.Y));
            return new GridCoord(x, y);
        }

        private static GridCoord FindReachableCellNear(GameSimulation city, GridCoord preferred, int requiredRegion, GridCoord avoidCenter, int minDistFromAvoid)
        {
            preferred = ClampToMap(city, preferred);
            int adaptiveMinDist = Math.Min(minDistFromAvoid, Math.Max(1, Math.Min(city.Map.Width, city.Map.Height) / 4));
            int minSq = adaptiveMinDist * adaptiveMinDist;
            GridCoord firstPassableFallback = preferred;
            bool hasFallback = false;

            for (int radius = 0; radius < Math.Max(city.Map.Width, city.Map.Height); radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Math.Abs(dx) != radius && Math.Abs(dy) != radius) continue;
                        Cell candidate = new Cell(preferred.X + dx, preferred.Y + dy);
                        if (!city.Map.IsPassable(candidate)) continue;
                        if (requiredRegion != 0 && city.Map.RegionOf(candidate) != requiredRegion) continue;
                        GridCoord gc = new GridCoord(candidate.X, candidate.Y);
                        if (!hasFallback) { firstPassableFallback = gc; hasFallback = true; }
                        if (gc.DistanceSquared(avoidCenter) < minSq) continue;
                        return gc;
                    }
                }
            }
            return hasFallback ? firstPassableFallback : ClampToMap(city, avoidCenter);
        }

        public void SyncDirectorTopology()
        {
            if (!HasDirector) return;
            GameSimulation city = Player.City;
            string castleId = Player.Race.castle;

            for (int i = 0; i < city.Nodes.Count; i++)
            {
                ResourceNode node = city.Nodes[i];
                if (node.Def.Id == "wood" && node.Remaining > 0)
                    director.Chemistry.SetFlammable(new GridCoord(node.Cell.X, node.Cell.Y), true);
            }

            int racialSynergy = 0;
            int nutrientCount = 0;
            int elfSanctuaryCount = 0;
            int druidGroveCount = 0;
            int humanGuildCount = 0;
            for (int i = 0; i < city.Buildings.Count; i++)
            {
                Building b = city.Buildings[i];
                if (!b.Completed) continue;
                bool isCastle = b.Def.Id == castleId || b.Def.Id == "town_center";
                director.Civic.RegisterOrGetStructure(b.Id, b.Def.DisplayName, isCastle, isCastle ? 500 : 120, isCastle ? 0 : 1);
                for (int y = 0; y < b.Def.Size; y++)
                    for (int x = 0; x < b.Def.Size; x++)
                        director.Chemistry.SetFlammable(new GridCoord(b.Origin.X + x, b.Origin.Y + y), !isCastle);

                if (b.Def.Id == "zerg_nutrient") nutrientCount++;
                else if (b.Def.Id == "sun_garden" || b.Def.Id == "elf_pool") elfSanctuaryCount++;
                else if (b.Def.Id == "druid_tree" || b.Def.Id == "public_bath") druidGroveCount++;
                else if (b.Def.Id == "guild_market" || b.Def.Id == "study_hall") humanGuildCount++;
            }

            if (director.Progression != null)
            {
                string rid = Player.Race.id;
                if (rid == "zerg")
                {
                    racialSynergy = Math.Min(3, nutrientCount);
                    director.Progression.SpawnerCooldownMultiplier = Math.Max(0.76, 1.0 - racialSynergy * 0.08);
                    director.Progression.PassiveUnitRegenPerSecond = 0.0;
                    director.Progression.RacialRangedAttackMultiplier = 1.0;
                    director.Progression.RacialTradeGoldMultiplier = 1.0;
                }
                else if (rid == "elf")
                {
                    racialSynergy = Math.Min(3, elfSanctuaryCount);
                    director.Progression.SpawnerCooldownMultiplier = 1.0;
                    director.Progression.PassiveUnitRegenPerSecond = 0.0;
                    director.Progression.RacialRangedAttackMultiplier = 1.0 + racialSynergy * 0.08;
                    director.Progression.RacialTradeGoldMultiplier = 1.0;
                }
                else if (rid == "druid")
                {
                    racialSynergy = Math.Min(3, druidGroveCount);
                    director.Progression.SpawnerCooldownMultiplier = 1.0;
                    director.Progression.PassiveUnitRegenPerSecond = racialSynergy * 1.2;
                    director.Progression.RacialRangedAttackMultiplier = 1.0;
                    director.Progression.RacialTradeGoldMultiplier = 1.0;
                }
                else
                {
                    racialSynergy = Math.Min(3, humanGuildCount);
                    director.Progression.SpawnerCooldownMultiplier = 1.0;
                    director.Progression.PassiveUnitRegenPerSecond = 0.0;
                    director.Progression.RacialRangedAttackMultiplier = 1.0;
                    director.Progression.RacialTradeGoldMultiplier = 1.0 + racialSynergy * 0.08;
                }
                director.Progression.RacialSynergyCount = racialSynergy;
            }

            Unit hero = city.LeaderHero;
            if (hero != null)
            {
                if (director.Hero.IsRecovering)
                {
                    // Keep recovering hero safely at the castle entrance.
                    GridCoord spawn = FindSpawnNearCastle();
                    director.Hero.SetPosition(spawn.X + 0.5, spawn.Y + 0.5);
                }
                else
                {
                    director.Hero.SetPosition(hero.X, hero.Y);
                }
            }
        }

        internal void TickDirector()
        {
            if (!HasDirector) return;
            SyncDirectorTopology();
            GameSimulation city = Player.City;
            UpdateDistricts();
            double hour = city.MinuteOfDay / 60.0;
            int weariness = Diplomacy != null ? Diplomacy.Weariness(PlayerIndex) : 0;
            director.Tick(city.TickSeconds, hour, city.PopulationUsed, city.PopulationCap, weariness, playerDirectorLedger, Player.Race.id);
            if (Diplomacy != null && director.WarFront != null)
            {
                if (cachedNationRaces == null || cachedNationRaces.Length != Nations.Count)
                {
                    cachedNationRaces = new string[Nations.Count];
                    for (int i = 0; i < Nations.Count; i++) cachedNationRaces[i] = Nations[i].Race.id;
                }
                director.WarFront.Update(city.TickSeconds, PlayerIndex, director.Hero.CastleCell, Diplomacy, cachedNationRaces, director.Tactical, playerDirectorLedger, director.EventsBuffer, director.TickCount);
            }
            if (director.Victory != null && TickCount % 25 == 0)
            {
                director.Victory.Evaluate(PlayerIndex, director, playerDirectorLedger, Diplomacy, true, director.EventsBuffer, director.TickCount);
            }
            if (director.Progression != null)
            {
                if (TickCount % 10 == 0)
                {
                    int completedCount = 0;
                    for (int i = 0; i < city.Buildings.Count; i++)
                        if (city.Buildings[i].Completed) completedCount++;
                    bool hasResearch = director.RaceTechnology > 0
                        || director.Civic.EconomyResearchTier > 0
                        || director.Civic.CivicResearchTier > 0
                        || director.Civic.MilitaryResearchTier > 0
                        || director.DrillLevel > 0
                        || director.Progression.RacialApexTier > 0;
                    bool hasZoneOrTreaty = false;
                    for (int i = 0; i < director.Tactical.Zones.Count; i++)
                        if (director.Tactical.Zones[i].OwnerFaction == PlayerIndex) { hasZoneOrTreaty = true; break; }
                    if (!hasZoneOrTreaty && Diplomacy != null)
                    {
                        for (int n = 0; n < Nations.Count; n++)
                        {
                            if (n == PlayerIndex) continue;
                            var pair = Diplomacy.Pair(PlayerIndex, n);
                            if (pair != null && pair.Treaties != TreatyFlags.None) { hasZoneOrTreaty = true; break; }
                        }
                    }
                    director.Progression.EvaluateMilestones(
                        HasFrontierFarm() || completedCount >= 2,
                        director.Tribulation.HighestClearedStage,
                        hasResearch,
                        director.GrailHeroes.TotalSummons,
                        hasZoneOrTreaty,
                        director.Hero.CastleCell,
                        playerDirectorLedger,
                        director.EventsBuffer,
                        director.TickCount);

                    director.Progression.CheckAndOfferBossBoon(
                        director.Tribulation.HighestClearedStage,
                        director.Victory != null && director.Victory.Achieved != CampaignVictoryKind.None,
                        director.Rng,
                        director.Hero.CastleCell,
                        director.EventsBuffer,
                        director.TickCount);
                }

                // Diplomatic envoy incidents: calm periodic foreign leader encounters based on personality & world state
                int candIdx = -1;
                string candName = null;
                string candPers = null;
                bool candWar = false;
                bool candRebuild = false;
                bool candAllied = false;
                if (Diplomacy != null && Nations.Count > 1 && !director.Progression.HasPendingIncident && director.Progression.IncidentCooldownSeconds <= city.TickSeconds * 2.0)
                {
                    int pick = director.Rng.NextInt(0, Nations.Count - 1);
                    if (pick >= PlayerIndex) pick++;
                    // A neighbour struck by a real calamity comes first.
                    int suffering = NeighborInNeed();
                    if (suffering >= 0) pick = suffering;
                    candIdx = pick;
                    candName = Nations[pick].Leader.name;
                    candPers = Nations[pick].Leader.personality;
                    candWar = Diplomacy.WarBetween(PlayerIndex, pick) != null;
                    candRebuild = suffering == pick || Rebuilding(pick);
                    candAllied = Diplomacy.Allied(PlayerIndex, pick);
                }
                director.Progression.TickIncidentTimer(
                    city.TickSeconds,
                    candIdx,
                    candName,
                    candPers,
                    candWar,
                    candRebuild,
                    candAllied,
                    director.Rng,
                    director.Hero.CastleCell,
                    director.EventsBuffer,
                    director.TickCount);
                if (candIdx >= 0 && director.Progression.HasPendingIncident && director.Progression.ActiveIncident.Kind == (int)DiplomaticIncidentKind.FamineReliefCall)
                    director.Progression.ActiveIncident.Dialogue = ReliefPlea(candIdx);
            }
            if (director.Direction != RealmDirection.Manual && TickCount % 50 == 0) RunRealmDirection();
            if (director.Ending == FrontierEnding.None && HasFrontierFarm())
            {
                foreach (var landmark in director.Hero.Landmarks)
                    if (landmark.Cleared) { director.Ending = FrontierEnding.Expedition; return; }
                foreach (var zone in director.Tactical.Zones)
                    if (zone.OwnerFaction == PlayerIndex) { director.Ending = FrontierEnding.Garrison; return; }
            }
        }

        public bool HasFrontierFarm()
        {
            foreach (var building in Player.City.Buildings)
                if (building.Completed && (building.Def.Id == "sun_garden" || Definition.Recipe(building.Def.Id) != null)) return true;
            return false;
        }

        // Stage 5: Readable Korean summary of why a foreign leader trusts, fears, or resents the player.
        public string LeaderMemorySummary(int nationIndex)
        {
            if (nationIndex < 0 || nationIndex >= Nations.Count || nationIndex == PlayerIndex || Diplomacy == null)
                return "특이 기억 없음";
            if (Diplomacy.WarBetween(PlayerIndex, nationIndex) != null)
                return "현재 전쟁 중 (교역 차단 · 강경 대응)";
            if (Caution(nationIndex) > 0.05)
                return "배신·파기 기억으로 경계 중 (신뢰 요구 상향)";
            if (Rebuilding(nationIndex))
                return "패전·약탈 피해 복구 중 (방어적 거래)";
            SanctionTier sanction = Diplomacy.StrongestSanction(PlayerIndex, nationIndex);
            if (sanction >= SanctionTier.Embargo)
                return "금수 조치 발효 중 (교역·협정 전면 중단)";
            if (sanction >= SanctionTier.Warning)
                return "제재 발효 중 (교역 시 추가 할증 요구)";
            if (Diplomacy.Allied(PlayerIndex, nationIndex))
                return "오랜 동맹의 신뢰 유지 (공동 방어)";
            if (Diplomacy.Pact(PlayerIndex, nationIndex))
                return "불가침 조약으로 국경 존중 중";
            var pair = Diplomacy.Pair(PlayerIndex, nationIndex);
            if (pair != null && pair.Has(TreatyFlags.Trade))
                return "교역 협정 유지 중 (거래 우대)";
            if (Diplomacy.Opinion(nationIndex, PlayerIndex) <= 25)
                return "불신 누적 (불리한 거래 조건)";
            return "중립적 관망";
        }

        internal double DirectorBuildingYieldMultiplier(NationState nation, Building building)
        {
            if (!HasDirector || nation != Player || building == null) return 1.0;
            double chem = director.Chemistry.GetCropYieldMultiplier(new GridCoord(building.Origin.X, building.Origin.Y), building.Def.Size);
            double civic = director.Civic.ProductivityFactor;
            double prog = director.Progression != null ? director.Progression.EconomyYieldMultiplier() : 1.0;
            return chem * civic * prog * (director.HarvestResearched ? HeritageYield : 1.0);
        }
    }
}
