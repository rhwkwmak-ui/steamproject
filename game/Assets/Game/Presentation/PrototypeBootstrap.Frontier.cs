using LivingNation.Core;
using LivingNation.Core.Sim;
using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private VisualElement chapter;
        private Label chapterText;
        private Button chapterTitle, chapterAction, chapterExplore;
        private string firstFarm;
        private bool chapterFolded;
        private FrontierEnding displayedEnding;

        private void InitializeFrontierChapter()
        {
            if (!world.HasDirector) return;
            foreach (FoodRecipe recipe in world.Definition.recipes)
                if (recipe.race == world.Player.Race.id) { firstFarm = recipe.building; break; }
            chapter = new VisualElement { name = "frontier-chapter" };
            chapter.style.position = Position.Absolute;
            chapter.style.left = 10;
            chapter.style.top = 146;
            chapter.style.width = 242;
            chapter.style.paddingLeft = chapter.style.paddingRight = 8;
            chapter.style.paddingBottom = 6;
            chapter.style.backgroundColor = new Color(.13f, .10f, .08f, .95f);
            chapterTitle = new Button(() => { chapterFolded = !chapterFolded; RefreshFrontierChapter(); }) { name = "chapter-title" };
            chapterText = new Label { name = "chapter-description" };
            chapterText.style.color = new Color(1f, .94f, .81f);
            chapterText.style.whiteSpace = WhiteSpace.Normal;
            chapterText.style.paddingTop = chapterText.style.paddingBottom = 5;
            chapterAction = new Button(ChapterAction) { name = "chapter-action" };
            chapterExplore = new Button(ExploreFrontier) { name = "chapter-explore" };
            chapterTitle.style.color = new Color(1f, .90f, .66f);
            chapterTitle.style.backgroundColor = new Color(.28f, .19f, .12f);
            chapterTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            foreach (Button action in new[] { chapterAction, chapterExplore })
            {
                action.style.color = new Color(.17f, .11f, .07f);
                action.style.backgroundColor = new Color(.92f, .83f, .65f);
            }
            chapter.Add(chapterTitle);
            chapter.Add(chapterText);
            chapter.Add(chapterAction);
            chapter.Add(chapterExplore);
            hud.Root.Insert(hud.Root.IndexOf(hud.Root.Q("game-menu-popup")), chapter);
        }

        private void ChapterAction()
        {
            if (world.Director.Ending != FrontierEnding.None) { hud.SetMenuOpen(true); return; }
            if (!world.HasFrontierFarm() && firstFarm != null)
            {
                SetPlayView(PlayCameraMode.TopView);
                input.BeginPlacement(firstFarm);
                hud.ShowNotice("밝게 표시되는 빈 땅을 클릭해 건설하세요.", false, Time.unscaledTime);
                return;
            }
            SetPlayView(PlayCameraMode.TopView);
            SelectAllFriendlySoldiers();
            if (squadCommandScratch.Count == 0)
            {
                hud.ShowNotice("탑뷰 하단의 병사 소집으로 병력을 준비하세요.", true, Time.unscaledTime);
                return;
            }
            if (world.Director.Tactical.Zones.Count == 0)
            {
                hud.ShowNotice("이 지도에는 점령지가 없습니다. 탐험지를 완료하세요.", true, Time.unscaledTime);
                return;
            }
            var zone = world.Director.Tactical.Zones[0];
            int sent = world.Director.Tactical.IssueCaptureZone(world.PlayerIndex, squadCommandScratch, zone.Center, zone.Radius, null, world.TickCount);
            ReportFieldOrder(zone.Name + " 점령", zone.Center, sent);
        }

        private FieldLandmarkState FrontierRuin()
        {
            foreach (var site in world.Director.Hero.Landmarks)
                if (site.Def.Kind == LandmarkKind.AncientRuin) return site;
            return null;
        }

        private void ExploreFrontier()
        {
            if (world.Director.Ending != FrontierEnding.None)
            {
                chapterFolded = true;
                RefreshFrontierChapter();
                return;
            }
            var site = FrontierRuin();
            if (site == null || site.Cleared || sim.LeaderHero == null) return;
            SetPlayView(PlayCameraMode.HeroFollow);
            if (world.Director.Hero.Cell.DistanceSquared(site.Cell) <= 16)
            {
                string message;
                bool ok = world.Director.Hero.InteractLandmark(site.Id, world.PlayerDirectorLedger, null, world.Director.TickCount, out message);
                hud.ShowNotice(message, !ok, Time.unscaledTime);
            }
            else
            {
                var result = sim.MoveUnits(new[] { sim.LeaderHero.Id }, new Cell(site.Cell.X, site.Cell.Y));
                hud.ShowNotice(result.Success ? "유적으로 이동합니다. 가까이 도착하면 발굴하세요." : GameText.Error(sim.Definitions, result), !result.Success, Time.unscaledTime);
            }
        }

        private void RefreshFrontierChapter()
        {
            if (chapter == null) return;
            chapter.style.display = overlay.IsOpen || atlas.IsOpen ? DisplayStyle.None : DisplayStyle.Flex;
            var ending = world.Director.Ending;
            if (ending != displayedEnding) { chapterFolded = false; displayedEnding = ending; }
            bool done = ending != FrontierEnding.None;
            chapterTitle.text = (done ? "변경 개척 · 데모 완주" : "데모 목표 · 변경 개척") + (chapterFolded ? "  ▸" : "  ▾");
            chapterText.style.display = chapterAction.style.display = chapterExplore.style.display = chapterFolded ? DisplayStyle.None : DisplayStyle.Flex;
            if (chapterFolded) return;
            if (done)
            {
                chapterText.text = ending == FrontierEnding.Expedition
                    ? "첫 수확을 기다리는 성에 탐험대가 돌아왔습니다. 변경의 첫 장을 마쳤습니다."
                    : "식량을 댈 마을과 변경을 지킬 주둔지가 생겼습니다. 변경의 첫 장을 마쳤습니다.";
                chapterAction.text = "다른 지도자로 새 게임";
                chapterExplore.text = "이 나라 계속 운영";
                chapterExplore.SetEnabled(true);
                return;
            }
            bool farm = world.HasFrontierFarm();
            bool frontier = false;
            foreach (var site in world.Director.Hero.Landmarks) frontier |= site.Cleared;
            foreach (var zone in world.Director.Tactical.Zones) frontier |= zone.OwnerFaction == world.PlayerIndex;
            chapterText.text = (farm ? "✓" : "□") + " 식량 시설 한 곳 완공\n" +
                (frontier ? "✓" : "□") + " 탐험지 한 곳 완료 또는 요충지 점령";
            chapterAction.text = farm ? "전군을 서북 광맥으로 보내기" : "식량 시설 배치";
            var ruin = FrontierRuin();
            chapterExplore.SetEnabled(ruin != null && !ruin.Cleared);
            chapterExplore.text = ruin != null && ruin.Cleared ? "유적 발굴 완료" :
                ruin != null && world.Director.Hero.Cell.DistanceSquared(ruin.Cell) <= 16 ? "유적 발굴" : "주인공을 유적으로 보내기";
        }
    }
}
