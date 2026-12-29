using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;

namespace LivingNation.ZeldaDirector
{
    [Serializable]
    public sealed class WarFrontSnapshot
    {
        public bool Active;
        public int WarId;
        public int EnemyNationIndex;
        public GridCoord FrontCell;
        public int EnemyCasualties;
        public int PlayerCasualties;
        public int TotalSupplyGoldPaid;
        public double SupplyTimer;
        public int[] TrackedEnemyUnitIds;
        public int[] CountedDeadUnitIds;
    }

    // Stage 4: Connects DiplomacyState wars to the tactical battlefield for ONE active front at a time.
    // - War declared -> creates a single front, spawns enemy expedition units for that exact enemy nation.
    // - Neutral & Allied nations are NEVER targeted or spawned as enemies.
    // - Tracks casualties without double-counting and deducts periodic front supply gold while active.
    // - Truce / Peace -> removes war-front enemies and recalls player squads back to the castle.
    public sealed class NationWarFrontSystem
    {
        public const double SupplyIntervalSeconds = 15.0;
        public const int SupplyGoldCostPerInterval = 4;
        public const int InitialFrontEnemyCount = 2;
        private static readonly LedgerCost[] SupplyCost = { new LedgerCost("gold", SupplyGoldCostPerInterval) };

        public bool Active { get; private set; }
        public int WarId { get; private set; }
        public int EnemyNationIndex { get; private set; }
        public GridCoord FrontCell { get; private set; }
        public int EnemyCasualties { get; private set; }
        public int PlayerCasualties { get; private set; }
        public int TotalSupplyGoldPaid { get; private set; }
        public double SupplyTimer { get; private set; }

        private readonly List<int> trackedEnemyIds = new List<int>(8);
        private readonly HashSet<int> countedDeadIds = new HashSet<int>();
        private readonly List<int> recallScratch = new List<int>(16);

        public NationWarFrontSystem()
        {
            EnemyNationIndex = -1;
            WarId = 0;
        }

        public bool IsTrackedEnemy(int unitId)
        {
            return trackedEnemyIds.Contains(unitId);
        }

        // Strict safety guard: never allows attacking allies, neutrals, or self when checking diplomacy pairs.
        public static bool CanNationAttack(DiplomacyState diplomacy, int a, int b)
        {
            if (a == b || diplomacy == null) return false;
            if (a < 0 || b < 0 || a >= diplomacy.Count || b >= diplomacy.Count) return false;
            if (diplomacy.Allied(a, b)) return false;
            return diplomacy.WarBetween(a, b) != null;
        }

        public void Update(
            double dt,
            int playerIndex,
            GridCoord castleCell,
            DiplomacyState diplomacy,
            IList<string> nationRaceIds,
            TacticalCommandSystem tactical,
            IResourceLedger playerLedger,
            List<DirectorEvent> events,
            long tick)
        {
            if (diplomacy == null || tactical == null || !DirectorValidation.IsFinitePositive(dt)) return;

            // 1) Find one active diplomatic war involving the player (never allied/neutral!)
            int warEnemy = -1;
            int foundWarId = 0;
            for (int n = 0; n < diplomacy.Count; n++)
            {
                if (!CanNationAttack(diplomacy, playerIndex, n)) continue;
                War w = diplomacy.WarBetween(playerIndex, n);
                if (w == null) continue;
                warEnemy = n;
                foundWarId = w.Id;
                break;
            }

            // 2) Peace / Truce reached -> close front, remove enemy front units, recall player troops!
            if (Active && (warEnemy < 0 || foundWarId != WarId))
            {
                CloseFrontAndRecall(playerIndex, castleCell, tactical, events, tick);
                if (warEnemy < 0) return;
            }

            if (warEnemy < 0) return;

            // 3) New war started -> open a single front and spawn expeditionary squad for that enemy nation!
            if (!Active)
            {
                OpenFront(foundWarId, warEnemy, castleCell, nationRaceIds, tactical, events, tick);
            }

            // 4) Track enemy casualties ONCE (no double-counting!)
            for (int i = trackedEnemyIds.Count - 1; i >= 0; i--)
            {
                int uid = trackedEnemyIds[i];
                CombatUnit u = tactical.FindUnit(uid);
                if (u == null || u.Hp <= 0)
                {
                    if (countedDeadIds.Add(uid)) EnemyCasualties++;
                    trackedEnemyIds.RemoveAt(i);
                }
            }

            // 5) Deduct periodic front supply gold while the war front is active
            SupplyTimer += dt;
            if (SupplyTimer >= SupplyIntervalSeconds)
            {
                SupplyTimer -= SupplyIntervalSeconds;
                if (playerLedger != null)
                {
                    string missing;
                    if (playerLedger.TrySpend(SupplyCost, out missing))
                        TotalSupplyGoldPaid += SupplyGoldCostPerInterval;
                }
            }
        }

        private void OpenFront(
            int warId,
            int enemyNation,
            GridCoord castleCell,
            IList<string> nationRaceIds,
            TacticalCommandSystem tactical,
            List<DirectorEvent> events,
            long tick)
        {
            Active = true;
            WarId = warId;
            EnemyNationIndex = enemyNation;
            SupplyTimer = 0.0;
            trackedEnemyIds.Clear();

            // Place the front on a passable, connected border spot offset from the player castle
            int fx = Math.Max(1, Math.Min(Math.Max(1, tactical.MapWidth - 2), castleCell.X + ((enemyNation % 2 == 0) ? 7 : -7)));
            int fy = Math.Max(1, Math.Min(Math.Max(1, tactical.MapHeight - 2), castleCell.Y + ((enemyNation % 3 == 0) ? 5 : -5)));
            FrontCell = tactical.FindNearestPassableCell(new GridCoord(fx, fy), castleCell);

            string enemyRace = (nationRaceIds != null && enemyNation >= 0 && enemyNation < nationRaceIds.Count)
                ? nationRaceIds[enemyNation]
                : "human";
            string defId = enemyRace == "elf" ? "elf_warden"
                : enemyRace == "druid" ? "druid_guardian"
                : enemyRace == "zerg" ? "zerg_ravager"
                : "human_footman";

            for (int i = 0; i < InitialFrontEnemyCount; i++)
            {
                GridCoord preferred = new GridCoord(
                    Math.Max(1, Math.Min(Math.Max(1, tactical.MapWidth - 2), FrontCell.X + i)),
                    Math.Max(1, Math.Min(Math.Max(1, tactical.MapHeight - 2), FrontCell.Y)));
                GridCoord spawn = tactical.FindNearestPassableCell(preferred, FrontCell);
                CombatUnit enemy = tactical.SpawnCombatUnit(enemyNation, defId, spawn, spawn);
                enemy.Policy = RetreatPolicy.HoldToLast;
                tactical.IssueDefendPost(enemyNation, new[] { enemy.Id }, FrontCell, 3, null, tick);
                trackedEnemyIds.Add(enemy.Id);
            }

            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.WarFrontOpened,
                    enemyNation,
                    FrontCell,
                    warId,
                    "전선 개설: 적국 #" + (enemyNation + 1) + " 병력이 국경(" + fx + "," + fy + ")에 배치되었습니다!"));
            }
        }

        private void CloseFrontAndRecall(
            int playerIndex,
            GridCoord castleCell,
            TacticalCommandSystem tactical,
            List<DirectorEvent> events,
            long tick)
        {
            int endedEnemy = EnemyNationIndex;

            // Remove surviving war-front enemy units cleanly (no lingering attackers after truce!)
            for (int i = 0; i < trackedEnemyIds.Count; i++)
            {
                tactical.RemoveUnit(trackedEnemyIds[i]);
            }
            trackedEnemyIds.Clear();

            // Recall player squads positioned near the former front back to the castle
            recallScratch.Clear();
            IList<CombatUnit> all = tactical.Units;
            for (int i = 0; i < all.Count; i++)
            {
                CombatUnit u = all[i];
                if (u.FactionIndex != playerIndex || u.Hp <= 0 || u.DirectOrder) continue;
                if (u.OrderCell.DistanceSquared(FrontCell) <= 36)
                    recallScratch.Add(u.Id);
            }
            if (recallScratch.Count > 0)
                tactical.IssueRestAndSupply(playerIndex, recallScratch, castleCell, null, tick);

            Active = false;
            WarId = 0;
            EnemyNationIndex = -1;
            SupplyTimer = 0.0;

            if (events != null)
            {
                events.Add(new DirectorEvent(
                    tick,
                    DirectorEventKind.WarFrontClosed,
                    endedEnemy,
                    castleCell,
                    0,
                    "휴전 발효: 전선이 종료되고 병력이 본성으로 귀환합니다."));
            }
        }

        public void RecordPlayerCasualtyOnce(int unitId)
        {
            if (Active && countedDeadIds.Add(unitId)) PlayerCasualties++;
        }

        public WarFrontSnapshot Capture()
        {
            return new WarFrontSnapshot
            {
                Active = Active,
                WarId = WarId,
                EnemyNationIndex = EnemyNationIndex,
                FrontCell = FrontCell,
                EnemyCasualties = EnemyCasualties,
                PlayerCasualties = PlayerCasualties,
                TotalSupplyGoldPaid = TotalSupplyGoldPaid,
                SupplyTimer = SupplyTimer,
                TrackedEnemyUnitIds = trackedEnemyIds.ToArray(),
                CountedDeadUnitIds = CopySet(countedDeadIds)
            };
        }

        private static int[] CopySet(HashSet<int> set)
        {
            var arr = new int[set.Count];
            int idx = 0;
            foreach (int v in set) arr[idx++] = v;
            return arr;
        }

        public void Restore(WarFrontSnapshot save)
        {
            if (save == null) return;
            Active = save.Active;
            WarId = save.WarId;
            EnemyNationIndex = save.EnemyNationIndex;
            FrontCell = save.FrontCell;
            EnemyCasualties = Math.Max(0, save.EnemyCasualties);
            PlayerCasualties = Math.Max(0, save.PlayerCasualties);
            TotalSupplyGoldPaid = Math.Max(0, save.TotalSupplyGoldPaid);
            SupplyTimer = Math.Max(0.0, save.SupplyTimer);
            trackedEnemyIds.Clear();
            if (save.TrackedEnemyUnitIds != null)
                trackedEnemyIds.AddRange(save.TrackedEnemyUnitIds);
            countedDeadIds.Clear();
            if (save.CountedDeadUnitIds != null)
                for (int i = 0; i < save.CountedDeadUnitIds.Length; i++)
                    countedDeadIds.Add(save.CountedDeadUnitIds[i]);
        }
    }
}
