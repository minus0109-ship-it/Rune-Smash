using UnityEngine;

namespace RuneSmash.Game {
    // What survives between rounds: the wallet, the upgrades and which round was last paid.
    // Uses its own key prefix and never touches the legacy game's save.
    public static class Progress {
        public static readonly string[] Names={"마나 확장","폭탄 비축","폭탄 위력"};
        public static readonly string[] Effects={"최대 마나 +25","판마다 무료 폭탄 +1개","폭발 반경 +20% · 충격 +25%"};
        public static readonly int[] Prices={1800,1800,2400};
        public static readonly int[] Caps={8,3,3};
        public const int ManaRank=0, StockRank=1, PowerRank=2;
        static readonly string prefix=(Application.isEditor?"qa.":"")+"game.";
        static readonly int[] ranks=new int[3];
        public static int Wallet {get; private set;}
        public static int Round {get; private set;}=1;
        public static int Settled {get; private set;}
        public static int Rank(int i)=>ranks[i];

        public static void Load(){
            Wallet=PlayerPrefs.GetInt(prefix+"wallet",0);
            Round=Mathf.Max(1,PlayerPrefs.GetInt(prefix+"round",1));
            Settled=PlayerPrefs.GetInt(prefix+"settled",0);
            for(int i=0;i<ranks.Length;i++)ranks[i]=Mathf.Clamp(PlayerPrefs.GetInt(prefix+"rank"+i,0),0,Caps[i]);
        }
        static void Save(){
            PlayerPrefs.SetInt(prefix+"wallet",Wallet);
            PlayerPrefs.SetInt(prefix+"round",Round);
            PlayerPrefs.SetInt(prefix+"settled",Settled);
            for(int i=0;i<ranks.Length;i++)PlayerPrefs.SetInt(prefix+"rank"+i,ranks[i]);
            PlayerPrefs.Save();
        }
        // A round is paid into the wallet once. Asking again for the same round does nothing.
        public static bool Settle(int round,int points){
            Load();
            if(round<=Settled)return false;
            Wallet+=Mathf.Max(0,points);
            Settled=round;Round=round+1;
            Save();
            return true;
        }
        public static bool CanBuy(int i)=>ranks[i]<Caps[i]&&Wallet>=Prices[i];
        public static bool Buy(int i){
            if(!CanBuy(i))return false;
            Wallet-=Prices[i];ranks[i]++;
            Save();
            return true;
        }
        public static void Wipe(){
            Wallet=0;Round=1;Settled=0;
            for(int i=0;i<ranks.Length;i++)ranks[i]=0;
            Save();
        }
    }
}
