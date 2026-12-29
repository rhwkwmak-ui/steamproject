using System;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private VisualElement commandStrip, commandCurtain, commandCard, tradeBody;
        private Button armyButton;
        private Label commandMessage, commandWallet;
        private bool showArmy;
        private int tradeNation, pendingSale = -1;
        private bool CommandOpen { get { return commandCurtain != null && commandCurtain.style.display.value == DisplayStyle.Flex; } }

        private static Image ArtIcon(int id, int size)
        {
            var img = new Image { sprite = CrownArt.Command(id), pickingMode = PickingMode.Ignore };
            img.style.width = size;
            img.style.height = size;
            return img;
        }

        private static Label Caption(string text, int size, bool gold = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = gold ? new Color(1,.83f,.52f) : new Color(.94f,.96f,.92f);
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            return label;
        }

        private static Button ActionKey(string text,string id,Action action)
        {
            var button = new Button(action) { name = id, text = text };
            button.AddToClassList("realm-key");
            return button;
        }

        private Button Command(int icon,string label,string tip,string id,Action action)
        {
            var b = new Button(() => { hud.SetMenuOpen(false); action(); }) { name=id, tooltip=tip };
            b.AddToClassList("realm-command");
            b.Add(ArtIcon(icon,40));
            b.Add(Caption(label,15));
            commandStrip.Add(b);
            return b;
        }

        private VisualElement defeat;
        private void ShowFallen()
        {
            if(defeat!=null) return;
            defeat=new VisualElement {name="fallen-keep"};
            defeat.style.position=Position.Absolute;
            defeat.style.top=defeat.style.bottom=defeat.style.left=defeat.style.right=0;
            defeat.style.backgroundColor=new Color(.04f,.065f,.09f,.94f);
            defeat.style.alignItems=Align.Center;
            defeat.style.justifyContent=Justify.Center;
            defeat.Add(Caption("본성이 함락되었습니다",32,true));
            var summary=Caption("제"+world.Director.Tribulation.Stage+"차 습격   ·   처치한 몬스터 "+world.Director.Tribulation.TotalMonstersDefeated+"마리",18);
            summary.style.marginTop=summary.style.marginBottom=22;
            defeat.Add(summary);
            AddStory(defeat, 6);
            defeat.Add(ActionKey("같은 지도자로 다시 시작","joint-restart",()=>NewSession(world.PlayerIndex)));
            var restore=ActionKey("저장한 게임 불러오기","joint-load",()=>{
                try{ LoadSession(); } catch(Exception){summary.text="불러올 수 있는 저장 파일이 없습니다.";}
            });
            defeat.Add(restore);
            hud.Root.Add(defeat);
        }

        private void InitializeCommands()
        {
            hud.OpenEconomy = () =>
            {
                if (CommandOpen && ledgerTab >= 0) { CloseCommand(); return; }
                if (VictoryOpen || (grailModal != null && grailModal.IsOpen) || (overlay != null && overlay.IsOpen)
                    || (atlas != null && atlas.IsOpen) || (settingsModal != null && settingsModal.IsOpen)
                    || (codexPanel != null && codexPanel.IsOpen))
                    return;
                OpenEconomy(0);
            };
            var root = hud.Root;
            var bar = root.Q("realm-actions-bar");
            // Keep existing keyboard and controller bindings. The single entry strip owns the pointer shortcuts.
            foreach (var b in bar.Query<Button>().ToList())
                if (b.name == "open-buildings-tab" || b.name == "open-tech-tab" ||
                    b.name == "open-grail-modal" || b.text == "정치 · 국제경제")
                    b.style.display = DisplayStyle.None;
            root.Q("build-panel").style.display = DisplayStyle.None;
            viewHelp.style.display = DisplayStyle.None;
            commandStrip = new VisualElement { name="realm-commands" };
            PrototypeHud.ApplyNineSlice(commandStrip,Resources.Load<Texture2D>("CrownFrame"),21);
            root.Insert(root.IndexOf(root.Q("game-menu-popup")),commandStrip);
            Command(0,"건설","시설을 고르고 빈 땅에 배치 [F2]","realm-build",()=>ToggleCodex("buildings"));
            Command(1,"교역","이웃 나라와 자원 교환 · 국제 시장","realm-trade",()=>OpenCommand(false));
            Command(2,"기술","생산과 군사 기술 연구 [F3]","realm-tech",()=>ToggleCodex("tech"));
            Command(3,"외교","지도자와 협상 · 동맹 · 조약","realm-diplomacy",()=>overlay.Open("diplomacy"));
            Command(4,"영웅","성배 소환과 조합 · 고난의 시기 [F5]","realm-grail",()=>grailModal.Open());
            Command(5,"축복","축복 제단에서 전술 유닛을 최대 세 명 소환","realm-patron",()=>OpenCommand(true));
            armyButton = Command(6,"군사","병영 건설 · 공격 구역 · 부대 지휘","realm-army",()=>
            {
                if (ViewMode != PlayCameraMode.TopView) SetPlayView(PlayCameraMode.TopView);
                if (IsCharacterFreeMapOnly) SetCharacterFreeMapOnly(false);
                showArmy = !showArmy;
                if (showArmy) councilOpen = false;
            });
            commandCurtain = new VisualElement { name="command-curtain",focusable=true };
            commandCurtain.style.display = DisplayStyle.None;
            commandCard = new VisualElement { name="command-card" };
            PrototypeHud.ApplyNineSlice(commandCard,Resources.Load<Texture2D>("CrownFrame"),21);
            commandCurtain.Add(commandCard);
            commandCurtain.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode==KeyCode.Escape || (e.keyCode==KeyCode.F6 && chronicleTab>=0)) CloseCommand(); e.StopPropagation(); });
            commandCurtain.RegisterCallback<ClickEvent>(e=>{if(e.target==commandCurtain)CloseCommand();});
            root.Add(commandCurtain);
        }

        private void CloseCommand()
        {
            ledgerTab=-1;
            chronicleTab=-1;
            economyBody=null;
            updateMinisters=null;
            economyScroll=null;
            commandCurtain.style.display = DisplayStyle.None;
            hud.Root.Q("world-input")?.Focus();
            pendingSale = -1;
        }

        private void OpenCommand(bool blessing)
        {
            ledgerTab=-1;
            chronicleTab=-1;
            economyBody=null;
            updateMinisters=null;
            economyScroll=null;
            input.OnFocusLost();
            commandCard.Clear();
            commandCurtain.style.display = DisplayStyle.Flex;
            commandCurtain.Focus();
            var header = new VisualElement();
            header.AddToClassList("command-heading");
            header.Add(ArtIcon(blessing?5:1,46));
            header.Add(Caption(blessing?"축복 제단":"교역소",23,true));
            commandWallet = Caption("",15);
            commandWallet.style.flexGrow = 1;
            header.Add(commandWallet);
            header.Add(ActionKey("닫기  Esc","command-close",CloseCommand));
            commandCard.Add(header);
            tradeBody = new VisualElement();
            commandCard.Add(tradeBody);
            commandMessage = Caption(blessing?"각 전술 유닛은 한 명씩만 소환할 수 있습니다.":"나라를 고른 뒤 원하는 조건을 누르면 거래를 요청합니다.",15,true);
            commandMessage.style.whiteSpace = WhiteSpace.Normal;
            commandMessage.style.marginTop = 12;
            commandCard.Add(commandMessage);
            if (blessing) DrawPatrons();
            else { tradeNation=(world.PlayerIndex+1)%world.Nations.Count; DrawTrade(); }
            UpdateWallet();
        }

        private void UpdateWallet()
        {
            var s=world.Player.City.Stock;
            commandWallet.text="금화  "+s.Amount("gold")+"     식량  "+s.Amount("food")+"     철  "+s.Amount("iron");
        }

        private void DrawPatrons()
        {
            tradeBody.Clear();
            tradeBody.Add(Caption("전술 유닛   "+world.PatronCount+" / 3      ·      소환 100 금화      ·      판매 60 금화",16));
            var grid=new VisualElement();
            grid.AddToClassList("patron-grid");
            for (int i=0;i<6;i++)
            {
                Patron p=(Patron)i;
                bool owned=world.HasPatron(p);
                var tile=new VisualElement();
                tile.AddToClassList("patron-tile");
                tile.EnableInClassList("bound",owned);
                tile.Add(ArtIcon(8+i,54));
                tile.Add(Caption(IntegratedWorld.PatronName(p),18,true));
                tile.Add(Caption(IntegratedWorld.PatronEffect(p),15));
                var action=ActionKey(owned ? (pendingSale==i?"판매 확정  +60":"활동 중  ·  판매") : world.PatronCount==3?"자리 없음":"소환  100","patron-"+i,()=>
                {
                    if (owned && pendingSale!=(int)p)
                    {
                        pendingSale=(int)p;
                        commandMessage.text=IntegratedWorld.PatronName(p)+"의 효과가 사라집니다. 판매하려면 다시 누르세요.";
                    }
                    else
                    {
                        string result;
                        world.ChangePatron(p,owned,out result);
                        pendingSale=-1;
                        commandMessage.text=result;
                    }
                    UpdateWallet();
                    DrawPatrons();
                });
                action.SetEnabled(owned || world.PatronCount<3);
                tile.Add(action);
                grid.Add(tile);
            }
            tradeBody.Add(grid);
        }

        private void NextPartner(int delta)
        {
            do {tradeNation=(tradeNation+delta+world.Nations.Count)%world.Nations.Count;}
            while(tradeNation==world.PlayerIndex);
            commandMessage.text="선택한 나라와 직접 거래합니다.";
            DrawTrade();
        }

        private void DrawTrade()
        {
            tradeBody.Clear();
            var n=world.Nations[tradeNation];
            var row=new VisualElement();
            row.AddToClassList("command-heading");
            row.Add(ActionKey("‹   이전","previous-partner",()=>NextPartner(-1)));
            var face=new Image {sprite=CrownArt.Actor(CrownArt.Race(n.Race.id)*6+(n.Leader.gender=="f"?5:4),0)};
            face.style.width=72; face.style.height=72; row.Add(face);
            var title=Caption(n.Race.name+"  ·  "+world.CourtName(tradeNation)+"    호감 "+world.Diplomacy.Opinion(tradeNation,world.PlayerIndex),18,true);
            title.style.flexGrow=1;
            row.Add(title);
            row.Add(ActionKey("다음   ›","next-partner",()=>NextPartner(1)));
            tradeBody.Add(row);
            var memLine = Caption("기억 · 태도: " + world.LeaderMemorySummary(tradeNation), 14, false);
            memLine.name = "trade-leader-memory";
            memLine.style.marginTop = 2;
            memLine.style.marginBottom = 8;
            memLine.style.color = new Color(0.86f, 0.93f, 0.96f);
            tradeBody.Add(memLine);
            Order("식량 20 주고   →   금화 10 받기","food",20,"gold",10);
            Order("식량 20 주고   →   철 5 받기","food",20,"iron",5);
            Order("금화 20 주고   →   식량 20 받기","gold",20,"food",20);
            tradeBody.Add(ActionKey("국제 주식시장 열기","trade-market",()=>{CloseCommand();overlay.Open("market");}));
        }

        private void Order(string label,string give,int amount,string take,int count)
        {
            tradeBody.Add(ActionKey(label,"trade-"+give+"-"+take,()=>
            {
                string result;
                bool ok=world.Trade(world.Nations[tradeNation].Leader.id,give,amount,take,count,out result);
                DrawTrade();
                UpdateWallet();
                commandMessage.text=ok?"교역 성사  ·  "+label:result;
            }));
        }

        private void UpdateCommands()
        {
            if (CommandOpen && ledgerTab>=0) RefreshEconomy(false);
            else if (CommandOpen && chronicleTab>=0) RefreshChronicle(false);
            else if (CommandOpen && Time.frameCount % 10 == 0) UpdateWallet();
            bool hidden=IsAnyModalOpen || IsCharacterFreeMapOnly;
            commandStrip.style.display=hidden?DisplayStyle.None:DisplayStyle.Flex;
            if (hidden) return;
            bool selected = input.Selection.Building!=0 || input.Selection.Node!=0 || input.Selection.Units.Count>0
                || view.SelectedCombatUnitId!=0 || view.SelectedSquadIds.Count>0 || councilOpen;
            commandStrip.EnableInClassList("shifted",selected);
            bool combat=showArmy || view.SelectedCombatUnitId!=0 || view.SelectedSquadIds.Count>0 || pendingTacticalTool!=PendingTacticalTool.None;
            armyButton.EnableInClassList("chosen",combat && ViewMode==PlayCameraMode.TopView);
            directorHud.ExpandOrders = combat || ViewMode==PlayCameraMode.HeroFollow;
        }
    }
}
