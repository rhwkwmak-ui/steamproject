using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    public enum CombatSpawnerKind
    {
        CastleKeep = 0,
        ForwardBarracks = 1,
        RangedOutpost = 2
    }

    public sealed class CombatSpawnerBuilding
    {
        public readonly int Id;
        public readonly int FactionIndex;
        public readonly CombatSpawnerKind Kind;
        public string DisplayName { get; internal set; }
        public GridCoord Cell { get; internal set; }
        public CombatUnitRole SpawnRole { get; internal set; }
        public double IntervalSeconds { get; internal set; }
        public double CooldownRemaining { get; internal set; }
        public bool AutoSpawnEnabled { get; internal set; }
        public int WaveSize { get; internal set; }
        public int UpgradeLevel { get; internal set; }
        public GridCoord AttackZoneCell { get; internal set; }
        public int AttackZoneRadius { get; internal set; }
        public bool UseGlobalAttackZone { get; internal set; }
        public int TotalSpawned { get; internal set; }
        public double LastSpawnFlash { get; internal set; }

        internal CombatSpawnerBuilding(
            int id,
            int factionIndex,
            CombatSpawnerKind kind,
            string displayName,
            GridCoord cell,
            CombatUnitRole spawnRole,
            double intervalSeconds,
            GridCoord attackZone,
            int attackRadius)
        {
            Id = id;
            FactionIndex = factionIndex;
            Kind = kind;
            DisplayName = string.IsNullOrEmpty(displayName) ? "전투 병영" : displayName;
            Cell = cell;
            SpawnRole = spawnRole;
            IntervalSeconds = Math.Max(3.0, intervalSeconds);
            CooldownRemaining = IntervalSeconds * 0.65;
            AutoSpawnEnabled = true;
            WaveSize = 1;
            UpgradeLevel = 1;
            AttackZoneCell = attackZone;
            AttackZoneRadius = Math.Max(2, attackRadius);
            UseGlobalAttackZone = true;
            TotalSpawned = 0;
            LastSpawnFlash = 0.0;
        }

        public double Progress01
        {
            get
            {
                if (IntervalSeconds <= 0.001) return 1.0;
                double p = 1.0 - (CooldownRemaining / IntervalSeconds);
                if (p < 0.0) return 0.0;
                if (p > 1.0) return 1.0;
                return p;
            }
        }
    }

    [Serializable]
    public sealed class CombatSpawnerEntrySnapshot
    {
        public int Id;
        public int Faction;
        public int Kind;
        public string DisplayName;
        public GridCoord Cell;
        public int SpawnRole;
        public double IntervalSeconds;
        public double CooldownRemaining;
        public bool AutoSpawnEnabled;
        public int WaveSize;
        public int UpgradeLevel;
        public GridCoord AttackZoneCell;
        public int AttackZoneRadius;
        public bool UseGlobalAttackZone;
        public int TotalSpawned;
    }

    [Serializable]
    public sealed class CombatSpawnerSnapshot
    {
        public int NextSpawnerId;
        public bool GlobalAutoSpawnEnabled;
        public GridCoord GlobalAttackZoneCell;
        public int GlobalAttackZoneRadius;
        public CombatSpawnerEntrySnapshot[] Spawners;
    }

    // StarCraft Use-Map "Blood" style periodic combat building spawner & rally attack-zone system.
    // Units spawn automatically on a visible timer from combat buildings (Castle Keep + Forward Barracks/Outposts)
    // and attack-move directly into the player's chosen target zone.
    public sealed class CombatSpawnerSystem
    {
        public const int MaxAutoFriendlyUnits = 16;
        public const int MaxSpawnersPerFaction = 8;

        public const int BarracksWoodCost = 60;
        public const int BarracksStoneCost = 30;
        public const int BarracksGoldCost = 80;

        public const int OutpostWoodCost = 70;
        public const int OutpostStoneCost = 25;
        public const int OutpostGoldCost = 95;

        public const int UpgradeLv2GoldCost = 100;
        public const int UpgradeLv2WoodCost = 50;
        public const int UpgradeLv3GoldCost = 180;
        public const int UpgradeLv3IronCost = 30;

        private readonly DirectorRules rules;
        private readonly WorldChemistrySystem chemistry;
        private readonly List<CombatSpawnerBuilding> spawners = new List<CombatSpawnerBuilding>();
        private readonly ReadOnlyCollection<CombatSpawnerBuilding> spawnersView;
        private readonly List<int> spawnScratch = new List<int>(4);
        private int nextSpawnerId = 1;

        public bool GlobalAutoSpawnEnabled { get; set; }
        public GridCoord GlobalAttackZoneCell { get; private set; }
        public int GlobalAttackZoneRadius { get; private set; }
        public ReadOnlyCollection<CombatSpawnerBuilding> Spawners { get { return spawnersView; } }

        public CombatSpawnerSystem(DirectorRules rules, WorldChemistrySystem chemistry, GridCoord initialAttackZone)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (chemistry == null) throw new ArgumentNullException("chemistry");
            this.rules = rules;
            this.chemistry = chemistry;
            spawnersView = spawners.AsReadOnly();
            GlobalAutoSpawnEnabled = false; // Enabled in live gameplay by PrototypeBootstrap (keeps headless tests deterministic)
            GlobalAttackZoneCell = ClampCell(initialAttackZone);
            GlobalAttackZoneRadius = 3;
        }

        public CombatSpawnerBuilding Find(int id)
        {
            for (int i = 0; i < spawners.Count; i++)
                if (spawners[i].Id == id) return spawners[i];
            return null;
        }

        public CombatSpawnerBuilding AddSpawner(
            int factionIndex,
            CombatSpawnerKind kind,
            string displayName,
            GridCoord cell,
            CombatUnitRole role,
            GridCoord attackZone,
            double intervalSeconds = 12.0)
        {
            cell = ClampCell(cell);
            attackZone = ClampCell(attackZone);
            var s = new CombatSpawnerBuilding(nextSpawnerId++, factionIndex, kind, displayName, cell, role, intervalSeconds, attackZone, 3);
            spawners.Add(s);
            return s;
        }

        public bool TryBuildForwardSpawner(
            int factionIndex,
            CombatSpawnerKind kind,
            GridCoord cell,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick,
            out CombatSpawnerBuilding created,
            out string message)
        {
            created = null;
            if (ledger == null) throw new ArgumentNullException("ledger");
            if (kind == CombatSpawnerKind.CastleKeep)
            {
                message = "본성은 추가 건설할 수 없습니다.";
                return false;
            }
            if (!chemistry.InBounds(cell))
            {
                message = "지도 범위 안에 병영을 배치하세요.";
                return false;
            }

            int owned = 0;
            for (int i = 0; i < spawners.Count; i++)
            {
                if (spawners[i].FactionIndex == factionIndex) owned++;
                if (spawners[i].Cell.DistanceSquared(cell) <= 3)
                {
                    message = "다른 전투 건물과 너무 가깝습니다.";
                    return false;
                }
            }
            if (owned >= MaxSpawnersPerFaction)
            {
                message = "전투 병영은 최대 " + MaxSpawnersPerFaction + "채까지 배치할 수 있습니다.";
                return false;
            }

            bool ranged = kind == CombatSpawnerKind.RangedOutpost;
            var costs = ranged
                ? new LedgerCost[]
                {
                    new LedgerCost("wood", OutpostWoodCost),
                    new LedgerCost("stone", OutpostStoneCost),
                    new LedgerCost("gold", OutpostGoldCost)
                }
                : new LedgerCost[]
                {
                    new LedgerCost("wood", BarracksWoodCost),
                    new LedgerCost("stone", BarracksStoneCost),
                    new LedgerCost("gold", BarracksGoldCost)
                };

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = (ranged ? "궁병 막사" : "전선 병영") + " 건설 자원 부족 (" + missing + ")";
                return false;
            }

            string name = ranged ? ("궁병 막사 #" + nextSpawnerId) : ("전선 병영 #" + nextSpawnerId);
            double interval = ranged ? 11.0 : 10.0;
            CombatUnitRole role = ranged ? CombatUnitRole.Ranged : CombatUnitRole.Melee;
            created = AddSpawner(factionIndex, kind, name, cell, role, GlobalAttackZoneCell, interval);
            created.CooldownRemaining = interval * 0.35; // First wave comes fast so it feels rewarding!
            message = "[" + name + "] 완공! " + interval.ToString("0") + "초마다 자동 출격합니다.";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.SpawnerConstructed, created.Id, cell, factionIndex, message));
            return true;
        }

        public void SetGlobalAttackZone(GridCoord target, int radius, int factionIndex, TacticalCommandSystem tactical, List<DirectorEvent> events, long tick)
        {
            target = ClampCell(target);
            GlobalAttackZoneCell = target;
            GlobalAttackZoneRadius = Math.Max(2, Math.Min(6, radius));
            for (int i = 0; i < spawners.Count; i++)
            {
                if (spawners[i].FactionIndex == factionIndex && spawners[i].UseGlobalAttackZone)
                {
                    spawners[i].AttackZoneCell = target;
                    spawners[i].AttackZoneRadius = GlobalAttackZoneRadius;
                }
            }

            // Rally existing friendly idle/attacking troops? Keep player direct-ordered units untouched!
            if (tactical != null)
            {
                var autoIds = new List<int>();
                IList<CombatUnit> units = tactical.Units;
                for (int i = 0; i < units.Count; i++)
                {
                    CombatUnit u = units[i];
                    if (u.FactionIndex == factionIndex && !u.DirectOrder && u.Order != TacticalOrderKind.RestAndSupply)
                        autoIds.Add(u.Id);
                }
                if (autoIds.Count > 0)
                    tactical.IssueCaptureZone(factionIndex, autoIds, target, GlobalAttackZoneRadius, null, tick, true);
            }

            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.CombatZoneUpdated, 0, target, GlobalAttackZoneRadius, "전투 집결·공격 구역 지정 (" + target.X + ", " + target.Y + ")"));
        }

        public bool SetSpawnerAttackZone(int spawnerId, GridCoord target, int radius, List<DirectorEvent> events, long tick)
        {
            CombatSpawnerBuilding s = Find(spawnerId);
            if (s == null) return false;
            target = ClampCell(target);
            s.UseGlobalAttackZone = false;
            s.AttackZoneCell = target;
            s.AttackZoneRadius = Math.Max(2, Math.Min(6, radius));
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.CombatZoneUpdated, s.Id, target, s.AttackZoneRadius, s.DisplayName + " 공격 구역 지정 (" + target.X + ", " + target.Y + ")"));
            return true;
        }

        public bool SetSpawnRole(int spawnerId, CombatUnitRole role, bool eliteUnlocked, out string message)
        {
            CombatSpawnerBuilding s = Find(spawnerId);
            if (s == null) { message = "병영을 찾을 수 없습니다."; return false; }
            if (role == CombatUnitRole.Elite && !eliteUnlocked)
            {
                message = "정예 병종은 기술 도감 [F3]에서 연구 후 자동 생산할 수 있습니다.";
                return false;
            }
            s.SpawnRole = role;
            string roleName = role == CombatUnitRole.Elite ? "종족 정예" : (role == CombatUnitRole.Ranged ? "원거리 화력" : "근거리 전열");
            message = s.DisplayName + " 생산 병종 → [" + roleName + "]";
            return true;
        }

        public bool ToggleSpawnerAuto(int spawnerId, out bool enabled)
        {
            CombatSpawnerBuilding s = Find(spawnerId);
            if (s == null) { enabled = false; return false; }
            s.AutoSpawnEnabled = !s.AutoSpawnEnabled;
            enabled = s.AutoSpawnEnabled;
            return true;
        }

        public bool TryUpgradeSpawner(int spawnerId, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            CombatSpawnerBuilding s = Find(spawnerId);
            if (s == null) { message = "병영을 찾을 수 없습니다."; return false; }
            if (s.UpgradeLevel >= 3) { message = s.DisplayName + "은(는) 이미 최고 단계(Lv.3)입니다."; return false; }

            LedgerCost[] costs = s.UpgradeLevel == 1
                ? new LedgerCost[] { new LedgerCost("gold", UpgradeLv2GoldCost), new LedgerCost("wood", UpgradeLv2WoodCost) }
                : new LedgerCost[] { new LedgerCost("gold", UpgradeLv3GoldCost), new LedgerCost("iron", UpgradeLv3IronCost) };

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = s.DisplayName + " 증축 자원 부족 (" + missing + ")";
                return false;
            }

            s.UpgradeLevel++;
            if (s.UpgradeLevel == 2)
            {
                s.IntervalSeconds = Math.Max(5.0, s.IntervalSeconds * 0.78);
                s.CooldownRemaining = Math.Min(s.CooldownRemaining, s.IntervalSeconds);
                message = s.DisplayName + " Lv.2 증축! 생성 주기 단축 (" + s.IntervalSeconds.ToString("0.0") + "초)";
            }
            else
            {
                s.IntervalSeconds = Math.Max(3.0, s.IntervalSeconds * .65);
                s.CooldownRemaining = Math.Min(s.CooldownRemaining, s.IntervalSeconds);
                message = s.DisplayName + " Lv.3 · 출격 간격 추가 단축";
            }
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitUpgraded, s.Id, s.Cell, s.UpgradeLevel, message));
            return true;
        }

        internal int TrainedTier = 1;
        internal double CadenceMultiplier = 1.0;

        public void Update(
            double dt,
            int playerFaction,
            string raceId,
            bool eliteUnlocked,
            TacticalCommandSystem tactical,
            List<DirectorEvent> events,
            long tick)
        {
            if (tactical == null || !DirectorValidation.IsFinitePositive(dt)) return;
            double speedFactor = CadenceMultiplier > 0.1 ? (1.0 / CadenceMultiplier) : 1.0;
            for (int i = 0; i < spawners.Count; i++)
            {
                CombatSpawnerBuilding s = spawners[i];
                if (s.LastSpawnFlash > 0.0) s.LastSpawnFlash = Math.Max(0.0, s.LastSpawnFlash - dt);
                if (!GlobalAutoSpawnEnabled || !s.AutoSpawnEnabled) continue;

                s.CooldownRemaining -= (s.FactionIndex == playerFaction ? dt * speedFactor : dt);
                if (s.CooldownRemaining > 0.0) continue;

                int activeFriendly = CountFactionUnits(tactical, s.FactionIndex);
                if (activeFriendly >= MaxAutoFriendlyUnits)
                {
                    // Cap reached: hold at nearly ready so the next wave fires smoothly as soon as a slot opens.
                    s.CooldownRemaining = 0.5;
                    continue;
                }

                CombatUnitRole effectiveRole = s.SpawnRole;
                if (effectiveRole == CombatUnitRole.Elite && !eliteUnlocked) effectiveRole = CombatUnitRole.Melee;

                CombatUnitDef def = effectiveRole == CombatUnitRole.Elite
                    ? rules.FindCombatUnit(raceId + "_elite")
                    : rules.FindCombatUnitByRole(raceId, effectiveRole);
                if (def == null) def = rules.FindCombatUnitByRole(raceId, CombatUnitRole.Melee);
                if (def == null) { s.CooldownRemaining = s.IntervalSeconds; continue; }

                int spawnCount = Math.Min(s.WaveSize, MaxAutoFriendlyUnits - activeFriendly);
                spawnScratch.Clear();
                for (int w = 0; w < spawnCount; w++)
                {
                    int ox = (w % 2 == 0) ? 1 : -1;
                    int oy = 2 + (w / 2);
                    GridCoord spot = ClampCell(new GridCoord(s.Cell.X + ox, s.Cell.Y + oy));
                    CombatUnit unit = tactical.SpawnCombatUnit(s.FactionIndex, def.Id, spot, s.Cell);
                    if (s.FactionIndex == playerFaction)
                    {
                        unit.Tier = Math.Min(TrainedTier,def.MaxTier);
                        unit.Hp = unit.EffectiveMaxHp;
                        unit.FieldRation = unit.EffectiveMaxRation;
                    }
                    spawnScratch.Add(unit.Id);
                    s.TotalSpawned++;
                }

                GridCoord target = s.UseGlobalAttackZone ? GlobalAttackZoneCell : s.AttackZoneCell;
                int radius = s.UseGlobalAttackZone ? GlobalAttackZoneRadius : s.AttackZoneRadius;
                tactical.IssueCaptureZone(s.FactionIndex, spawnScratch, target, radius, null, tick, true);

                s.CooldownRemaining = s.IntervalSeconds;
                s.LastSpawnFlash = 1.0;

                if (events != null && s.FactionIndex == playerFaction)
                {
                    events.Add(new DirectorEvent(
                        tick,
                        DirectorEventKind.CombatWaveSpawned,
                        s.Id,
                        target,
                        spawnCount,
                        s.DisplayName + " 출격: " + def.DisplayName + " " + spawnCount + "기 → (" + target.X + "," + target.Y + ") 공격"));
                }
            }
        }

        private static int CountFactionUnits(TacticalCommandSystem tactical, int factionIndex)
        {
            int count = 0;
            IList<CombatUnit> units = tactical.Units;
            for (int i = 0; i < units.Count; i++)
                if (units[i].FactionIndex == factionIndex) count++;
            return count;
        }

        private GridCoord ClampCell(GridCoord c)
        {
            int x = Math.Max(0, Math.Min(chemistry.Width - 1, c.X));
            int y = Math.Max(0, Math.Min(chemistry.Height - 1, c.Y));
            return new GridCoord(x, y);
        }

        public CombatSpawnerSnapshot Capture()
        {
            var entries = new CombatSpawnerEntrySnapshot[spawners.Count];
            for (int i = 0; i < spawners.Count; i++)
            {
                CombatSpawnerBuilding s = spawners[i];
                entries[i] = new CombatSpawnerEntrySnapshot
                {
                    Id = s.Id,
                    Faction = s.FactionIndex,
                    Kind = (int)s.Kind,
                    DisplayName = s.DisplayName,
                    Cell = s.Cell,
                    SpawnRole = (int)s.SpawnRole,
                    IntervalSeconds = s.IntervalSeconds,
                    CooldownRemaining = s.CooldownRemaining,
                    AutoSpawnEnabled = s.AutoSpawnEnabled,
                    WaveSize = s.WaveSize,
                    UpgradeLevel = s.UpgradeLevel,
                    AttackZoneCell = s.AttackZoneCell,
                    AttackZoneRadius = s.AttackZoneRadius,
                    UseGlobalAttackZone = s.UseGlobalAttackZone,
                    TotalSpawned = s.TotalSpawned
                };
            }
            return new CombatSpawnerSnapshot
            {
                NextSpawnerId = nextSpawnerId,
                GlobalAutoSpawnEnabled = GlobalAutoSpawnEnabled,
                GlobalAttackZoneCell = GlobalAttackZoneCell,
                GlobalAttackZoneRadius = GlobalAttackZoneRadius,
                Spawners = entries
            };
        }

        public void Restore(CombatSpawnerSnapshot save)
        {
            if (save == null) return;
            spawners.Clear();
            nextSpawnerId = Math.Max(1, save.NextSpawnerId);
            GlobalAutoSpawnEnabled = save.GlobalAutoSpawnEnabled;
            GlobalAttackZoneCell = ClampCell(save.GlobalAttackZoneCell);
            GlobalAttackZoneRadius = Math.Max(2, Math.Min(6, save.GlobalAttackZoneRadius));
            if (save.Spawners == null) return;
            for (int i = 0; i < save.Spawners.Length; i++)
            {
                CombatSpawnerEntrySnapshot e = save.Spawners[i];
                if (e == null) continue;
                var s = new CombatSpawnerBuilding(
                    e.Id,
                    e.Faction,
                    (CombatSpawnerKind)Math.Max(0, Math.Min(2, e.Kind)),
                    e.DisplayName,
                    ClampCell(e.Cell),
                    (CombatUnitRole)Math.Max(0, Math.Min(2, e.SpawnRole)),
                    e.IntervalSeconds,
                    ClampCell(e.AttackZoneCell),
                    e.AttackZoneRadius);
                s.CooldownRemaining = Math.Max(0.0, e.CooldownRemaining);
                s.AutoSpawnEnabled = e.AutoSpawnEnabled;
                s.WaveSize = 1;
                s.UpgradeLevel = Math.Max(1, Math.Min(3, e.UpgradeLevel));
                s.UseGlobalAttackZone = e.UseGlobalAttackZone;
                s.TotalSpawned = Math.Max(0, e.TotalSpawned);
                spawners.Add(s);
                if (e.Id >= nextSpawnerId) nextSpawnerId = e.Id + 1;
            }
        }
    }
}
