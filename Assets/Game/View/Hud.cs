using UnityEngine;

namespace RuneSmash.Game {
    // Immediate-mode HUD: round state at the top, the settlement panel between rounds.
    public sealed class Hud : MonoBehaviour {
        static readonly Color Gold=new Color(1,.8f,.37f), Cream=new Color(1,.97f,.85f),
            Ink=new Color(.045f,.095f,.15f,.94f), Mint=new Color(.35f,.96f,.86f), Dim=new Color(.5f,.55f,.6f);
        static Font korean;
        static bool modal;
        bool asking;   // the first click on starting over only asks
        GameRoot root;
        static float Unit=>Mathf.Min(Screen.width/1280f,Screen.height/760f);
        // Screen areas that take clicks instead of the world.
        public static bool Over(Vector2 point)=>modal||point.y>Screen.height-64*Unit||point.y>Screen.height-110*Unit&&point.x>Screen.width-416*Unit;
        void Awake(){root=GetComponent<GameRoot>();}
        void OnGUI(){
            var run=root.run;
            if(!run)return;
            if(!korean)korean=Font.CreateDynamicFontFromOSFont(new[]{"Malgun Gothic","맑은 고딕","Arial"},28);
            float u=Unit,w=Screen.width/u,h=Screen.height/u;
            var old=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(u,u,1));
            var cursor=Event.current.mousePosition;
            void Panel(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
            void Label(string text,float x,float y,float width,int size,Color color,bool centre=false,bool bold=false){
                var style=new GUIStyle(GUI.skin.label){font=korean,fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal,
                    alignment=centre?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft,wordWrap=false};
                style.normal.textColor=color;
                GUI.Label(new Rect(x,y-size,width,size*2),text,style);
            }
            bool Button(string text,float x,float y,float width,bool enabled=true){
                var r=new Rect(x,y,width,42);
                bool bright=enabled&&r.Contains(cursor);
                Panel(r,bright?Gold:Ink);
                Label(text,x,y+21,width,16,!enabled?Dim:bright?Ink:Cream,true,true);
                return GUI.Button(r,GUIContent.none,GUIStyle.none)&&enabled;
            }
            modal=run.state==Run.State.Settled;
            if(!modal)asking=false;

            // Where nothing pays there are no rounds, mana or points to show.
            if(!run.free){
                Panel(new Rect(14,14,250,42),Ink);
                Label($"{run.round}번째 판",24,35,90,16,Cream,false,true);
                Label($"마나  {run.mana} / {run.maxMana}",112,35,146,15,Mint,false,true);
                Panel(new Rect(14,54,250f*run.mana/Mathf.Max(1,run.maxMana),3),Mint);
                Panel(new Rect(270,14,300,42),Ink);
                Label($"파괴  {run.score:N0}",282,35,140,16,Gold,false,true);
                Label($"보유  {Progress.Wallet:N0} P",420,35,142,15,Cream,true);
                if(run.spare>0){
                    Panel(new Rect(576,14,130,42),Ink);
                    Label($"무료 폭탄 {run.spare}",576,35,130,15,Cream,true);
                }
            }
            if(run.state==Run.State.Playing){
                if(Button(Sound.Muted?"소리 켜기  M":"소리 끄기  M",run.free?w-366:w-522,14,114))Sound.Toggle();
                if(!run.free&&Button("판 끝내기  Enter",w-402,14,150))run.RequestSettle();
                if(Button("다시  R",w-246,14,116))run.Restart();
                if(Button(GameRoot.Title(GameRoot.Next)+"  B",w-246,62,232)){root.Open(GameRoot.Next);GUI.matrix=old;return;}
                if(Button(Meteors.Steady?"흔들림 켜기  V":"흔들림 끄기  V",w-412,62,160))Meteors.Toggle();
                if(Button("종료",w-124,14,110))Application.Quit();
            }
            if(Time.time-run.lastBreak<Tuning.ComboWindow&&run.lastGain>0){
                Panel(new Rect(14,62,250,40),Ink);
                Panel(new Rect(14,100,250*(1-(Time.time-run.lastBreak)/Tuning.ComboWindow),2),Mint);
                Label($"{run.combo}연쇄",24,82,90,16,Mint,false,true);
                Label($"+{run.lastGain:N0}",112,82,146,17,Gold,true,true);
            }
            if(root.locks.Active){
                float x=w/2-170,y=72;int n=root.locks.Count;
                Panel(new Rect(x,y,340,34),Ink);Panel(new Rect(x,y,340,3),Gold);
                Label(root.locks.Letting?$"연쇄 붕괴   ·   {n}채 남음":n>1?$"{n}채 연결   ·   한 채를 때리세요":"1채만 연결   ·   이웃 없음",x,y+18,340,14,Gold,true,true);
            }
            if(Time.time<run.noticeUntil)Label(run.notice,0,h*.2f,w,22,Cream,true,true);
            if(run.state==Run.State.Closing)Label("붕괴가 끝나면 정산합니다",0,h*.2f+34,w,17,Mint,true);
            // The street plan of this board is OpenStreetMap data, which asks to be named on screen.
            if(root.real)Label("건물 윤곽  © OpenStreetMap contributors (ODbL)",w-330,h-72,320,12,Cream);
            if(run.state==Run.State.Playing){
                Panel(new Rect(0,h-58,w,58),new Color(.045f,.095f,.15f,.7f));
                string P(int cost)=>run.free?"":" "+cost;
                Label($"드래그 베기{P(Tuning.CutCost)}   ·   클릭 폭탄{P(Tuning.BombCost)}"+(run.free?"":$" (강화 {Tuning.UpgradeCost})")+$"   ·   0.5초 누른 뒤 당겨 창{P(Tuning.SpearCost)}   ·   우클릭 회전·취소   ·   휠 확대   ·   WASD 이동"+(root.Tower?"   ·   Q·E 높이":""),0,h-41,w,13,Cream,true);
                Label($"F 메테오{P(Tuning.MeteorCost)}   ·   G 유성우{P(Tuning.ShowerCost)}   ·   C 집속 미사일{P(Tuning.ClusterCost)}   ·   X 블랙홀{P(Tuning.HoleCost)}   ·   Z 싱크홀{P(Tuning.SinkCost)}   ·   T 연쇄 사슬{P(Tuning.LockCost)}",0,h-17,w,15,Gold,true,true);
            }
            if(modal){
                float x=w/2-270,y=h/2-190;
                Panel(new Rect(0,0,w,h),new Color(0,.02f,.05f,.46f));
                Panel(new Rect(x,y,540,380),Ink);
                Panel(new Rect(x,y,540,3),Gold);
                Label($"{run.round}번째 판 정산",x+24,y+38,300,24,Cream,false,true);
                Label($"+{run.score:N0}",x+300,y+38,216,24,Gold,true,true);
                Label($"최대 {run.peak}연쇄    ·    "+(run.linked>0?$"연속 붕괴 보상 +{run.linked:N0}    ·    보유 {Progress.Wallet:N0} P":$"보유 {Progress.Wallet:N0} P    ·    강화 하나를 고르면 다음 판으로"),x+24,y+78,500,14,Mint);
                for(int i=0;i<Progress.Names.Length;i++){
                    float row=y+104+i*65;
                    Panel(new Rect(x+22,row,496,61),new Color(.1f,.18f,.24f));
                    Label($"{Progress.Names[i]}   {Progress.Rank(i)} / {Progress.Caps[i]}",x+37,row+18,300,17,Cream,false,true);
                    Label(Progress.Effects[i],x+37,row+43,300,14,Mint);
                    if(Progress.Rank(i)>=Progress.Caps[i])Label("완료",x+360,row+30,145,16,Mint,true,true);
                    else if(Button($"{Progress.Prices[i]:N0} P",x+360,row+10,145,Progress.CanBuy(i)))run.Choose(i);
                }
                if(Button("강화 없이 다음 판  Enter",x+22,y+316,326))run.Choose(-1);
                if(Button(asking?"정말 지우기":"처음부터",x+358,y+316,160)){
                    if(asking)run.StartOver();else asking=true;
                }
            }
            GUI.matrix=old;
        }
    }
}
