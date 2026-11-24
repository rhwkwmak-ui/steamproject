using System;
using System.Collections.Generic;
using System.Text;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed class PriceChart : VisualElement
    {
        private CompanyState company;
        public PriceChart(){style.height=150;style.minWidth=240;style.backgroundColor=new Color(0.04f,0.09f,0.12f);generateVisualContent+=Draw;}
        public void SetCompany(CompanyState value){company=value;MarkDirtyRepaint();}
        private void Draw(MeshGenerationContext context)
        {
            if(company==null||company.History.Count<2)return;
            var h=company.History;int min=h[0],max=h[0];foreach(int p in h){min=Math.Min(min,p);max=Math.Max(max,p);}float range=Math.Max(2,max-min);
            var painter=context.painter2D;painter.lineWidth=2;painter.strokeColor=new Color(0.5f,0.94f,0.76f);painter.BeginPath();
            for(int i=0;i<h.Count;i++){var point=new Vector2(10+(contentRect.width-20)*i/(h.Count-1),contentRect.height-12-(h[i]-min+1)/ (range+2)*(contentRect.height-24));if(i==0)painter.MoveTo(point);else painter.LineTo(point);}painter.Stroke();
        }
    }
    // UI contains no economy rules. Every button invokes a validated world command.
    internal sealed class IntegratedOverlay
    {
        private readonly IntegratedWorld world;
        private readonly VisualElement root,toolbar,backdrop,body,actionBar;
        private readonly Action save,load;
        private readonly Action<int> restart;
        private readonly Func<int> selectedBuilding;
        private readonly Label message,cityStats,detail,confirmation;
        private readonly DropdownField leaders,companies;
        private readonly IntegerField quantity;
        private readonly PriceChart chart;
        private readonly List<string> leaderIds=new List<string>(),companyIds=new List<string>();
        private Action pending;
        private string tab="diplomacy";
        private bool visible;
        private string laborNotice;
        private float laborNoticeUntil;
        private readonly Label finance;
        private readonly Label chartCaption;
        private readonly Dictionary<string,Texture2D> portraits = new Dictionary<string,Texture2D>();
        private readonly VisualElement portrait;
        public IntegratedOverlay(VisualElement root,IntegratedWorld world,Func<int> selectedBuilding,Action save,Action load,Action<int> restart)
        {
            this.root=root;this.world=world;this.save=save;this.load=load;this.restart=restart;this.selectedBuilding=selectedBuilding;
            toolbar=Row();toolbar.name="integrated-toolbar";toolbar.style.position=Position.Absolute;toolbar.style.left=8;toolbar.style.right=8;toolbar.style.top=60;toolbar.style.backgroundColor=new Color(0.13f,0.22f,0.21f,0.98f);toolbar.style.paddingLeft=8;toolbar.style.paddingRight=8;
            cityStats=Text("");cityStats.style.flexGrow=1;toolbar.Add(cityStats);
            toolbar.Add(Button("배정 +1",()=>Worker(1)));toolbar.Add(Button("회수 -1",()=>Worker(-1)));
            toolbar.Add(Button("정치 · 국제경제",()=>Open("diplomacy")));toolbar.Add(Button("저장",()=>Run(save)));toolbar.Add(Button("불러오기",()=>Confirm("현재 진행 대신 저장된 세계를 불러올까요?",()=>Run(load))));
            var choices=new List<string>();foreach(var n in world.Nations)choices.Add(n.Race.name+" · "+n.Leader.name);
            var nationChoice=new DropdownField(choices,world.PlayerIndex);nationChoice.style.width=175;toolbar.Add(nationChoice);
            toolbar.Add(Button("새 실험",()=>Confirm("현재 진행을 새 실험으로 교체할까요? 저장 후 진행하세요.",()=>restart(nationChoice.index))));root.Add(toolbar);
            backdrop=new VisualElement{name="politics-modal",focusable=true};backdrop.style.position=Position.Absolute;backdrop.style.left=0;backdrop.style.right=0;backdrop.style.top=0;backdrop.style.bottom=0;backdrop.style.backgroundColor=new Color(0.02f,0.04f,0.07f,0.78f);backdrop.style.display=DisplayStyle.None;
            backdrop.RegisterCallback<KeyDownEvent>(e=>{if(e.keyCode==KeyCode.Escape)Close();e.StopPropagation();});
            var window=new VisualElement();window.style.position=Position.Absolute;window.style.left=70;window.style.right=70;window.style.top=70;window.style.bottom=70;window.style.backgroundColor=new Color(0.10f,0.16f,0.19f);window.style.paddingTop=12;window.style.paddingBottom=12;window.style.paddingLeft=18;window.style.paddingRight=18;
            var nav=Row();var title=Text("세계 집무실 · 국제 상인 길드",20);title.style.flexGrow=1;nav.Add(title);nav.Add(Button("지도자·협상",()=>Switch("diplomacy")));nav.Add(Button("국제 주식시장",()=>Switch("market")));nav.Add(Button("세계 정세",()=>Switch("news")));nav.Add(Button("닫기 (Esc)",Close));window.Add(nav);
            message=Text("선택지 기반 협상 · 가상 기업 시장 · 모든 변화는 같은 게임 시간에 진행됩니다.");window.Add(message);
            var leaderNames=new List<string>();foreach(var r in world.Relationships){var n=world.Nation(r.Other);leaderIds.Add(r.Other);leaderNames.Add(n.Race.name+" · "+n.Leader.name+" ("+Personality(n.Leader.personality)+")");}
            leaders=new DropdownField("대화 상대",leaderNames,0);leaders.RegisterValueChangedCallback(e=>{pending=null;Refresh();});window.Add(leaders);
            var companyNames=new List<string>();foreach(var c in world.Companies){companyIds.Add(c.Definition.id);companyNames.Add(c.Definition.name);}
            companies=new DropdownField("가상 기업",companyNames,0);companies.RegisterValueChangedCallback(e=>{pending=null;Refresh();});window.Add(companies);
            portrait=new VisualElement();portrait.style.width=72;portrait.style.height=72;window.Add(portrait);
            body=new ScrollView();body.style.flexGrow=1;window.Add(body);detail=Text("");body.Add(detail);chart=new PriceChart();body.Add(chart);chartCaption=Text("");body.Add(chartCaption);finance=Text("");body.Add(finance);
            quantity=new IntegerField("주식 수량"){value=1};window.Add(quantity);
            actionBar=Row();window.Add(actionBar);
            confirmation=Text("");confirmation.style.color=new Color(1f,0.85f,0.4f);window.Add(confirmation);
            var confirmRow=Row();confirmRow.Add(Button("확인 · 실행",()=>{var action=pending;pending=null;confirmation.text="";if(action!=null)action();Refresh();}));confirmRow.Add(Button("취소",()=>{pending=null;confirmation.text="";if(tab=="confirm")Close();}));window.Add(confirmRow);

            foreach(var field in new VisualElement[]{leaders,companies,quantity,nationChoice})
            {
                var input=field.Q<VisualElement>(className:"unity-base-field__input");
                if(input!=null){input.style.color=new Color(.05f,.09f,.12f);input.style.backgroundColor=new Color(.87f,.93f,.89f);}
            }
            backdrop.Add(window);root.Add(backdrop);Refresh();
        }
        private Texture2D Portrait(NationState nation)
        {
            Texture2D texture;if(portraits.TryGetValue(nation.Leader.id,out texture))return texture;
            texture=new Texture2D(20,20,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            Color coat=nation.Race.id=="human"?new Color(.8f,.3f,.22f):nation.Race.id=="elf"?new Color(.4f,.7f,.85f):nation.Race.id=="druid"?new Color(.3f,.65f,.3f):new Color(.6f,.3f,.7f);
            var pixels=new Color[400];for(int y=0;y<20;y++)for(int x=0;x<20;x++)
            {
                Color color=new Color(.15f,.23f,.25f);int dx=Math.Abs(x-10);
                if(y<8&&dx<7)color=coat;
                if(y>=7&&y<16&&dx<5)color=new Color(.96f,.79f,.60f);
                if(y>=13&&y<18&&dx<6)color=nation.Leader.gender=="f"?new Color(.45f,.26f,.18f):new Color(.3f,.25f,.18f);
                if(y==11&&(x==8||x==12))color=new Color(.1f,.13f,.18f);
                if(y==8&&x>=9&&x<=11)color=new Color(.75f,.3f,.3f);
                if(nation.Race.id=="elf"&&y==12&&dx>=5&&dx<8)color=new Color(.96f,.79f,.60f);
                if(nation.Race.id=="druid"&&y>16&&dx<7&&(x+y)%3==0)color=coat;
                if(nation.Race.id=="zerg"&&x<10&&y>=7&&y<17)color=coat;
                if(y==18&&dx<5&&(x%3==0||dx<2))color=new Color(1,.85f,.25f);
                pixels[y*20+x]=color;
            }
            texture.SetPixels(pixels);texture.Apply();portraits.Add(nation.Leader.id,texture);return texture;
        }
        public void Dispose(){foreach(var texture in portraits.Values)UnityEngine.Object.Destroy(texture);portraits.Clear();}
        private static string Personality(string value){return value=="merchant"?"상인형":value=="military"?"군사형":value=="peaceful"?"평화형":"실리형";}
        private static VisualElement Row(){var row=new VisualElement();row.style.flexDirection=FlexDirection.Row;row.style.alignItems=Align.Center;row.style.flexWrap=Wrap.Wrap;return row;}
        private static Label Text(string value,int size=14){var label=new Label(value);label.style.whiteSpace=WhiteSpace.Normal;label.style.fontSize=size;label.style.marginTop=5;label.style.marginBottom=5;return label;}
        private static Button Button(string text,Action action){var b=new Button(action){text=text};b.style.minHeight=30;b.style.marginLeft=4;b.style.marginTop=3;b.style.color=new Color(0.06f,0.1f,0.12f);b.style.backgroundColor=new Color(0.85f,0.91f,0.86f);return b;}
        private void Run(Action action){try{action();message.text="완료되었습니다.";}catch(Exception e){message.text="실패: "+e.Message;}}
        private void Worker(int delta){string result=world.AssignWorkers(selectedBuilding(),delta);message.text=result;laborNotice=result;laborNoticeUntil=Time.unscaledTime+3;Refresh();}
        public bool IsOpen { get { return visible; } }
        public void Open(string page){visible=true;backdrop.style.display=DisplayStyle.Flex;backdrop.Focus();Switch(page);}
        private void Close(){visible=false;backdrop.style.display=DisplayStyle.None;pending=null;root.Q("world-input")?.Focus();}
        private void Switch(string page){tab=page;pending=null;confirmation.text="";RebuildActions();Refresh();}
        private void Confirm(string text,Action action){if(!visible)Open("confirm");confirmation.text=text;pending=action;}
        private void RebuildActions()
        {
            // Buttons are rebuilt only on tab changes, never every frame.
            foreach(var old in actionBar.Query<VisualElement>(className:"world-action").ToList())old.RemoveFromHierarchy();
            Action<string,Action> add=(label,action)=>{var b=Button(label,action);b.AddToClassList("world-action");actionBar.Add(b);};
            if(tab=="diplomacy")
            {
                add("인사 · 국가 사정 듣기",()=>{message.text=world.Greet(Other());});
                add("식량 20 ↔ 상대 철 5 제안",()=>Confirm("식량 20을 주고 철 5를 받을까요? 상대가 현재 상황으로 판단합니다.",()=>Trade("food",20,"iron",5)));
                add("식량 20 ↔ 상대 금화 10 제안",()=>Confirm("식량 20을 팔고 금화 10을 받을까요?",()=>Trade("food",20,"gold",10)));
                add("금화 20 ↔ 상대 식량 20 제안",()=>Confirm("금화 20을 주고 식량 20을 받을까요?",()=>Trade("gold",20,"food",20)));
                add("무역협정 제안",()=>Confirm("실제 교역 조건에 영향을 주는 무역협정을 제안할까요?",()=>Treaty(true)));
                add("무역협정 종료",()=>Confirm("협정을 종료하면 신뢰가 감소합니다. 종료할까요?",()=>Treaty(false)));
                add("AI의 식량 요청 수락",()=>{var r=world.Relation(Other());if(!r.PendingFoodRequest){message.text="현재 요청이 없습니다.";return;}Confirm("AI가 요청한 식량 20 ↔ 철 5 교환을 승인할까요?",()=>Trade("food",20,"iron",5));});
            }
            if(tab=="market")
            {
                add("매수 주문 검토",()=>Order(true));add("매도 주문 검토",()=>Order(false));
            }
        }
        private string Other(){return leaderIds[Mathf.Clamp(leaders.index,0,leaderIds.Count-1)];}
        private CompanyState Company(){return world.Company(companyIds[Mathf.Clamp(companies.index,0,companyIds.Count-1)]);}
        private void Trade(string give,int amount,string receive,int count){string reason;world.Trade(Other(),give,amount,receive,count,out reason);message.text=reason;}
        private void Treaty(bool enabled){string reason;world.NegotiateTreaty(Other(),enabled,out reason);message.text=reason;}
        private void Order(bool buy)
        {
            var c=Company();int count=quantity.value;int price=c.Price;string id=c.Definition.id;
            long gross=(long)count*price;long fee=count>0?(gross*world.Definition.feeBasisPoints+9999)/10000:0;
            Confirm((buy?"매수":"매도")+" "+c.Definition.name+" · "+count+"주 × "+price+"금화 · 수수료 "+fee,()=>{
                string reason;if(world.Company(id).Price!=price){message.text="검토 중 가격이 변경됐습니다. 주문을 다시 확인하세요.";return;}
                world.Invest(id,buy,count,out reason);message.text=reason;
            });
        }
        public void Refresh()
        {
            var player=world.Player;int free=0;foreach(var u in player.City.Units)if(u.State==UnitState.Idle&&u.CarryAmount==0)free++;
            var b=player.City.FindBuilding(selectedBuilding());var recipe=b==null?null:world.Definition.Recipe(b.Def.Id);
            cityStats.text=player.Race.name+" · "+player.Leader.name+" · 여분 일꾼 "+free+(recipe==null?"":" · "+b.Def.DisplayName+" 배정 "+world.AssignedWorkers(player,b.Id)+" · 생산 "+Mathf.FloorToInt((float)(b.ProductionProgress/recipe.seconds)*100)+"%");
            if(Time.unscaledTime<laborNoticeUntil)cityStats.text=laborNotice;
            if(!visible)return;
            portrait.style.display=tab=="diplomacy"?DisplayStyle.Flex:DisplayStyle.None;
            leaders.style.display=tab=="diplomacy"?DisplayStyle.Flex:DisplayStyle.None;companies.style.display=tab=="market"?DisplayStyle.Flex:DisplayStyle.None;chart.style.display=tab=="market"?DisplayStyle.Flex:DisplayStyle.None;chartCaption.style.display=chart.style.display;quantity.style.display=tab=="market"?DisplayStyle.Flex:DisplayStyle.None;finance.style.display=tab=="market"?DisplayStyle.Flex:DisplayStyle.None;
            if(tab=="diplomacy")
            {
                var n=world.Nation(Other());var r=world.Relation(Other());portrait.style.backgroundImage=new StyleBackground(Portrait(n));
                detail.text=n.Leader.name+" · "+n.Race.name+" · "+Personality(n.Leader.personality)+"\n우호 "+r.Friendship+" / 신뢰 "+r.Trust+" / 군사 긴장 "+r.Tension+" · "+(r.TradeTreaty?"무역협정 유지":"무역협정 없음")+"\n상대 식량 "+n.City.Stock.Amount("food")+" · 철 "+n.City.Stock.Amount("iron")+" · 금화 "+n.City.Stock.Amount("gold")+"\n"+world.Greet(Other())+"\n즉시 교환 프로토타입입니다. 수송·정기 계약·군사 동맹은 후속 범위입니다.";
            }
            else if(tab=="market")
            {
                var c=Company();var n=world.Nation(c.Definition.nation);chart.SetCompany(c);
                int low=c.Price,high=c.Price;foreach(int price in c.History){low=Math.Min(low,price);high=Math.Max(high,price);}
                chartCaption.text="최근 "+c.History.Count+"회 · "+(world.Definition.marketIntervalTicks*player.City.TickSeconds).ToString("0.#")+"초 간격 · 저가 "+low+" / 고가 "+high+" 금화";
                detail.text=c.Definition.name+" · "+n.Race.name+" · "+(c.Definition.industry=="food"?"식량 산업":c.Definition.industry=="trade"?"교역 산업":c.Definition.industry)+"\n현재가 "+c.Price+"금화 · 기초 가치 "+c.Fundamental.ToString("0.0")+" · 거래 가능 "+c.Available+" / 발행 "+c.Definition.shares+"\n실적 지표 매출 "+c.Sales+" · 비용 "+c.Costs+" · 위험 "+c.PoliticalRisk.ToString("0.00")+"\n현재 보유 "+c.Holding+"주 · 평균 매입원가 "+c.AverageCost.ToString("0.00");
                finance.text="평가손익 "+c.UnrealizedProfit+" · 실현손익 "+c.RealizedProfit+" · 남은 주기 유동성 "+(world.Definition.liquidityPerInterval-c.LiquidityUsed)+"\n현금 "+player.City.Stock.Amount("gold")+" · 수수료 "+(world.Definition.feeBasisPoints/100.0).ToString("0.00")+"% · 게임 내 가상 시장";
            }
            else if(tab=="news")
            {
                var text=new StringBuilder("세계 사건 · 실제 원인/처리 순서\n");int first=Math.Max(0,world.News.Count-15);for(int i=world.News.Count-1;i>=first;i--){var e=world.News[i];text.Append((e.tick*player.City.TickSeconds).ToString("0")).Append("초 · ").Append(e.cause.Replace("food", "식량").Replace("iron", "철").Replace("gold", "금화")).Append('\n');}
                if(world.Trades.Count>0){var t=world.Trades[world.Trades.Count-1];text.Append("최근 투자: ").Append(world.Company(t.company).Definition.name).Append(t.buy?" 매수 ":" 매도 ").Append(t.quantity).Append("주 · 수수료 ").Append(t.fee);}
                detail.text=text.ToString();
            }
            else detail.text="현재 게임을 저장하거나 새 종족으로 다시 시작할 수 있습니다. 기존 진행을 교체하기 전에 확인하세요.";
        }
    }
}
