using System;
using System.Collections.Generic;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Ornamental HD-2D modal for R10:
    //  1. 성배 영웅 소환 (은성배 1~3★ / 금성배 2~4★ / 다이아 성배 5★ 확정)
    //  2. 영웅 2명 조합 (성공 +1★ / 실패 -1★)
    //  3. 마린키우기식 영토 확장 (1단계 시작 마을 -> 5단계 대륙 개방)
    //  4. 고난의 시기 주기적 몬스터 습격 & 스테이지 보상 현황
    internal sealed class GrailTribulationModal : IDisposable
    {
        private readonly VisualElement backdrop;
        private readonly Label statusLabel;
        private readonly Label territoryLabel;
        private readonly Label tribulationLabel;
        private readonly Label heroCountLabel;
        private readonly VisualElement heroList;
        private readonly Button btnExpand;
        private readonly Button btnTriggerWave;
        private readonly Button btnFuse,formation,repair;
        private readonly Label fuseStatusLabel;

        private readonly Func<IntegratedWorld> getWorld;
        private readonly Action<string, bool> notify;
        private int selectedPrimaryId;
        private int selectedSacrificeId;

        public bool IsOpen { get { return backdrop.style.display == DisplayStyle.Flex; } }

        public GrailTribulationModal(VisualElement root, Func<IntegratedWorld> getWorld, Action<string, bool> notify)
        {
            this.getWorld = getWorld;
            this.notify = notify;

            backdrop = new VisualElement { name = "grail-modal", focusable = true };
            backdrop.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.F5) Close();
                e.StopPropagation();
            });
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.72f);
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.alignItems = Align.Center;
            backdrop.style.display = DisplayStyle.None;

            var card = new VisualElement();
            card.style.width = 760;
            card.style.maxHeight = 620;
            card.style.paddingLeft = 18;
            card.style.paddingRight = 18;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;
            card.style.backgroundColor = new Color(0.075f, 0.11f, 0.145f, 0.98f);
            var gold = new Color(0.86f, 0.70f, 0.38f, 0.95f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            card.style.borderTopColor = gold;
            card.style.borderBottomColor = gold;
            card.style.borderLeftColor = gold;
            card.style.borderRightColor = gold;
            card.style.borderTopLeftRadius = 6;
            card.style.borderTopRightRadius = 6;
            card.style.borderBottomLeftRadius = 6;
            card.style.borderBottomRightRadius = 6;

            // Header
            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 8;
            var title = new Label("영웅과 본성");
            title.style.fontSize = 18;
            title.style.color = new Color(0.99f, 0.89f, 0.56f);
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            var closeBtn = MakeBtn("닫기 [ESC]", "grail-close", Close);
            header.Add(title);
            formation=MakeBtn("","joint-formation",()=>{
                var team=getWorld().Director.GrailHeroes;
                team.GuardHome=!team.GuardHome;
                statusLabel.text=team.GuardHome?"본성 근처에서 수비합니다.":"출격 부대를 따라갑니다. 습격 시 자동으로 귀환합니다.";
                Refresh();
            });
            repair=MakeBtn("","joint-repair",()=>{
                var w=getWorld(); var d=w.Director;
                if(d.Keep==null) return;
                string message;
                d.Civic.RepairStructure(d.Keep.BuildingId,w.PlayerDirectorLedger,null,d.TickCount,out message);
                statusLabel.text=message;
                Refresh();
            });
            header.Add(formation);
            header.Add(repair);
            header.Add(closeBtn);
            card.Add(header);

            statusLabel = new Label("은성배(1~3★) · 금성배(2~4★) · 다이아 성배(5★ 확정)로 강력한 영웅을 소환하세요.");
            statusLabel.style.fontSize = 13;
            statusLabel.style.color = new Color(0.88f, 0.92f, 0.96f);
            statusLabel.style.marginBottom = 8;
            card.Add(statusLabel);

            // 1. Grail Summon Cards Row
            var grailRow = Row();
            grailRow.style.justifyContent = Justify.SpaceBetween;
            grailRow.style.marginBottom = 10;
            grailRow.Add(MakeGrailCard(
                "은성배 (1~3★)",
                "금화 80 · 목재 20\n확률: 1★ 60% / 2★ 30% / 3★ 10%",
                new Color(0.66f, 0.72f, 0.80f),
                "grail-summon-silver",
                delegate { Summon(GrailTier.Silver); }));
            grailRow.Add(MakeGrailCard(
                "금성배 (2~4★)",
                "금화 180 · 철 15 · 식량 15\n확률: 2★ 50% / 3★ 35% / 4★ 15%",
                new Color(0.96f, 0.78f, 0.30f),
                "grail-summon-gold",
                delegate { Summon(GrailTier.Gold); }));
            grailRow.Add(MakeGrailCard(
                "다이아 성배 (5★ 확정)",
                "금화 420 · 철 40 · 석재 25\n확률: ★★★★★ 100% 확정!",
                new Color(0.42f, 0.90f, 1.0f),
                "grail-summon-diamond",
                delegate { Summon(GrailTier.Diamond); }));
            card.Add(grailRow);

            // 2. Territory Expansion & Tribulation Wave Row
            var worldRow = Row();
            worldRow.style.justifyContent = Justify.SpaceBetween;
            worldRow.style.marginBottom = 10;

            var terrBox = Box(352);
            territoryLabel = new Label();
            territoryLabel.style.fontSize = 13;
            territoryLabel.style.color = new Color(0.92f, 0.96f, 0.88f);
            territoryLabel.style.whiteSpace = WhiteSpace.Normal;
            territoryLabel.style.marginBottom = 6;
            btnExpand = MakeBtn("영토 확장", "territory-expand-btn", ExpandTerritory);
            terrBox.Add(territoryLabel);
            terrBox.Add(btnExpand);

            var tribBox = Box(352);
            tribulationLabel = new Label();
            tribulationLabel.style.fontSize = 13;
            tribulationLabel.style.color = new Color(1f, 0.84f, 0.78f);
            tribulationLabel.style.whiteSpace = WhiteSpace.Normal;
            tribulationLabel.style.marginBottom = 6;
            btnTriggerWave = MakeBtn("지금 습격 시작", "tribulation-trigger-btn", TriggerWave);
            tribBox.Add(tribulationLabel);
            tribBox.Add(btnTriggerWave);

            worldRow.Add(terrBox);
            worldRow.Add(tribBox);
            card.Add(worldRow);

            // 3. Hero Fusion & Roster List
            var fuseRow = Row();
            fuseRow.style.justifyContent = Justify.SpaceBetween;
            fuseRow.style.marginBottom = 6;
            heroCountLabel = new Label("보유 영웅 (0/24)");
            heroCountLabel.style.fontSize = 14;
            heroCountLabel.style.color = new Color(0.99f, 0.89f, 0.56f);
            heroCountLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            fuseStatusLabel = new Label("주 영웅 + 재료 영웅을 선택하세요.");
            fuseStatusLabel.style.fontSize = 12;
            fuseStatusLabel.style.color = new Color(0.84f, 0.88f, 0.92f);
            btnFuse = MakeBtn("영웅 조합 실행", "grail-fuse-btn", FuseSelected);
            fuseRow.Add(heroCountLabel);
            fuseRow.Add(fuseStatusLabel);
            fuseRow.Add(btnFuse);
            card.Add(fuseRow);

            var scroll = new ScrollView();
            scroll.style.height = 185;
            scroll.style.backgroundColor = new Color(0.04f, 0.06f, 0.09f, 0.85f);
            scroll.style.paddingLeft = 6;
            scroll.style.paddingRight = 6;
            scroll.style.paddingTop = 6;
            scroll.style.paddingBottom = 6;
            heroList = new VisualElement();
            scroll.Add(heroList);
            card.Add(scroll);

            backdrop.Add(card);
            root.Add(backdrop);
        }

        public void Open()
        {
            backdrop.style.display = DisplayStyle.Flex;
            backdrop.Focus();
            Refresh();
        }

        public void Close()
        {
            backdrop.style.display = DisplayStyle.None;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        private int drawnRoster = -1;
        private int reportedStage;
        public void Refresh()
        {
            if (!IsOpen) return;
            IntegratedWorld world = getWorld();
            if (world == null || !world.HasDirector) return;
            DirectorWorldCoordinator dir = world.Director;

            // Territory status
            int tier = dir.Territory.CurrentTier;
            string nextInfo = tier >= TerritoryExpansionSystem.MaxTier
                ? "모든 대륙 영토 개방 완료!"
                : ("다음 확장: " + TerritoryExpansionSystem.TierTitle(tier + 1));
            territoryLabel.text = "현재 영토: " + TerritoryExpansionSystem.TierTitle(tier) + " (반경 " + dir.Territory.UnlockedRadius + "칸)\n" + nextInfo;
            btnExpand.SetEnabled(tier < TerritoryExpansionSystem.MaxTier);

            // Tribulation status
            TribulationWaveSystem trib = dir.Tribulation;
            if(trib.HasReport && !trib.LastRaidLost && reportedStage!=trib.HighestClearedStage)
            {
                reportedStage=trib.HighestClearedStage;
                statusLabel.text=reportedStage+"차 습격 격퇴  ·  "+
                    (trib.LastKeepDamage==0?"본성 무피해":"본성 피해 "+trib.LastKeepDamage)+
                    (dir.Keep!=null && dir.Keep.Durability<dir.Keep.MaxDurability
                        ?"  ·  보수 한 번에 내구도 최대 40 회복":"  ·  다음 습격을 준비하세요.");
            }
            string wave=trib.Stage+"차 "+(trib.BossWave?"보스 습격":"습격");
            string mutNote = trib.ActiveMutator != TribulationMutatorKind.None
                ? (" · 변이: " + KingdomProgressionSystem.MutatorName(trib.ActiveMutator))
                : "";
            string progNote = dir.Progression != null
                ? (" · 서약: " + KingdomProgressionSystem.OathName(dir.Progression.Oath) + " · 유물 축복 " + dir.Progression.UnlockedBoonCount + "개")
                : "";
            string report=trib.LastRaidLost
                ? (trib.Stage-1)+"차 패배  ·  창고를 약탈당했습니다. 습격로에 진지를 세우세요."
                : trib.HasReport
                ? trib.HighestClearedStage+"차 격퇴  ·  "+(trib.LastKeepDamage==0?"본성 무피해":"본성 피해 "+trib.LastKeepDamage)
                : "붉은 습격로에 병사를 [진지 방어]로 세우세요. 그냥 두면 적이 뚫고 지나갑니다.";
            tribulationLabel.text=trib.IsWaveActive
                ? wave+mutNote+"  ·  남은 적 "+trib.LivingCount+"기\n이번 본성 피해 "+trib.KeepDamage+"  ·  누적 처치 "+trib.TotalMonstersDefeated+progNote
                : wave+"  ·  "+Mathf.CeilToInt((float)trib.CountdownSeconds)+"초 후  ·  적 "+trib.WaveSize+"기\n"+report+progNote;
            btnTriggerWave.SetEnabled(!trib.IsWaveActive);
            formation.text=dir.GrailHeroes.GuardHome?"본성 사수  ›  동행 전환":"부대 동행  ›  사수 전환";
            var keep=dir.Keep;
            repair.text=keep==null?"본성":("본성 "+keep.Durability+"/"+keep.MaxDurability+" · 보수 "+dir.Rules.RepairWoodCost+" 목재");
            repair.SetEnabled(keep!=null && keep.Durability<keep.MaxDurability);

            // Heroes & fusion
            IList<GrailHeroUnit> heroes = dir.GrailHeroes.Heroes;
            heroCountLabel.text = "보유 영웅 (" + heroes.Count + "/" + GrailHeroSystem.MaxHeroes + ")";
            GrailHeroUnit p = dir.GrailHeroes.Find(selectedPrimaryId);
            GrailHeroUnit s = dir.GrailHeroes.Find(selectedSacrificeId);
            if (p == null) selectedPrimaryId = 0;
            if (s == null || s.Id == selectedPrimaryId) selectedSacrificeId = 0;

            if (p != null && s != null)
            {
                int chance = GrailHeroSystem.FusionSuccessChancePercent(p.StarGrade);
                fuseStatusLabel.text = "[" + p.Name + " " + p.StarBadge + "] + [" + s.Name + " " + s.StarBadge + "] · 성공률 " + chance + "% (실패 시 -1★)";
                btnFuse.SetEnabled(p.StarGrade < 5);
            }
            else
            {
                fuseStatusLabel.text = "서로 다른 영웅 2명([주 영웅] · [재료])을 선택하세요.";
                btnFuse.SetEnabled(false);
            }

            int stamp = selectedPrimaryId * 397 ^ selectedSacrificeId;
            for (int index=0; index<heroes.Count; index++)
            {
                var member = heroes[index];
                stamp = unchecked(stamp * 31 + member.Id * 997 + member.StarGrade * 13 + member.Hp + (member.Recovery>0?10000:0));
            }
            if (stamp == drawnRoster) return;
            drawnRoster = stamp;
            heroList.Clear();
            if (heroes.Count == 0)
            {
                var empty = new Label("아직 소환된 성배 영웅이 없습니다. 위 은성배 · 금성배 · 다이아 성배에서 영웅을 소환해 보세요!");
                empty.style.color = new Color(0.70f, 0.76f, 0.82f);
                empty.style.fontSize = 13;
                empty.style.paddingTop = 14;
                empty.style.unityTextAlign = TextAnchor.MiddleCenter;
                heroList.Add(empty);
                return;
            }

            for (int i = 0; i < heroes.Count; i++)
            {
                GrailHeroUnit h = heroes[i];
                var row = Row();
                row.style.justifyContent = Justify.SpaceBetween;
                row.style.paddingLeft = 8;
                row.style.paddingRight = 8;
                row.style.paddingTop = 4;
                row.style.paddingBottom = 4;
                row.style.marginBottom = 4;
                row.style.backgroundColor = h.Id == selectedPrimaryId
                    ? new Color(0.18f, 0.28f, 0.16f, 0.95f)
                    : (h.Id == selectedSacrificeId ? new Color(0.32f, 0.16f, 0.16f, 0.95f) : new Color(0.09f, 0.13f, 0.18f, 0.95f));

                var info = new Label(h.StarBadge + "  " + h.Name + "    " + (h.Recovery>0?"본성에서 회복 중":h.Discipline) + "\n공격 " + h.Attack + "   방어 " + h.Defense + "   체력 " + h.Hp + "/" + h.MaxHp);
                info.style.fontSize = 15;
                info.style.color = h.StarGrade >= 5 ? new Color(0.45f, 0.95f, 1f) : (h.StarGrade >= 3 ? new Color(1f, 0.86f, 0.36f) : Color.white);
                info.style.unityTextAlign = TextAnchor.MiddleLeft;

                var btns = Row();
                int hid = h.Id;
                var bPrimary = MakeBtn(hid == selectedPrimaryId ? "주 영웅 ✓" : "주 영웅", null, delegate { selectedPrimaryId = hid; if (selectedSacrificeId == hid) selectedSacrificeId = 0; Refresh(); });
                var bSac = MakeBtn(hid == selectedSacrificeId ? "재료 ✓" : "재료", null, delegate { selectedSacrificeId = hid; if (selectedPrimaryId == hid) selectedPrimaryId = 0; Refresh(); });
                bPrimary.style.marginRight = 4;
                btns.Add(bPrimary);
                btns.Add(bSac);
                var portrait = new Image { sprite = CrownArt.Hero(h.ArchetypeId) };
                portrait.style.width = portrait.style.height = 40;
                row.Add(portrait);
                row.Add(info);
                row.Add(btns);
                heroList.Add(row);
            }
        }

        private void Summon(GrailTier tier)
        {
            IntegratedWorld world = getWorld();
            if (world == null || !world.HasDirector) return;
            GrailHeroUnit hero;
            string msg;
            bool ok = world.Director.GrailHeroes.TrySummon(tier, world.Director.Hero.CastleCell, world.PlayerDirectorLedger, world.Director.Rng, null, world.Director.TickCount, out hero, out msg);
            statusLabel.text = msg;
            if (notify != null) notify(msg, !ok);
            Refresh();
        }

        private void FuseSelected()
        {
            IntegratedWorld world = getWorld();
            if (world == null || !world.HasDirector || selectedPrimaryId == 0 || selectedSacrificeId == 0) return;
            bool ok;
            string msg;
            bool executed = world.Director.GrailHeroes.TryFuse(selectedPrimaryId, selectedSacrificeId, world.Director.Rng, null, world.Director.TickCount, out ok, out msg);
            if (executed) selectedSacrificeId = 0;
            statusLabel.text = msg;
            if (notify != null) notify(msg, !executed || !ok);
            Refresh();
        }

        private void ExpandTerritory()
        {
            IntegratedWorld world = getWorld();
            if (world == null || !world.HasDirector) return;
            string msg;
            bool ok = world.Director.Territory.TryExpand(world.PlayerDirectorLedger, world.Director.Hero.CastleCell, null, world.Director.TickCount, out msg);
            statusLabel.text = msg;
            if (notify != null) notify(msg, !ok);
            Refresh();
        }

        private void TriggerWave()
        {
            IntegratedWorld world = getWorld();
            if (world == null || !world.HasDirector) return;
            world.Director.Tribulation.TriggerWaveNow(
                world.Director.Hero.CastleCell,
                world.Player.City.Map.Width,
                world.Player.City.Map.Height,
                world.Director.Rng,
                null,
                world.Director.TickCount);
            string msg = "[고난의 시기 제" + world.Director.Tribulation.Stage + "기] 몬스터 습격이 시작되었습니다!";
            statusLabel.text = msg;
            if (notify != null) notify(msg, true);
            Refresh();
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static VisualElement Box(float width)
        {
            var b = new VisualElement();
            b.style.width = width;
            b.style.paddingLeft = 10;
            b.style.paddingRight = 10;
            b.style.paddingTop = 8;
            b.style.paddingBottom = 8;
            b.style.backgroundColor = new Color(0.05f, 0.08f, 0.11f, 0.92f);
            b.style.borderTopWidth = 1;
            b.style.borderBottomWidth = 1;
            b.style.borderLeftWidth = 1;
            b.style.borderRightWidth = 1;
            b.style.borderTopColor = new Color(0.76f, 0.62f, 0.36f, 0.55f);
            b.style.borderBottomColor = new Color(0.76f, 0.62f, 0.36f, 0.55f);
            b.style.borderLeftColor = new Color(0.76f, 0.62f, 0.36f, 0.55f);
            b.style.borderRightColor = new Color(0.76f, 0.62f, 0.36f, 0.55f);
            return b;
        }

        private static VisualElement MakeGrailCard(string titleText, string descText, Color accent, string btnName, Action onClick)
        {
            var c = Box(232);
            c.style.borderTopColor = accent;
            c.style.borderTopWidth = 3;
            var t = new Label(titleText);
            t.style.fontSize = 15;
            t.style.color = accent;
            t.style.unityFontStyleAndWeight = FontStyle.Bold;
            t.style.marginBottom = 4;
            var d = new Label(descText);
            d.style.fontSize = 12;
            d.style.color = new Color(0.86f, 0.89f, 0.92f);
            d.style.whiteSpace = WhiteSpace.Normal;
            d.style.marginBottom = 8;
            var btn = MakeBtn("소환하기", btnName, onClick);
            btn.style.backgroundColor = new Color(accent.r * 0.28f, accent.g * 0.28f, accent.b * 0.28f, 0.95f);
            btn.style.borderTopColor = accent;
            btn.style.borderBottomColor = accent;
            btn.style.borderLeftColor = accent;
            btn.style.borderRightColor = accent;
            c.Add(t);
            c.Add(d);
            c.Add(btn);
            return c;
        }

        private static Button MakeBtn(string text, string name, Action onClick)
        {
            var b = new Button(onClick) { text = text };
            if (!string.IsNullOrEmpty(name)) b.name = name;
            b.style.paddingLeft = 10;
            b.style.paddingRight = 10;
            b.style.paddingTop = 4;
            b.style.paddingBottom = 4;
            b.style.fontSize = 12;
            b.style.color = new Color(0.98f, 0.92f, 0.74f);
            b.style.backgroundColor = new Color(0.14f, 0.19f, 0.25f, 0.96f);
            b.style.borderTopWidth = 1;
            b.style.borderBottomWidth = 1;
            b.style.borderLeftWidth = 1;
            b.style.borderRightWidth = 1;
            b.style.borderTopColor = new Color(0.82f, 0.66f, 0.36f, 0.8f);
            b.style.borderBottomColor = new Color(0.82f, 0.66f, 0.36f, 0.8f);
            b.style.borderLeftColor = new Color(0.82f, 0.66f, 0.36f, 0.8f);
            b.style.borderRightColor = new Color(0.82f, 0.66f, 0.36f, 0.8f);
            return b;
        }

        public void Dispose()
        {
            if (backdrop.parent != null) backdrop.parent.Remove(backdrop);
        }
    }
}
