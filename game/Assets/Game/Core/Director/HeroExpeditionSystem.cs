using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    public sealed class FieldLandmarkState
    {
        public readonly int Id;
        public readonly LandmarkDef Def;
        public readonly GridCoord Cell;
        public bool Discovered { get; internal set; }
        public bool Cleared { get; internal set; }
        public int BossHp { get; internal set; }
        public bool WeaknessExposed { get; internal set; }
        public double WeaknessSeconds { get; internal set; }

        internal FieldLandmarkState(int id, LandmarkDef def, GridCoord cell)
        {
            Id = id;
            Def = def;
            Cell = cell;
            BossHp = def.GuardianMaxHp;
        }
    }

    [Serializable]
    public sealed class LandmarkSnapshot
    {
        public int Id;
        public string DefId;
        public GridCoord Cell;
        public bool Discovered;
        public bool Cleared;
        public int BossHp;
        public bool WeaknessExposed;
        public double WeaknessSeconds;
    }

    [Serializable]
    public sealed class HeroExpeditionSnapshot
    {
        public int Level;
        public int Xp;
        public int Hp;
        public int BaseMaxHp;
        public double Stamina;
        public double MaxStamina;
        public double Mana;
        public double MaxMana;
        public double X;
        public double Y;
        public GridCoord CastleCell;
        public bool IsRecovering;
        public double RecoverySeconds;
        public double CombatPulseTimer;
        public string EquippedRelicId;
        public string[] OwnedRelics;
        public double[] SkillCooldowns;
        public int ActiveBossLandmarkId;
        public LandmarkSnapshot[] Landmarks;
    }

    public sealed class HeroExpeditionSystem
    {
        private readonly DirectorRules rules;
        private readonly WorldChemistrySystem chemistry;
        private readonly TacticalCommandSystem tactical;
        private readonly List<FieldLandmarkState> landmarks = new List<FieldLandmarkState>();
        private readonly List<string> ownedRelics = new List<string>();
        private readonly double[] skillCooldowns = new double[4];

        public readonly ReadOnlyCollection<FieldLandmarkState> Landmarks;
        public readonly ReadOnlyCollection<string> OwnedRelics;

        public int Level { get; private set; }
        public int Xp { get; private set; }
        public int Hp { get; private set; }
        public int BaseMaxHp { get; private set; }
        public double Stamina { get; private set; }
        public double MaxStamina { get; private set; }
        public double Mana { get; private set; }
        public double MaxMana { get; private set; }
        public double X { get; private set; }
        public double Y { get; private set; }
        public GridCoord CastleCell { get; private set; }
        public bool IsRecovering { get; private set; }
        public double RecoverySeconds { get; private set; }
        public string EquippedRelicId { get; private set; }
        public int ActiveBossLandmarkId { get; private set; }

        private double combatPulseTimer;

        public HeroExpeditionSystem(DirectorRules rules, WorldChemistrySystem chemistry, TacticalCommandSystem tactical, GridCoord castleCell)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (chemistry == null) throw new ArgumentNullException("chemistry");
            if (tactical == null) throw new ArgumentNullException("tactical");
            if (!chemistry.InBounds(castleCell)) throw new ArgumentException("Castle cell out of bounds.");

            this.rules = rules;
            this.chemistry = chemistry;
            this.tactical = tactical;
            CastleCell = castleCell;
            Landmarks = landmarks.AsReadOnly();
            OwnedRelics = ownedRelics.AsReadOnly();

            Level = 1;
            Xp = 0;
            BaseMaxHp = 180;
            Hp = BaseMaxHp;
            MaxStamina = 100.0;
            Stamina = 100.0;
            MaxMana = 100.0;
            Mana = 100.0;
            X = castleCell.X + 0.5;
            Y = castleCell.Y + 0.5;
        }

        public GridCoord Cell
        {
            get { return new GridCoord((int)Math.Floor(X), (int)Math.Floor(Y)); }
        }

        public HeroRelicDef EquippedRelic
        {
            get { return rules.FindRelic(EquippedRelicId); }
        }

        public int EffectiveMaxHp
        {
            get { return BaseMaxHp + (Level - 1) * 25; }
        }

        public int EffectiveAttack
        {
            get
            {
                HeroRelicDef relic = EquippedRelic;
                return 22 + (Level - 1) * 5 + (relic != null ? relic.BonusAttack : 0);
            }
        }

        public int EffectiveDefense
        {
            get
            {
                HeroRelicDef relic = EquippedRelic;
                return 6 + (Level - 1) * 2 + (relic != null ? relic.BonusDefense : 0);
            }
        }

        public void SetPosition(double x, double y)
        {
            if (!DirectorValidation.IsFinite(x) || !DirectorValidation.IsFinite(y)) return;
            X = Math.Max(0.1, Math.Min(chemistry.Width - 0.1, x));
            Y = Math.Max(0.1, Math.Min(chemistry.Height - 0.1, y));
        }

        public FieldLandmarkState AddLandmark(string defId, GridCoord cell)
        {
            LandmarkDef def = rules.FindLandmark(defId);
            if (def == null) throw new ArgumentException("Unknown LandmarkDef: " + defId);
            if (!chemistry.InBounds(cell)) throw new ArgumentException("Landmark out of bounds.");
            var state = new FieldLandmarkState(landmarks.Count + 1, def, cell);
            landmarks.Add(state);
            return state;
        }

        public FieldLandmarkState FindLandmark(int id)
        {
            for (int i = 0; i < landmarks.Count; i++)
                if (landmarks[i].Id == id) return landmarks[i];
            return null;
        }

        public FieldLandmarkState FindNearestInteractableLandmark(int maxRadiusCells)
        {
            int maxDistSq = maxRadiusCells * maxRadiusCells;
            FieldLandmarkState best = null;
            int bestDist = int.MaxValue;
            GridCoord here = Cell;
            for (int i = 0; i < landmarks.Count; i++)
            {
                FieldLandmarkState lm = landmarks[i];
                if (lm.Cleared) continue;
                int d = here.DistanceSquared(lm.Cell);
                if (d <= maxDistSq && d < bestDist)
                {
                    bestDist = d;
                    best = lm;
                }
            }
            return best;
        }

        public bool EquipRelic(string relicId)
        {
            if (string.IsNullOrEmpty(relicId)) { EquippedRelicId = null; return true; }
            if (!ownedRelics.Contains(relicId) || rules.FindRelic(relicId) == null) return false;
            EquippedRelicId = relicId;
            return true;
        }

        public double SkillCooldownRemaining(HeroSkillKind skill)
        {
            return skillCooldowns[(int)skill];
        }

        public bool CastSkill(HeroSkillKind skill, int playerFactionIndex, GridCoord targetCell, List<DirectorEvent> events, long tick, out string message)
        {
            if (IsRecovering)
            {
                message = "주인공이 성에서 부상 회복 중입니다.";
                return false;
            }
            if (!chemistry.InBounds(targetCell))
            {
                message = "유효한 대상 위치를 지정하세요.";
                return false;
            }
            int idx = (int)skill;
            if (skillCooldowns[idx] > 0.0)
            {
                message = "재사용 대기 중입니다 (" + Math.Ceiling(skillCooldowns[idx]) + "초).";
                return false;
            }

            double manaCost = skill == HeroSkillKind.RallyBanner ? 20.0
                : skill == HeroSkillKind.TempestSlash ? 15.0
                : skill == HeroSkillKind.RainPrayer ? 30.0 : 35.0;
            double staminaCost = skill == HeroSkillKind.TempestSlash ? 25.0 : 10.0;

            if (Mana < manaCost || Stamina < staminaCost)
            {
                message = "마나 또는 스태미나가 부족합니다.";
                return false;
            }

            Mana -= manaCost;
            Stamina -= staminaCost;

            switch (skill)
            {
                case HeroSkillKind.RallyBanner:
                    skillCooldowns[idx] = 8.0;
                    chemistry.ApplyStimulus(Cell, 3, ElementStimulus.SanctuaryLight, events, tick);
                    int auraBonus = 18 + (EquippedRelic != null ? EquippedRelic.AuraMoraleBonus : 0);
                    tactical.BoostFriendlyMoraleNear(playerFactionIndex, Cell, 4, auraBonus, 15);
                    message = "왕의 깃발 발동 · 성소 광휘 점등 및 아군 사기·체력 회복";
                    break;

                case HeroSkillKind.TempestSlash:
                    skillCooldowns[idx] = 5.0;
                    chemistry.ApplyStimulus(targetCell, 2, ElementStimulus.Wind, events, tick);
                    tactical.DamageHostilesNear(playerFactionIndex, targetCell, 2, EffectiveAttack + 10, events, tick);
                    ExposeBossWeaknessAt(targetCell, 2, ElementStimulus.Wind);
                    message = "돌풍 베기 발동 · 전방 충격파 및 기류 제어";
                    break;

                case HeroSkillKind.RainPrayer:
                    skillCooldowns[idx] = 12.0;
                    chemistry.ApplyStimulus(targetCell, 3, ElementStimulus.Water, events, tick);
                    ExposeBossWeaknessAt(targetCell, 3, ElementStimulus.Water);
                    message = "청우의 기도 발동 · 화재 진화·농지 축복·수분 부여";
                    break;

                default:
                    skillCooldowns[idx] = 10.0;
                    bool targetWet = (chemistry.FlagsAt(targetCell) & CellElementFlags.Wet) != 0 ||
                                     chemistry.CurrentWeather == WeatherKind.Rain;
                    chemistry.ApplyStimulus(targetCell, 1, ElementStimulus.Lightning, events, tick);
                    int thunderDmg = targetWet ? (EffectiveAttack * 2 + 20) : (EffectiveAttack + 12);
                    tactical.DamageHostilesNear(playerFactionIndex, targetCell, targetWet ? 3 : 1, thunderDmg, events, tick);
                    ExposeBossWeaknessAt(targetCell, 2, ElementStimulus.Lightning);
                    if (ActiveBossLandmarkId != 0)
                    {
                        FieldLandmarkState boss = FindLandmark(ActiveBossLandmarkId);
                        if (boss != null && !boss.Cleared && boss.Cell.DistanceSquared(targetCell) <= 9)
                        {
                            int bonus = boss.WeaknessExposed ? (thunderDmg * 3 / 2) : thunderDmg;
                            boss.BossHp = Math.Max(0, boss.BossHp - bonus);
                        }
                    }
                    message = targetWet
                        ? "뇌광 각인 발동 · 습윤 연쇄 뇌격 대폭발!"
                        : "뇌광 각인 발동 · 낙뢰 타격";
                    break;
            }

            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.HeroSkillCast, (int)skill, targetCell, EffectiveAttack, message));
            return true;
        }

        private void ExposeBossWeaknessAt(GridCoord center, int radius, ElementStimulus stimulus)
        {
            int rSq = radius * radius;
            for (int i = 0; i < landmarks.Count; i++)
            {
                FieldLandmarkState lm = landmarks[i];
                if (lm.Cleared || lm.Def.Kind != LandmarkKind.BossLair) continue;
                if (lm.Cell.DistanceSquared(center) > rSq) continue;
                if (lm.Def.Weakness == stimulus)
                {
                    lm.WeaknessExposed = true;
                    lm.WeaknessSeconds = 12.0;
                }
            }
        }

        public bool InteractLandmark(int landmarkId, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            if (IsRecovering) { message = "부상 회복 중에는 탐험할 수 없습니다."; return false; }

            FieldLandmarkState lm = FindLandmark(landmarkId);
            if (lm == null) { message = "대상 랜드마크가 없습니다."; return false; }
            if (lm.Cleared) { message = "이미 탐사를 완료한 장소입니다."; return false; }
            if (Cell.DistanceSquared(lm.Cell) > 16)
            {
                message = lm.Def.DisplayName + " 근처(4칸 이내)로 주인공을 먼저 이동시키세요.";
                return false;
            }

            lm.Discovered = true;

            if (lm.Def.Kind == LandmarkKind.AncientRuin)
            {
                if (Stamina < 25.0) { message = "유적 발굴에 필요한 스태미나(25)가 부족합니다."; return false; }
                Stamina -= 25.0;
                lm.Cleared = true;
                int goldAdded = ledger.Deposit("gold", lm.Def.GoldReward);
                int ironAdded = ledger.Deposit("iron", lm.Def.IronReward);
                GainXp(60, events, tick);
                GrantRelicIfAny(lm.Def.RelicRewardId);
                message = lm.Def.DisplayName + " 발굴 성공 · 금화 +" + goldAdded + ", 철 +" + ironAdded;
                if (events != null)
                    events.Add(new DirectorEvent(tick, DirectorEventKind.LandmarkCleared, lm.Id, lm.Cell, goldAdded + ironAdded, message));
                return true;
            }

            if (lm.Def.Kind == LandmarkKind.SpiritShrine)
            {
                if (Stamina < 20.0) { message = "성소 시련에 필요한 스태미나(20)가 부족합니다."; return false; }
                Stamina -= 20.0;
                lm.Cleared = true;
                MaxStamina += 20.0;
                MaxMana += 20.0;
                Stamina = MaxStamina;
                Mana = MaxMana;
                Hp = EffectiveMaxHp;
                if (lm.Def.GoldReward > 0) ledger.Deposit("gold", lm.Def.GoldReward);
                GrantRelicIfAny(lm.Def.RelicRewardId);
                if (EquippedRelicId == null && lm.Def.RelicRewardId != null)
                    EquippedRelicId = lm.Def.RelicRewardId;
                GainXp(80, events, tick);
                chemistry.ApplyStimulus(lm.Cell, 3, ElementStimulus.SanctuaryLight, events, tick);
                message = lm.Def.DisplayName + " 축복 획득 · 최대 스태미나·마나 영구 상승!";
                if (events != null)
                    events.Add(new DirectorEvent(tick, DirectorEventKind.LandmarkCleared, lm.Id, lm.Cell, (int)MaxMana, message));
                return true;
            }

            ActiveBossLandmarkId = lm.Id;
            message = lm.Def.DisplayName + " 토벌 개시! (청우의 기도로 수분 약점을 공략하세요!)";
            return true;
        }

        public void RetreatFromBoss(List<DirectorEvent> events, long tick)
        {
            if (ActiveBossLandmarkId == 0) return;
            ActiveBossLandmarkId = 0;
            X = CastleCell.X + 0.5;
            Y = CastleCell.Y + 0.5;
            if (events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.HeroRetreated, 0, CastleCell, Hp,
                    "주인공이 보스전에서 전술적 후퇴하여 본성으로 귀환했습니다."));
            }
        }

        public void Update(double dt, int playerFactionIndex, IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            if (dt <= 0.0) return;

            for (int i = 0; i < skillCooldowns.Length; i++)
                if (skillCooldowns[i] > 0.0) skillCooldowns[i] = Math.Max(0.0, skillCooldowns[i] - dt);

            for (int i = 0; i < landmarks.Count; i++)
            {
                FieldLandmarkState lm = landmarks[i];
                if (!lm.Discovered && Cell.DistanceSquared(lm.Cell) <= 25)
                {
                    lm.Discovered = true;
                    if (events != null)
                    {
                        events.Add(new DirectorEvent(tick, DirectorEventKind.LandmarkDiscovered, lm.Id, lm.Cell, 0,
                            "새로운 필드 발견: " + lm.Def.DisplayName));
                    }
                }
                if (lm.WeaknessExposed)
                {
                    lm.WeaknessSeconds -= dt;
                    if (lm.WeaknessSeconds <= 0.0) { lm.WeaknessSeconds = 0.0; lm.WeaknessExposed = false; }
                }
            }

            if (IsRecovering)
            {
                RecoverySeconds -= dt;
                if (RecoverySeconds <= 0.0)
                {
                    IsRecovering = false;
                    RecoverySeconds = 0.0;
                    Hp = EffectiveMaxHp;
                    Stamina = MaxStamina;
                    Mana = MaxMana;
                }
                return;
            }

            CellElementFlags tileFlags = chemistry.FlagsAt(Cell);
            double manaRegen = 3.5 + (EquippedRelic != null ? EquippedRelic.ManaRegenBonus : 0.0);
            if ((tileFlags & CellElementFlags.ManaCharged) != 0 || chemistry.CurrentWeather == WeatherKind.ManaTide)
                manaRegen *= 1.65;
            Mana = Math.Min(MaxMana, Mana + manaRegen * dt);
            Stamina = Math.Min(MaxStamina, Stamina + 6.0 * dt);

            if (ActiveBossLandmarkId != 0)
            {
                UpdateBossEncounter(dt, playerFactionIndex, ledger, events, tick);
            }
        }

        private void UpdateBossEncounter(double dt, int playerFactionIndex, IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            FieldLandmarkState boss = FindLandmark(ActiveBossLandmarkId);
            if (boss == null || boss.Cleared)
            {
                ActiveBossLandmarkId = 0;
                return;
            }

            if (Cell.DistanceSquared(boss.Cell) > 36)
            {
                ActiveBossLandmarkId = 0;
                return;
            }

            if (!boss.WeaknessExposed && boss.Def.Weakness == ElementStimulus.Water &&
                ((chemistry.FlagsAt(boss.Cell) & CellElementFlags.Wet) != 0 || chemistry.CurrentWeather == WeatherKind.Rain))
            {
                boss.WeaknessExposed = true;
                boss.WeaknessSeconds = 8.0;
            }

            combatPulseTimer += dt;
            if (combatPulseTimer < 1.0) return;
            combatPulseTimer -= 1.0;

            int alliedSupport = 0;
            IList<CombatUnit> allUnits = tactical.Units;
            for (int i = 0; i < allUnits.Count; i++)
            {
                CombatUnit u = allUnits[i];
                if (u.FactionIndex == playerFactionIndex && u.Hp > 0 && u.Cell.DistanceSquared(boss.Cell) <= 16)
                    alliedSupport += u.EffectiveAttack / 2;
            }

            double mult = boss.WeaknessExposed ? 1.55 : 1.0;
            int totalStrike = Math.Max(1, (int)Math.Round((EffectiveAttack + alliedSupport) * mult));
            boss.BossHp = Math.Max(0, boss.BossHp - totalStrike);

            if (boss.BossHp <= 0)
            {
                boss.Cleared = true;
                ActiveBossLandmarkId = 0;
                int goldAdded = ledger != null ? ledger.Deposit("gold", boss.Def.GoldReward) : 0;
                int ironAdded = ledger != null ? ledger.Deposit("iron", boss.Def.IronReward) : 0;
                GrantRelicIfAny(boss.Def.RelicRewardId);
                if (boss.Def.RelicRewardId != null)
                    EquippedRelicId = boss.Def.RelicRewardId;
                GainXp(150, events, tick);

                if (events != null)
                {
                    HeroRelicDef relic = rules.FindRelic(boss.Def.RelicRewardId);
                    string relicMsg = relic != null ? (" · 전설 무구 [" + relic.DisplayName + "] 획득!") : "";
                    events.Add(new DirectorEvent(tick, DirectorEventKind.BossDefeated, boss.Id, boss.Cell, goldAdded,
                        boss.Def.DisplayName + " 토벌 승리! 금화 +" + goldAdded + ", 철 +" + ironAdded + relicMsg));
                }
                return;
            }

            int rawCounter = boss.WeaknessExposed ? (boss.Def.GuardianAttack * 2 / 3) : boss.Def.GuardianAttack;
            int heroDmg = Math.Max(1, rawCounter - EffectiveDefense);
            Hp = Math.Max(0, Hp - heroDmg);

            if (Hp <= 0)
            {
                ActiveBossLandmarkId = 0;
                IsRecovering = true;
                RecoverySeconds = 20.0;
                Hp = 1;
                X = CastleCell.X + 0.5;
                Y = CastleCell.Y + 0.5;
                if (events != null)
                {
                    events.Add(new DirectorEvent(tick, DirectorEventKind.HeroRetreated, boss.Id, CastleCell, 0,
                        "주인공이 중상을 입어 본성으로 후송되었습니다 (20초간 회복)."));
                }
            }
        }

        private void GrantRelicIfAny(string relicId)
        {
            if (string.IsNullOrEmpty(relicId)) return;
            if (!ownedRelics.Contains(relicId) && rules.FindRelic(relicId) != null)
                ownedRelics.Add(relicId);
        }

        private void GainXp(int amount, List<DirectorEvent> events, long tick)
        {
            if (amount <= 0) return;
            Xp += amount;
            while (Level < 10 && Xp >= Level * 100)
            {
                Xp -= Level * 100;
                Level++;
                Hp = EffectiveMaxHp;
                Stamina = MaxStamina;
                Mana = MaxMana;
                if (events != null)
                {
                    events.Add(new DirectorEvent(tick, DirectorEventKind.HeroLevelUp, Level, Cell, Level,
                        "주인공 레벨 업! Lv." + Level + " 달성"));
                }
            }
        }

        public HeroExpeditionSnapshot Capture()
        {
            var lmSave = new LandmarkSnapshot[landmarks.Count];
            for (int i = 0; i < landmarks.Count; i++)
            {
                FieldLandmarkState l = landmarks[i];
                lmSave[i] = new LandmarkSnapshot
                {
                    Id = l.Id,
                    DefId = l.Def.Id,
                    Cell = l.Cell,
                    Discovered = l.Discovered,
                    Cleared = l.Cleared,
                    BossHp = l.BossHp,
                    WeaknessExposed = l.WeaknessExposed,
                    WeaknessSeconds = l.WeaknessSeconds
                };
            }

            return new HeroExpeditionSnapshot
            {
                Level = Level,
                Xp = Xp,
                Hp = Hp,
                BaseMaxHp = BaseMaxHp,
                Stamina = Stamina,
                MaxStamina = MaxStamina,
                Mana = Mana,
                MaxMana = MaxMana,
                X = X,
                Y = Y,
                CastleCell = CastleCell,
                IsRecovering = IsRecovering,
                RecoverySeconds = RecoverySeconds,
                CombatPulseTimer = combatPulseTimer,
                EquippedRelicId = EquippedRelicId,
                OwnedRelics = ownedRelics.ToArray(),
                SkillCooldowns = (double[])skillCooldowns.Clone(),
                ActiveBossLandmarkId = ActiveBossLandmarkId,
                Landmarks = lmSave
            };
        }

        public void Restore(HeroExpeditionSnapshot save)
        {
            if (save == null || save.Level < 1 || save.Level > 10 || save.Xp < 0 ||
                save.BaseMaxHp < 50 || save.Hp < 1 ||
                !DirectorValidation.IsFinitePositive(save.MaxStamina) ||
                !DirectorValidation.IsFiniteNonNegative(save.Stamina) || save.Stamina > save.MaxStamina ||
                !DirectorValidation.IsFinitePositive(save.MaxMana) ||
                !DirectorValidation.IsFiniteNonNegative(save.Mana) || save.Mana > save.MaxMana ||
                !DirectorValidation.IsFinite(save.X) || !DirectorValidation.IsFinite(save.Y) ||
                !DirectorValidation.IsFiniteNonNegative(save.RecoverySeconds) ||
                !DirectorValidation.IsFiniteNonNegative(save.CombatPulseTimer) ||
                !chemistry.InBounds(save.CastleCell) ||
                save.OwnedRelics == null || save.SkillCooldowns == null || save.SkillCooldowns.Length != 4 ||
                save.Landmarks == null)
            {
                throw new ArgumentException("Invalid hero expedition snapshot.");
            }

            ownedRelics.Clear();
            for (int i = 0; i < save.OwnedRelics.Length; i++)
            {
                string r = save.OwnedRelics[i];
                if (rules.FindRelic(r) == null || ownedRelics.Contains(r))
                    throw new ArgumentException("Invalid saved relic: " + r);
                ownedRelics.Add(r);
            }
            if (!string.IsNullOrEmpty(save.EquippedRelicId) && !ownedRelics.Contains(save.EquippedRelicId))
                throw new ArgumentException("Equipped relic is not owned.");

            for (int i = 0; i < 4; i++)
            {
                if (!DirectorValidation.IsFiniteNonNegative(save.SkillCooldowns[i]))
                    throw new ArgumentException("Invalid skill cooldown.");
                skillCooldowns[i] = save.SkillCooldowns[i];
            }

            landmarks.Clear();
            for (int i = 0; i < save.Landmarks.Length; i++)
            {
                LandmarkSnapshot s = save.Landmarks[i];
                LandmarkDef def = s == null ? null : rules.FindLandmark(s.DefId);
                if (def == null || s.Id < 1 || !chemistry.InBounds(s.Cell) ||
                    s.BossHp < 0 || s.BossHp > def.GuardianMaxHp ||
                    !DirectorValidation.IsFiniteNonNegative(s.WeaknessSeconds))
                {
                    throw new ArgumentException("Invalid saved landmark.");
                }
                var lm = new FieldLandmarkState(s.Id, def, s.Cell)
                {
                    Discovered = s.Discovered,
                    Cleared = s.Cleared,
                    BossHp = s.BossHp,
                    WeaknessExposed = s.WeaknessExposed,
                    WeaknessSeconds = s.WeaknessSeconds
                };
                landmarks.Add(lm);
            }

            Level = save.Level;
            Xp = save.Xp;
            BaseMaxHp = save.BaseMaxHp;
            Hp = Math.Min(save.Hp, EffectiveMaxHp);
            MaxStamina = save.MaxStamina;
            Stamina = save.Stamina;
            MaxMana = save.MaxMana;
            Mana = save.Mana;
            X = save.X;
            Y = save.Y;
            CastleCell = save.CastleCell;
            IsRecovering = save.IsRecovering;
            RecoverySeconds = save.RecoverySeconds;
            combatPulseTimer = save.CombatPulseTimer;
            EquippedRelicId = save.EquippedRelicId;
            ActiveBossLandmarkId = save.ActiveBossLandmarkId;
        }
    }
}
