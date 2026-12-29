using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Window onto the living world: the kingdom chronicle with causes, the residents and the
    // neighbours, plus short notices and thoughts on the map. It only reads the simulation.
    public sealed partial class PrototypeBootstrap
    {
        private const int StoryRows = 60;
        private const float ThoughtEvery = 11f, ThoughtSeconds = 4.5f;
        private static readonly string[] ChronicleTabs = { "왕국 이야기", "주민", "이웃 나라" };
        private readonly Button[] chronicleTabButtons = new Button[3];
        private int chronicleTab = -1, lastChronicleSeen, thoughtUnit, thoughtTurn;
        private long lastChronicleStamp = -1;
        private bool worldStory;
        private VisualElement chronicleBody;
        private Label chronicleNote;
        private Label thought;
        private float thoughtStart, nextThought, chroniclePress = -9f, chronicleDrawn;

        private void InitializeChronicle()
        {
            var open = new Button(ToggleChronicle)
            {
                name = "open-chronicle",
                text = "연대기 [F6]",
                tooltip = "왕국에 일어난 일과 그 까닭, 주민과 이웃 나라의 소식을 봅니다 (단축키 F6)"
            };
            hud.AttachRealmBarButton(open, 108);

            thought = Caption("", 13);
            thought.name = "resident-thought";
            thought.style.position = Position.Absolute;
            thought.style.backgroundColor = new Color(.07f, .11f, .15f, .86f);
            thought.style.paddingLeft = thought.style.paddingRight = 9;
            thought.style.paddingTop = thought.style.paddingBottom = 4;
            thought.style.borderTopLeftRadius = thought.style.borderTopRightRadius = 8;
            thought.style.borderBottomLeftRadius = thought.style.borderBottomRightRadius = 8;
            thought.style.display = DisplayStyle.None;
            // Behind every panel and modal, in front of the map input surface.
            VisualElement surface = hud.Root.Q("world-input");
            if (surface != null && surface.parent == hud.Root) hud.Root.Insert(hud.Root.IndexOf(surface) + 1, thought);
            else hud.Root.Add(thought);

            if (world.HasLife) lastChronicleSeen = NewestEntry();
            nextThought = Time.unscaledTime + ThoughtEvery;
        }

        private int NewestEntry()
        {
            var entries = world.Chronicle.Entries;
            return entries.Count == 0 ? 0 : entries[entries.Count - 1].id;
        }

        private static string MoodWord(int mood)
        { return mood >= 80 ? "아주 좋음" : mood >= 60 ? "좋음" : mood >= 40 ? "그럭저럭" : mood >= 20 ? "지침" : "절망"; }

        // The same calendar the top bar shows.
        private string YearOf(long tick) { return "서기 " + (1 + (int)Math.Floor(tick * sim.TickSeconds / 10.0)) + "년"; }

        // ---------------------------------------------------------------- notices and thoughts
        private void UpdateChronicle(float now)
        {
            if (!world.HasLife || thought == null) return;
            ChronicleEntry headline = null;
            var entries = world.Chronicle.Entries;
            for (int i = entries.Count - 1; i >= 0 && entries[i].id > lastChronicleSeen; i--)
                if (Announce(entries[i]) && (headline == null || entries[i].weight > headline.weight)) headline = entries[i];
            lastChronicleSeen = NewestEntry();
            if (headline != null) hud.ShowNotice(headline.text, headline.kind == "Unrest" || headline.kind == "ResidentLeft", now);
            UpdateThought(now);
        }

        // Raids, battles, treaties and our own wars already have notices elsewhere.
        private bool Announce(ChronicleEntry e)
        {
            switch (e.kind)
            {
                case "Homecoming": case "PeopleMilestone": case "ResidentArrived": case "ResidentLeft": case "Unrest": case "Calmed":
                case "KeepRestored": case "FamineEnded": case "NeighborPlague": case "NeighborDrought": case "NeighborFestival": case "NeighborLeft":
                    return true;
                case "WarDeclared": return e.nation != world.PlayerIndex && e.other != world.PlayerIndex;
                default: return false;
            }
        }

        private void UpdateThought(float now)
        {
            bool quiet = IsAnyModalOpen || IsCharacterFreeMapOnly || ViewMode != PlayCameraMode.TopView || clock.Paused;
            if (quiet)
            {
                thought.style.display = DisplayStyle.None;
                thoughtUnit = 0;
                nextThought = Mathf.Max(nextThought, now + 2f);
                return;
            }
            if (thoughtUnit == 0)
            {
                if (now < nextThought) return;
                nextThought = now + ThoughtEvery;
                // Everyone gets a turn; whoever is off screen lets the next resident speak.
                var all = world.Residents.All;
                for (int tried = 0; tried < all.Count && thoughtUnit == 0; tried++)
                {
                    Resident r = all[thoughtTurn++ % all.Count];
                    Vector2 at;
                    if (r.Gone || !ThoughtPoint(r.unit, out at)) continue;
                    string line = world.ResidentThought(r.unit);
                    if (line == null) continue;
                    thoughtUnit = r.unit;
                    thoughtStart = now;
                    thought.text = r.name + "  \"" + line + "\"";
                }
                if (thoughtUnit == 0) return;
            }
            float age = now - thoughtStart;
            Vector2 point;
            if (age >= ThoughtSeconds || !ThoughtPoint(thoughtUnit, out point))
            {
                thoughtUnit = 0;
                thought.style.display = DisplayStyle.None;
                return;
            }
            thought.style.display = DisplayStyle.Flex;
            thought.style.left = point.x - (float.IsNaN(thought.layout.width) ? 80f : thought.layout.width * .5f);
            thought.style.top = point.y - 34f;
            thought.style.opacity = Mathf.Clamp01(Mathf.Min(age / .3f, (ThoughtSeconds - age) / .6f));
        }

        private bool ThoughtPoint(int unitId, out Vector2 point)
        {
            Vector3 iso;
            point = Vector2.zero;
            if (sim.FindUnit(unitId) == null || !view.TryGetUnitWorld(unitId, out iso)) return false;
            point = rig.WorldToPanel(hud.Root, iso + new Vector3(0f, .75f, 0f));
            Rect area = hud.Root.layout;
            // Beside the goal card a bubble must end before the card begins.
            float right = area.width;
            VisualElement dock = hud.Root.Q("progression-right-dock");
            if (dock != null && dock.layout.height > 0f && point.y - 34f < dock.layout.yMax + 8f) right = dock.layout.xMin;
            return point.x > 130f && point.x < right - 130f && point.y > 130f && point.y < area.height - 170f;
        }

        // ---------------------------------------------------------------- panel
        private void ToggleChronicle()
        {
            if (CommandOpen && chronicleTab >= 0) { CloseCommand(); return; }
            if (IsAnyModalOpen || !world.HasLife) return;
            hud.SetMenuOpen(false);
            OpenChronicle(0);
        }

        private string ChronicleDate() { return YearOf(world.TickCount) + "  ·  주민 " + world.Residents.LivingCount + "명"; }

        private void OpenChronicle(int tab)
        {
            input.OnFocusLost();
            ledgerTab = -1;
            economyBody = null;
            economyScroll = null;
            updateMinisters = null;
            chronicleTab = tab;
            commandCard.Clear();
            commandCurtain.style.display = DisplayStyle.Flex;
            commandCurtain.Focus();

            var header = new VisualElement();
            header.AddToClassList("command-heading");
            header.Add(Caption("왕국 연대기", 22, true));
            chronicleNote = Caption(ChronicleDate(), 14);
            chronicleNote.style.flexGrow = 1;
            header.Add(chronicleNote);
            header.Add(ActionKey("닫기  Esc", "chronicle-close", CloseCommand));
            commandCard.Add(header);

            var tabs = new VisualElement();
            tabs.style.flexDirection = FlexDirection.Row;
            tabs.style.justifyContent = Justify.Center;
            tabs.style.marginTop = tabs.style.marginBottom = 8;
            for (int i = 0; i < ChronicleTabs.Length; i++)
            {
                int index = i;
                Button b = ActionKey(ChronicleTabs[i], "chronicle-tab-" + i, () => OpenChronicle(index));
                b.style.color = new Color(.96f, .93f, .8f);
                b.style.marginLeft = b.style.marginRight = 4;
                b.style.opacity = i == tab ? 1f : .7f;
                b.style.backgroundColor = i == tab ? new Color(.24f, .34f, .22f, .96f) : new Color(.11f, .16f, .21f, .92f);
                chronicleTabButtons[i] = b;
                tabs.Add(b);
            }
            commandCard.Add(tabs);

            var scroll = new ScrollView();
            scroll.style.maxHeight = 420;
            scroll.style.minWidth = 640;
            DarkScroller(scroll);
            scroll.RegisterCallback<PointerDownEvent>(e => chroniclePress = Time.unscaledTime, TrickleDown.TrickleDown);
            chronicleBody = new VisualElement { name = "chronicle-body" };
            chronicleBody.style.paddingLeft = chronicleBody.style.paddingRight = 10;
            chronicleBody.style.paddingTop = chronicleBody.style.paddingBottom = 6;
            scroll.Add(chronicleBody);
            commandCard.Add(scroll);
            RefreshChronicle(true);
        }

        // The default scroller is bright grey; tint it to match the slate and gold window.
        private static void DarkScroller(ScrollView scroll)
        {
            var slate = new Color(.09f, .13f, .18f, .95f);
            var gold = new Color(.62f, .50f, .28f, 1f);
            Scroller bar = scroll.verticalScroller;
            bar.style.backgroundColor = slate;
            bar.style.borderLeftWidth = bar.style.borderRightWidth = 0f;
            foreach (VisualElement end in new VisualElement[] { bar.lowButton, bar.highButton })
            {
                end.style.backgroundColor = slate;
                end.style.unityBackgroundImageTintColor = gold;
                end.style.borderLeftWidth = end.style.borderRightWidth = end.style.borderTopWidth = end.style.borderBottomWidth = 0f;
            }
            VisualElement track = bar.slider.Q(className: "unity-base-slider__tracker"), grip = bar.slider.Q(className: "unity-base-slider__dragger");
            if (track != null)
            {
                track.style.backgroundColor = slate;
                track.style.borderLeftWidth = track.style.borderRightWidth = track.style.borderTopWidth = track.style.borderBottomWidth = 0f;
            }
            if (grip != null)
            {
                grip.style.backgroundColor = gold;
                grip.style.borderLeftWidth = grip.style.borderRightWidth = grip.style.borderTopWidth = grip.style.borderBottomWidth = 0f;
            }
        }

        private void RefreshChronicle(bool force)
        {
            string date = ChronicleDate();
            if (chronicleNote.text != date) chronicleNote.text = date;
            // The story changes only with a new entry; people and neighbours are re-read every two seconds.
            // Rows are rebuilt, so never between a press and its release: the button would vanish under the pointer.
            float now = Time.unscaledTime;
            if (!force && (now - chroniclePress < .8f || (chronicleTab != 0 && now - chronicleDrawn < 2f))) return;
            long stamp = chronicleTab == 0 ? NewestEntry() : world.TickCount / 20;
            if (!force && stamp == lastChronicleStamp) return;
            lastChronicleStamp = stamp;
            chronicleDrawn = now;
            chronicleBody.Clear();
            if (chronicleTab == 0) DrawStory();
            else if (chronicleTab == 1) DrawResidents();
            else DrawNeighbours();
        }

        private static Label Line(string text, int size, Color color)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = color;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }
        private static readonly Color Bright = new Color(.95f, .96f, .92f), Soft = new Color(.76f, .84f, .86f), Gold = new Color(1f, .83f, .52f);
        private static VisualElement StoryRow(int index)
        { return EconomyRowBox(index % 2 == 0 ? new Color(.06f, .10f, .14f, .92f) : new Color(.075f, .12f, .165f, .92f)); }

        private void DrawStory()
        {
            var filter = ActionKey(worldStory ? "온 세계 이야기 보는 중  ·  우리나라만 보기" : "우리나라 이야기 보는 중  ·  온 세계 보기", "chronicle-scope", () =>
            {
                worldStory = !worldStory;
                RefreshChronicle(true);
            });
            filter.style.alignSelf = Align.Center;
            filter.style.marginBottom = 6;
            chronicleBody.Add(filter);

            var entries = world.Chronicle.Entries;
            int shown = 0, me = world.PlayerIndex;
            for (int i = entries.Count - 1; i >= 0 && shown < StoryRows; i--)
            {
                ChronicleEntry e = entries[i];
                bool ours = e.nation == me || e.other == me;
                if (!worldStory && !ours) continue;
                if (worldStory && e.weight == 0) continue;
                VisualElement row = StoryRow(shown++);
                row.Add(Line(YearOf(e.tick) + "    " + e.text, e.weight >= 3 ? 16 : 14, e.weight >= 3 ? Gold : e.weight == 0 ? Soft : Bright));
                ChronicleEntry cause = world.Chronicle.Find(e.cause);
                // "Why did this happen": walk the known causes back, nearest first.
                for (int depth = 0; cause != null && depth < 3; depth++, cause = world.Chronicle.Find(cause.cause))
                {
                    Label why = Line((depth == 0 ? "까닭 · " : "그 앞 · ") + YearOf(cause.tick) + "  " + cause.text, 12, Soft);
                    why.style.marginLeft = 16 + depth * 12;
                    why.style.marginTop = 2;
                    row.Add(why);
                }
                chronicleBody.Add(row);
            }
            if (shown == 0) chronicleBody.Add(Line("아직 기록된 일이 없습니다.", 14, Soft));
        }

        private void DrawResidents()
        {
            int shown = 0;
            foreach (Resident r in world.Residents.All)
            {
                if (r.Gone) continue;
                Unit unit = sim.FindUnit(r.unit);
                if (unit == null) continue;
                VisualElement row = StoryRow(shown++);
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                var words = new VisualElement();
                words.style.flexGrow = 1;
                words.style.flexShrink = 1;
                Resident friend = r.friend == 0 ? null : world.Residents.Find(r.friend);
                words.Add(Line(r.name + "    " + ResidentRoll.TraitName(r.Trait) + "  ·  기분 " + MoodWord(r.mood) + "  ·  " + GameText.StateText(sim.Definitions, unit), 15, Bright));
                words.Add(Line("\"" + world.ResidentThought(r.unit) + "\"", 13, Gold));
                words.Add(Line(YearOf(r.arrived) + "부터 함께함  ·  " + LifeWork(r) + (friend == null ? "" : "  ·  가까운 이웃 " + friend.name), 12, Soft));
                row.Add(words);
                int id = r.unit;
                row.Add(ActionKey("찾아가기", "find-resident-" + id, () => FindResident(id)));
                chronicleBody.Add(row);
            }
            if (shown == 0) chronicleBody.Add(Line("지금 왕국에 사는 주민이 없습니다.", 14, Soft));

            bool title = false;
            for (int i = world.Residents.All.Count - 1; i >= 0; i--)
            {
                Resident r = world.Residents.All[i];
                if (!r.Gone) continue;
                if (!title) { title = true; Label head = Line("기억 속의 사람들", 15, Gold); head.style.marginTop = 10; chronicleBody.Add(head); }
                chronicleBody.Add(Line(r.name + "    " + YearOf(r.arrived) + " ~ " + YearOf(r.left) + "  ·  " + r.fate, 13, Soft));
            }
        }

        private static string LifeWork(Resident r)
        {
            int most = Math.Max(r.gathered, Math.Max(r.built, r.farmed));
            if (most < 20) return "아직 손에 익은 일이 없음";
            return "주로 " + (most == r.farmed ? "식량을 돌봄" : most == r.built ? "건물을 지음" : "자원을 모음");
        }

        private void FindResident(int unitId)
        {
            CloseCommand();
            if (ViewMode != PlayCameraMode.TopView) SetPlayView(PlayCameraMode.TopView);
            if (IsCharacterFreeMapOnly) SetCharacterFreeMapOnly(false);
            Vector3 iso;
            Unit unit = sim.FindUnit(unitId);
            if (view.TryGetUnitWorld(unitId, out iso)) rig.CenterOn(iso);
            else if (unit != null) rig.CenterOn(IsoProjection.MapToWorld((float)unit.X, (float)unit.Y));
            nextThought = 0f;
            for (int i = 0; i < world.Residents.All.Count; i++) if (world.Residents.All[i].unit == unitId) thoughtTurn = i;
        }

        private void DrawNeighbours()
        {
            int shown = 0;
            for (int n = 0; n < world.Nations.Count; n++)
            {
                if (n == world.PlayerIndex) continue;
                NationState nation = world.Nations[n];
                VisualElement row = StoryRow(shown++);
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                var face = new Image { sprite = CrownArt.Actor(CrownArt.Race(nation.Race.id) * 6 + (nation.Leader.gender == "f" ? 5 : 4), 0) };
                face.style.width = face.style.height = 48;
                face.style.marginRight = 10;
                row.Add(face);
                var words = new VisualElement();
                words.style.flexGrow = 1;
                words.style.flexShrink = 1;
                string bond = world.Diplomacy.WarBetween(n, world.PlayerIndex) != null ? "우리와 전쟁 중"
                    : world.Diplomacy.Allied(n, world.PlayerIndex) ? "우리의 동맹" : "호감 " + world.Diplomacy.Opinion(n, world.PlayerIndex);
                words.Add(Line(world.NationLabel(n) + "    " + world.NeighborStage(n) + "  ·  주민 " + nation.City.PopulationUsed + "명  ·  " + bond, 15, Bright));
                words.Add(Line(world.NeighborPlan(n) + (world.NeighborLosses(n) > 0 ? "  ·  떠난 주민 " + world.NeighborLosses(n) + "명" : ""), 13, Gold));
                ChronicleEntry latest = null;
                foreach (ChronicleEntry e in world.Chronicle.Entries) if (e.weight > 0 && (e.nation == n || e.other == n)) latest = e;
                if (latest != null) words.Add(Line("최근 · " + YearOf(latest.tick) + "  " + latest.text, 12, Soft));
                row.Add(words);
                int target = n;
                row.Add(ActionKey("만나기", "meet-neighbour-" + n, () => { CloseCommand(); overlay.Audience(target); }));
                chronicleBody.Add(row);
            }
        }

        // The run's own story on the victory and defeat screens.
        private void AddStory(VisualElement parent, int count)
        {
            if (!world.HasLife) return;
            var box = new VisualElement { name = "campaign-story" };
            box.style.maxWidth = 620;
            box.style.marginBottom = 14;
            foreach (ChronicleEntry e in world.Chronicle.Highlights(world.PlayerIndex, count))
                box.Add(Line(YearOf(e.tick) + "    " + e.text, 14, e.weight >= 3 ? Gold : Bright));
            parent.Add(box);
        }
    }
}
