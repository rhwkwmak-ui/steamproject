using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    // Everything the living-world layer must remember. Integers only: the save layer preserves doubles
    // separately, so this section never needs that list. version 0 means "absent" (Unity JSON fills
    // missing objects with defaults), and such saves simply begin remembering from now on.
    [Serializable] public sealed class LivingSnapshot
    {
        public int version, nextEntry;
        public ChronicleEntry[] entries;
        public Resident[] residents;
        public NeighborLife[] neighbors;
        public LivingWatch watch;
    }

    // Last seen values of the state the chronicle compares against.
    [Serializable] public sealed class LivingWatch
    {
        public int famine, moodBand, peakPeople, clearedStage, landmarks, zones, victory;
        public bool raid, keepInDanger, away;
        public long leftTick;
        public int leftFood, leftGold, leftPeople, leftEntry;
        public string[] buildings;
    }

    public sealed partial class IntegratedWorld
    {
        private const int LivingVersion = 1;
        private const int AwayDistance = 9, HomeDistance = 5;
        private NeighborLife[] neighbors;
        private LivingWatch watch;
        private readonly List<Resident> arrivals = new List<Resident>();
        private readonly List<Resident> departures = new List<Resident>();

        public KingdomChronicle Chronicle { get; private set; }
        public ResidentRoll Residents { get; private set; }
        public bool HasLife { get { return Chronicle != null; } }

        public string NeighborStage(int n) { return !HasLife ? "" : NeighborGrowth.StageName(neighbors[n].stage); }
        public string NeighborPlan(int n) { return !HasLife || string.IsNullOrEmpty(neighbors[n].plan) ? "살림을 살피는 중" : neighbors[n].plan; }
        public int NeighborLosses(int n) { return HasLife ? neighbors[n].lost : 0; }
        public int DayOf(long tick)
        {
            var rules = Definition == null ? null : Player.City.Definitions.Rules;
            return 1 + (int)Math.Floor(tick * Player.City.TickSeconds / rules.SecondsPerDay + rules.StartHour / 24.0);
        }

        // Differs per campaign (the council is shuffled at founding) yet needs no saved field.
        internal int LifeSeed
        {
            get
            {
                int h = Definition.seed * 31 + PlayerIndex;
                if (court != null) foreach (int style in court.styles) h = unchecked(h * 31 + style + 1);
                return h;
            }
        }

        private void BeginLife(LivingSnapshot saved)
        {
            Chronicle = new KingdomChronicle(); Residents = new ResidentRoll();
            if (saved != null && saved.version != 0)
            {
                if (saved.version != LivingVersion || saved.neighbors == null || saved.neighbors.Length != Nations.Count || saved.watch == null)
                    throw new ArgumentException("Invalid living world state.");
                Chronicle.Restore(saved.entries, saved.nextEntry, TickCount, Nations.Count);
                Residents.Restore(saved.residents, Player.City, TickCount);
                neighbors = new NeighborLife[Nations.Count];
                for (int i = 0; i < neighbors.Length; i++)
                {
                    var s = saved.neighbors[i];
                    if (s == null || s.stage < 0 || s.stage > NeighborGrowth.TopStage || s.hungry < 0 || s.lost < 0) throw new ArgumentException("Invalid neighbor state.");
                    neighbors[i] = Copy(s);
                }
                watch = Copy(saved.watch);
                return;
            }
            neighbors = new NeighborLife[Nations.Count];
            for (int i = 0; i < neighbors.Length; i++) neighbors[i] = new NeighborLife { stage = NeighborGrowth.StageOf(Nations[i].City.PopulationUsed), plan = "" };
            // Take today's state as the baseline so an old save does not replay its past as fresh news.
            watch = new LivingWatch { buildings = new string[0], peakPeople = Player.City.PopulationUsed, moodBand = MoodBand(), famine = (int)director.Civic.CurrentFamineStage,
                raid = director.Tribulation.IsWaveActive, clearedStage = director.Tribulation.HighestClearedStage, victory = (int)director.Victory.Achieved };
            foreach (var site in director.Hero.Landmarks) if (site.Cleared) watch.landmarks |= 1 << (site.Id & 31);
            foreach (var zone in director.Tactical.Zones) if (zone.OwnerFaction == PlayerIndex) watch.zones |= 1 << (zone.Id & 31);
            var known = new List<string>();
            foreach (var b in Player.City.Buildings) if (b.Completed && !known.Contains(b.Def.Id)) known.Add(b.Def.Id);
            watch.buildings = known.ToArray();
            Residents.Observe(Player, LifeSeed, TickCount, director.Civic.Happiness, arrivals, departures);
            arrivals.Clear(); departures.Clear();
            Chronicle.Add(TickCount, TickCount == 0 ? "Founding" : "ChronicleBegun", TickCount == 0
                ? Player.Race.name + " 왕국의 첫날. 주민 " + Residents.LivingCount + "명이 성 앞에 모였습니다."
                : "사관이 왕국의 일을 기록하기 시작했습니다.", 3, PlayerIndex, -1, null);
        }

        private LivingSnapshot CaptureLife()
        {
            if (!HasLife) return null;
            var save = new LivingSnapshot { version = LivingVersion, nextEntry = Chronicle.nextId, entries = Chronicle.Capture(), residents = Residents.Capture(), neighbors = new NeighborLife[neighbors.Length], watch = Copy(watch) };
            for (int i = 0; i < neighbors.Length; i++) save.neighbors[i] = Copy(neighbors[i]);
            return save;
        }
        private static NeighborLife Copy(NeighborLife s) { return new NeighborLife { stage = s.stage, hungry = s.hungry, lost = s.lost, plan = s.plan ?? "" }; }
        private static LivingWatch Copy(LivingWatch s)
        {
            return new LivingWatch { famine = s.famine, moodBand = s.moodBand, peakPeople = s.peakPeople, clearedStage = s.clearedStage, landmarks = s.landmarks, zones = s.zones, victory = s.victory, raid = s.raid,
                keepInDanger = s.keepInDanger, away = s.away, leftTick = s.leftTick, leftFood = s.leftFood, leftGold = s.leftGold, leftPeople = s.leftPeople, leftEntry = s.leftEntry, buildings = s.buildings == null ? new string[0] : (string[])s.buildings.Clone() };
        }

        private void TickLife()
        {
            if (!HasLife) return;
            if (AiEnabled && TickCount % NeighborGrowth.PlanTicks == 0)
            {
                int n = (int)(TickCount / NeighborGrowth.PlanTicks % Nations.Count);
                if (n != PlayerIndex)
                {
                    NeighborGrowth.Plan(this, n, neighbors[n]);
                    Nations[n].City.DiscardEvents();
                    WatchNeighbor(n);
                }
            }
            if (TickCount % 10 == 0 || director.Tribulation.Fallen) WatchRealm();
            // The world stops ticking after this one, so the last line is written exactly once.
            if (director.Tribulation.Fallen)
                Ours("KeepFell", "제" + director.Tribulation.Stage + "차 습격에 본성이 함락되었습니다. 왕국의 이야기가 여기서 끝납니다.", 3, OurLatest(TickCount, "KeepInDanger", "RaidBegan"));
        }

        // ---------------------------------------------------------------- foreign realms
        private void WatchNeighbor(int n)
        {
            var life = neighbors[n]; int now = NeighborGrowth.StageOf(Nations[n].City.PopulationUsed);
            if (now == life.stage) return;
            // Shrinking must clearly pass the threshold, so one death at the border does not flicker.
            if (now < life.stage && NeighborGrowth.StageOf(Nations[n].City.PopulationUsed + 1) >= life.stage) return;
            bool grew = now > life.stage; life.stage = now;
            Chronicle.Add(TickCount, grew ? "NeighborGrew" : "NeighborShrank", NationLabel(n) + (grew ? "의 터전이 " : "의 터전이 기울어 ") + NeighborGrowth.StageName(now) + JosaRo(NeighborGrowth.StageName(now)) + " " + (grew ? "자라났습니다." : "줄어들었습니다."),
                1, n, -1, grew ? null : Chronicle.Latest(0, n, -1, "NeighborLeft", "WarDeclared", "WarJoined"));
        }

        internal void RecordDeparture(int n, bool war)
        {
            // One line per crisis, not one per person.
            if (Chronicle.Latest(TickCount - 3000, n, -1, "NeighborLeft") != null) return;
            Chronicle.Add(TickCount, "NeighborLeft", war ? NationLabel(n) + "에서 오랜 전쟁에 지친 주민들이 떠나기 시작했습니다." : NationLabel(n) + "에서 굶주린 주민들이 떠나기 시작했습니다.", 1, n, -1,
                Chronicle.Latest(0, n, -1, "WarDeclared", "WarJoined"));
        }

        private const int NeedTicks = 4800;
        private ChronicleEntry Calamity(int n) { return Chronicle.Latest(TickCount - NeedTicks, n, -1, "NeighborDrought", "NeighborPlague", "NeighborLeft"); }

        // The realm whose calamity is newest and has not brought an envoy to us yet, or -1.
        internal int NeighborInNeed()
        {
            if (!HasLife) return -1;
            int found = -1; ChronicleEntry worst = null;
            for (int n = 0; n < Nations.Count; n++)
            {
                if (n == PlayerIndex || Diplomacy.WarBetween(n, PlayerIndex) != null) continue;
                var why = Calamity(n);
                if (why == null || (worst != null && worst.id > why.id) || Chronicle.Latest(why.tick, n, PlayerIndex, "RoyalEnvoy") != null) continue;
                worst = why; found = n;
            }
            return found;
        }

        internal string ReliefPlea(int n)
        {
            var why = HasLife ? Calamity(n) : null; string leader = Nations[n].Leader.name;
            string story = why == null ? "전쟁이 할퀴고 간 땅을 다시 일으키는 중이오."
                : why.kind == "NeighborDrought" ? "가뭄에 곳간의 절반이 비었소."
                : why.kind == "NeighborPlague" ? "돌림병이 돌아 밭을 돌볼 손이 모자라오."
                : "살길을 찾아 백성들이 고향을 떠나고 있소.";
            return "\"" + story + " 남는 식량이 있다면 나눠 주실 수 있겠소? 이 은혜는 잊지 않겠소.\" — " + leader;
        }

        internal void RecordHappening(int n, string kind, string text) { Chronicle.Add(TickCount, kind, text, 1, n, -1, null); }

        // Called by DiplomacyEngine.Record, the single door every diplomatic event passes through.
        internal void RememberDiplomacy(string kind, int actor, int target, string text)
        {
            if (!HasLife) return;
            bool ours = actor == PlayerIndex || target == PlayerIndex;
            int weight; ChronicleEntry cause = null;
            switch (kind)
            {
                case "WarDeclared":
                    weight = ours ? 3 : 2; cause = Chronicle.Latest(TickCount - 12000, actor, target, "TensionRising", "TreatyBroken", "SanctionCoalition") ?? Chronicle.Latest(TickCount - 4800, actor, -1, "NeighborOre"); break;
                case "WarJoined":
                case "AllianceCallRefused":
                case "MediationStarted":
                    weight = ours ? 3 : 1; cause = Chronicle.Latest(0, target, -1, "WarDeclared"); break;
                case "PeaceMade":
                case "SeparatePeace":
                    weight = ours ? 3 : 2; cause = Chronicle.Latest(0, actor, target, "WarDeclared", "PeaceOffered", "PeaceRejected");
                    // An offer that was turned down did not bring this peace.
                    if (cause != null && cause.kind == "PeaceRejected") cause = null;
                    cause = cause ?? Chronicle.Latest(0, actor, target, "WarDeclared") ?? Chronicle.Latest(0, actor, -1, "WarJoined", "WarDeclared"); break;
                case "PeaceOffered":
                    if (!ours || Chronicle.Latest(TickCount - 3000, actor, target, "PeaceOffered") != null) return;
                    text = NationLabel(actor) + "에서 전쟁을 끝내자는 사절을 보냈습니다. 우리의 답을 기다립니다.";
                    weight = 2; cause = Chronicle.Latest(0, actor, target, "WarDeclared"); break;
                case "PeaceRejected":
                    if (!ours) return;
                    text = NationLabel(target) + "의 평화 제안을 물리쳤습니다. 전쟁이 이어집니다.";
                    weight = 2; cause = Chronicle.Latest(0, actor, target, "PeaceOffered"); break;
                case "MediationRefused":
                    weight = ours ? 2 : 1; cause = Chronicle.Latest(0, actor, target, "MediationStarted"); break;
                case "SanctionCoalition":
                    weight = ours ? 3 : 2; cause = Chronicle.Latest(0, target, -1, "WarDeclared", "TreatyBroken"); break;
                case "SanctionCoalitionEnded":
                    weight = ours ? 2 : 1; cause = Chronicle.Latest(0, target, -1, "SanctionCoalition"); break;
                case "TensionRising":
                    weight = ours ? 2 : 1; cause = Chronicle.Latest(TickCount - 12000, actor, target, "TreatyBroken", "PeaceMade"); break;
                case "TreatySigned":
                    cause = Chronicle.Latest(TickCount - 12000, actor, target, "PeaceMade", "AidSent", "RoyalEnvoy");
                    // Routine deals between strangers are the first thing the chronicle may forget.
                    weight = ours ? 2 : cause != null || text.Contains("동맹") ? 1 : 0; break;
                case "TreatyBroken":
                    if (!ours) return;
                    weight = 2; cause = Chronicle.Latest(0, actor, target, "TreatySigned"); break;
                case "AidSent":
                    if (Chronicle.Latest(TickCount - 3000, actor, target, "AidSent") != null) return;
                    weight = ours ? 2 : 1; cause = Chronicle.Latest(TickCount - 12000, target, -1, "WarDeclared", "NeighborLeft", "NeighborDrought", "NeighborPlague", "FamineBegan"); break;
                case "RoyalEnvoy":
                    weight = 1; cause = (target >= 0 ? Calamity(target) : null) ?? Chronicle.Latest(TickCount - 12000, actor, target, "RoyalEnvoy", "WarDeclared", "TreatySigned"); break;
                default: return;
            }
            var entry = Chronicle.Add(TickCount, kind, text, weight, actor, target, cause);
            if (ours && weight >= 3) Residents.Remember(entry.id);
        }

        // ---------------------------------------------------------------- the player's realm
        private int MoodBand() { double h = director.Civic.Happiness; return h < 40 ? -1 : h >= 78 ? 1 : 0; }

        private ChronicleEntry Ours(string kind, string text, int weight, ChronicleEntry cause)
        {
            var entry = Chronicle.Add(TickCount, kind, text, weight, PlayerIndex, -1, cause);
            if (weight >= 2) Residents.Remember(entry.id);
            return entry;
        }
        private ChronicleEntry OurLatest(long window, params string[] kinds) { return Chronicle.Latest(TickCount - window, PlayerIndex, -1, kinds); }

        private void WatchRealm()
        {
            var city = Player.City; var raid = director.Tribulation;
            Residents.Observe(Player, LifeSeed, TickCount, director.Civic.Happiness, arrivals, departures);
            foreach (var r in arrivals)
                Ours("ResidentArrived", r.name + JosaI(r.name) + " 왕국의 새 주민이 되었습니다. (" + ResidentRoll.TraitName(r.Trait) + ")", 0, null);
            foreach (var r in departures)
            {
                r.fate = Player.Race.consumeBuilder ? "몸을 바쳐 군체의 일부가 됨" : "왕국을 떠남";
                Ours("ResidentLeft", r.name + (Player.Race.consumeBuilder ? JosaI(r.name) + " 몸을 바쳐 군체의 일부가 되었습니다." : JosaI(r.name) + " 왕국을 떠났습니다."), 1, null);
            }
            arrivals.Clear(); departures.Clear();

            int people = Residents.LivingCount;
            if (people >= 5 && people / 5 > watch.peakPeople / 5)
                Ours("PeopleMilestone", "왕국의 주민이 " + people / 5 * 5 + "명을 넘었습니다.", 2, null);
            watch.peakPeople = Math.Max(watch.peakPeople, people);

            foreach (var b in city.Buildings)
            {
                if (!b.Completed || Array.IndexOf(watch.buildings, b.Def.Id) >= 0) continue;
                Array.Resize(ref watch.buildings, watch.buildings.Length + 1);
                watch.buildings[watch.buildings.Length - 1] = b.Def.Id;
                Ours("FirstBuilding", "왕국의 첫 " + b.Def.DisplayName + JosaI(b.Def.DisplayName) + " 완성되었습니다.", 1, null);
            }

            if (raid.IsWaveActive && !watch.raid)
                Ours("RaidBegan", "제" + raid.Stage + "차 습격. 몬스터 " + raid.LivingCount + "마리가 왕국으로 몰려왔습니다.", 0, null);
            else if (!raid.IsWaveActive && watch.raid && raid.HighestClearedStage > watch.clearedStage)
                Ours("RaidEnded", "제" + raid.HighestClearedStage + "차 습격을 막아냈습니다." + (raid.LastKeepDamage > 0 ? " 본성은 " + raid.LastKeepDamage + "의 피해를 입었습니다." : " 본성은 무사합니다."),
                    raid.HighestClearedStage == 1 || raid.HighestClearedStage % 5 == 0 ? 2 : 1, OurLatest(6000, "RaidBegan"));
            else if (!raid.IsWaveActive && watch.raid && raid.LastRaidLost)
                Ours("RaidLost", "제" + (raid.Stage - 1) + "차 습격을 막지 못했습니다. 약탈자가 창고를 털어 달아났습니다.", 2, OurLatest(6000, "RaidBegan"));
            watch.raid = raid.IsWaveActive; watch.clearedStage = raid.HighestClearedStage;

            var keep = director.Keep;
            if (keep != null)
            {
                bool danger = watch.keepInDanger ? keep.Durability * 2 < keep.MaxDurability : keep.Durability * 3 < keep.MaxDurability;
                if (danger && !watch.keepInDanger) Ours("KeepInDanger", "본성이 무너질 위기에 놓였습니다.", 2, OurLatest(3000, "RaidBegan", "RaidEnded"));
                else if (!danger && watch.keepInDanger) Ours("KeepRestored", "무너질 뻔한 본성을 다시 일으켜 세웠습니다.", 2, OurLatest(TickCount, "KeepInDanger"));
                watch.keepInDanger = danger;
            }

            int hunger = (int)director.Civic.CurrentFamineStage;
            bool starving = hunger >= (int)FamineStage.Rationing, starved = watch.famine >= (int)FamineStage.Rationing;
            if (starving && !starved) Ours("FamineBegan", "곳간이 비어 배급이 시작되었습니다.", 2, OurLatest(3000, "WarDeclared", "WarJoined", "PeopleMilestone"));
            else if (!starving && starved) Ours("FamineEnded", "배급이 끝나고 다시 밥 짓는 연기가 오릅니다.", 2, OurLatest(TickCount, "FamineBegan"));
            watch.famine = hunger;

            int band = MoodBand();
            // Leaving a band needs a margin, otherwise a mood resting on the border would write every second.
            if (band == 0 && watch.moodBand != 0 && Math.Abs(director.Civic.Happiness - (watch.moodBand < 0 ? 40 : 78)) < 5) band = watch.moodBand;
            if (band != watch.moodBand)
            {
                if (band < 0) Ours("Unrest", "주민들의 불만이 커지고 있습니다.", 2, OurLatest(3000, "FamineBegan", "WarDeclared", "WarJoined", "KeepInDanger"));
                else if (band > 0 && OurLatest(9600, "GoodDays") == null) Ours("GoodDays", "골목마다 웃음소리가 들립니다. 주민들이 살기 좋다고 말합니다.", 1, OurLatest(3000, "FamineEnded", "PeaceMade", "FirstBuilding"));
                else if (band == 0 && watch.moodBand < 0) Ours("Calmed", "흉흉하던 민심이 가라앉았습니다.", 1, OurLatest(TickCount, "Unrest"));
                watch.moodBand = band;
            }

            foreach (var site in director.Hero.Landmarks)
            {
                int bit = 1 << (site.Id & 31);
                if (!site.Cleared || (watch.landmarks & bit) != 0) continue;
                watch.landmarks |= bit; Ours("Discovery", site.Def.DisplayName + JosaEul(site.Def.DisplayName) + " 탐험해 왕국에 새로운 힘을 가져왔습니다.", 3, null);
            }
            foreach (var zone in director.Tactical.Zones)
            {
                int bit = 1 << (zone.Id & 31); bool mine = zone.OwnerFaction == PlayerIndex, was = (watch.zones & bit) != 0;
                if (mine == was) continue;
                watch.zones ^= bit;
                Ours(mine ? "ZoneTaken" : "ZoneLost", zone.Name + JosaEul(zone.Name) + (mine ? " 왕국의 땅으로 삼았습니다." : " 빼앗겼습니다."), 2, mine ? null : OurLatest(6000, "WarDeclared", "WarJoined"));
            }
            int won = (int)director.Victory.Achieved;
            if (won != 0 && watch.victory == 0) Ours("Victory", VictoryProgressSystem.VictoryLabel(director.Victory.Achieved).Replace(" (프로토타입)", "") + "를 이루었습니다.", 3, OurLatest(TickCount, "Discovery", "ZoneTaken", "PeaceMade"));
            watch.victory = won;
            WatchJourney(people);
        }

        // "내가 직접 모험을 떠나는 동안에도 살아 움직이는 왕국": what happened at home while the hero was out.
        private void WatchJourney(int people)
        {
            var hero = Player.City.LeaderHero; if (hero == null) return;
            var home = director.Hero.CastleCell;
            int dx = Math.Abs(hero.Cell.X - home.X), dy = Math.Abs(hero.Cell.Y - home.Y), distance = Math.Max(dx, dy);
            var stock = Player.City.Stock;
            if (!watch.away && distance >= AwayDistance)
            {
                watch.away = true; watch.leftTick = TickCount; watch.leftFood = stock.Amount("food"); watch.leftGold = stock.Amount("gold"); watch.leftPeople = people; watch.leftEntry = Chronicle.nextId;
            }
            else if (watch.away && distance <= HomeDistance)
            {
                watch.away = false;
                ChronicleEntry chief = null;
                foreach (var e in Chronicle.Entries) if (e.id >= watch.leftEntry && e.weight >= 1 && (chief == null || e.weight >= chief.weight)) chief = e;
                string text = "지도자가 여정을 마치고 돌아왔습니다. 그사이 식량 " + Signed(stock.Amount("food") - watch.leftFood) + ", 금화 " + Signed(stock.Amount("gold") - watch.leftGold)
                    + (people == watch.leftPeople ? "" : ", 주민 " + Signed(people - watch.leftPeople)) + "." + (chief == null ? " 별다른 일은 없었습니다." : " 가장 큰 소식: " + chief.text);
                Ours("Homecoming", text, chief != null && chief.weight >= 2 ? 1 : 0, chief);
            }
        }

        private static string Signed(int value) { return value > 0 ? "+" + value : value.ToString(); }

        // Korean particles depend on whether the last syllable has a final consonant.
        private static bool HasFinal(string word)
        {
            if (string.IsNullOrEmpty(word)) return false;
            char c = word[word.Length - 1];
            return c >= '가' && c <= '힣' && (c - '가') % 28 != 0;
        }
        private static string JosaI(string word) { return HasFinal(word) ? "이" : "가"; }
        private static string JosaRo(string word) { return HasFinal(word) && (word[word.Length - 1] - '가') % 28 != 8 ? "으로" : "로"; }
        private static string JosaEul(string word) { return HasFinal(word) ? "을" : "를"; }

        // What this resident would say right now. Every line comes from real state.
        public string ResidentThought(int unitId)
        {
            var r = HasLife ? Residents.Find(unitId) : null; var unit = Player.City.FindUnit(unitId);
            if (r == null || unit == null) return null;
            if (director.Tribulation.IsWaveActive) return r.Trait == ResidentTrait.Brave ? "성벽이 버티는 동안 할 일을 하자." : "종소리가 들려. 모두 무사해야 할 텐데.";
            if (director.Civic.CurrentFamineStage >= FamineStage.Rationing) return r.Trait == ResidentTrait.Warm ? "내 몫을 아이들에게 나눠 줘야겠어." : "오늘도 죽 한 그릇이 전부야.";
            if (Diplomacy.ActiveWars(PlayerIndex) > 0 && r.Trait == ResidentTrait.Anxious) return "전쟁이 언제쯤 끝날까.";
            Resident friend = r.friend == 0 ? null : Residents.Find(r.friend);
            var said = new List<string>();
            var memory = Chronicle.Find(r.memory);
            if (memory != null && TickCount - memory.tick < 2400)
                switch (memory.kind)
                {
                    case "KeepInDanger": said.Add("성이 무너지는 줄 알았어."); break;
                    case "KeepRestored": said.Add("무너졌던 벽이 다시 섰어. 우리가 해냈어."); break;
                    case "FamineEnded": said.Add("다시 밥 냄새가 나니 살 것 같아."); break;
                    case "PeaceMade": said.Add("이제 마음 놓고 잘 수 있겠어."); break;
                    case "Discovery": said.Add("지도자님이 가져온 소식 들었어?"); break;
                    case "RaidEnded": said.Add("이번에도 잘 막아냈어."); break;
                    case "ZoneTaken": said.Add("우리 땅이 더 넓어졌대."); break;
                    case "ZoneLost": said.Add("빼앗긴 땅을 되찾을 수 있을까."); break;
                    case "PeopleMilestone": said.Add("요즘 낯선 얼굴이 부쩍 늘었어."); break;
                }
            double hour = Player.City.MinuteOfDay / 60.0;
            if (hour >= 21 || hour < 5) said.Add(friend != null && r.Trait == ResidentTrait.Talkative ? friend.name + "네 집에 불이 아직 켜져 있네." : "밤바람이 차다. 조금만 더 하고 쉬자.");
            else if (hour < 8) said.Add("아침 공기가 맑네.");
            if (unit.State == UnitState.Building) said.Add("이 건물이 다 되면 여기 사람들이 모이겠지.");
            else if (unit.State == UnitState.ProductionAssigned) said.Add(r.farmed > 1200 ? "이 일도 이제 손에 익었어." : "올해 수확은 괜찮아 보여.");
            else if (unit.State == UnitState.Gathering || unit.State == UnitState.Returning) said.Add(r.gathered > 1200 ? "이 길은 눈 감고도 다니겠어." : "창고를 가득 채워 두자.");
            if (r.mood < 40) said.Add("요즘은 통 기운이 나지 않아.");
            else if (r.mood >= 75) said.Add("여기 오길 잘했어.");
            if (r.friend != 0 && friend == null) said.Add("떠난 친구가 자꾸 생각나.");
            switch (r.Trait)
            {
                case ResidentTrait.Diligent: said.Add("오늘 할 일을 마저 끝내자."); break;
                case ResidentTrait.Curious: said.Add("저 숲 너머에는 뭐가 있을까."); break;
                case ResidentTrait.Anxious: said.Add("다음 습격은 언제 올까."); break;
                case ResidentTrait.Brave: said.Add("누가 와도 여기는 못 지나가."); break;
                default: if (friend != null) said.Add(friend.name + (HasFinal(friend.name) ? "과" : "와") + " 저녁에 이야기나 나눠야지."); break;
            }
            // The same thought holds for two game hours, then the next true one takes its turn.
            if (said.Count > 0) return said[(int)((TickCount / 200 + unitId) % said.Count)];
            return "오늘 할 일을 마저 끝내자.";
        }
    }
}
