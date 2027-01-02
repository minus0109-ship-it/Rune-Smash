using UnityEngine;

namespace RuneSmash.Game {
    // Short effects made in code, so the game needs no audio files.
    public sealed class Sound : MonoBehaviour {
        static Sound live;
        AudioSource speaker;
        AudioClip cut, crash, boom, coin, crack, quake, roar, clank, snap, pop, hiss;
        AudioSource drone, bell;   // the bell has its own voice: the others bend theirs
        readonly AudioClip[] notes=new AudioClip[8];
        float lastCrash=-1;
        static readonly string key=(Application.isEditor?"qa.":"")+"game.mute";
        public static bool Muted {get; private set;}

        void Awake(){
            live=this;
            Muted=PlayerPrefs.GetInt(key,0)!=0;
            speaker=gameObject.AddComponent<AudioSource>();speaker.playOnAwake=false;
            //                length, tone from, to, tone, noise, hiss, decay
            cut=Make("Cut",.33f,2300,420,.25f,.1f,.4f,5);
            crash=Make("Crash",.3f,210,55,.5f,.7f,0,6);
            boom=Make("Boom",.9f,120,32,.65f,.9f,.05f,5);
            coin=Make("Coin",.45f,880,1320,.4f,0,0,5);
            crack=Make("Crack",.18f,620,70,.2f,.6f,.35f,8);
            quake=Make("Quake",2.2f,62,24,.8f,1.1f,0,4);
            clank=Make("Clank",.6f,1900,760,.45f,.15f,.25f,7);snap=Make("Snap",.8f,1500,90,.5f,.6f,.35f,5);
            pop=Make("Pop",.42f,190,40,.55f,1f,.3f,8);hiss=Make("Hiss",1.7f,300,520,.05f,.5f,.35f,1.2f);
            float[] scale={523.25f,659.26f,783.99f,1046.5f,1318.5f,1568f,2093f,2637f};
            for(int i=0;i<notes.Length;i++)notes[i]=Make("Note",1.2f,scale[i],scale[i],.75f,0,0,4);
            bell=gameObject.AddComponent<AudioSource>();bell.playOnAwake=false;
            roar=Roar();
            drone=gameObject.AddComponent<AudioSource>();drone.playOnAwake=false;drone.loop=true;drone.clip=roar;drone.volume=0;
            Structure.PartLost+=Crash;
        }
        // Three seconds of deep noise whose end runs into its beginning.
        static AudioClip Roar(){
            const int rate=24000,n=rate*3,lap=rate/2;
            var raw=new float[n+lap];var random=new System.Random(11);float low=0,deep=0;
            for(int i=0;i<raw.Length;i++){
                float grain=(float)random.NextDouble()*2-1;
                low+=.06f*(grain-low);deep+=.012f*(grain-deep);
                raw[i]=Mathf.Clamp(deep*5.5f+low*1.3f*(.7f+.3f*Mathf.Sin(i*2*Mathf.PI*4/rate)),-1,1);
            }
            var pcm=new float[n];
            for(int i=0;i<n;i++)pcm[i]=i<lap?Mathf.Lerp(raw[n+i],raw[i],(float)i/lap):raw[i];
            var clip=AudioClip.Create("Roar",n,1,rate,false);clip.SetData(pcm,0);
            return clip;
        }
        // How loud the rock in the sky is, 0 when there is none.
        public static void Rumble(float loud){
            if(!live||!live.drone)return;
            var d=live.drone;float to=Muted?0:loud*.75f;
            d.volume=Mathf.MoveTowards(d.volume,to,Time.unscaledDeltaTime*(to>d.volume?1.2f:.8f));
            d.pitch=Mathf.Lerp(.7f,1.05f,loud);
            if(d.volume>0&&!d.isPlaying)d.Play();else if(d.volume<=0&&d.isPlaying)d.Stop();
        }
        public static void Lock(int step){if(live)live.Play(live.clank,.5f,.8f+.09f*step);}
        public static void Unlock(bool full){if(!live)return;live.Play(live.snap,.7f);if(full)live.Play(live.boom,.9f);}
        // One higher for each building that goes off after another.
        public static void Note(int step){if(live&&!Muted)live.bell.PlayOneShot(live.notes[Mathf.Clamp(step,0,live.notes.Length-1)],.8f);}
        // Many small ones in a row. Two at once would only be louder, not more.
        float lastPop=-1;
        public static void Pop(float pitch,float volume){if(!live||Time.time-live.lastPop<.035f)return;live.lastPop=Time.time;live.Play(live.pop,volume,pitch);}
        public static void Hiss(){if(live)live.Play(live.hiss,.4f);}
        public static void Quake(){if(live)live.Play(live.quake,1);}
        void OnDestroy(){
            Structure.PartLost-=Crash;
            foreach(var clip in new[]{cut,crash,boom,coin,crack,quake,roar,clank,snap,pop,hiss})if(clip)Destroy(clip);
            foreach(var clip in notes)if(clip)Destroy(clip);
            if(live==this)live=null;
        }
        static AudioClip Make(string name,float seconds,float from,float to,float tone,float noise,float hiss,float decay){
            const int rate=24000;
            int n=(int)(rate*seconds);
            var pcm=new float[n];
            var random=new System.Random(7);
            float phase=0,low=0;
            for(int i=0;i<n;i++){
                float x=(float)i/n,grain=(float)random.NextDouble()*2-1;
                low+=.2f*(grain-low);
                phase+=Mathf.Lerp(to,from,Mathf.Exp(-x*7))*2*Mathf.PI/rate;
                pcm[i]=Mathf.Clamp((Mathf.Sin(phase)*tone+low*noise+(grain-low)*hiss)*Mathf.Clamp01(i/42f)*Mathf.Exp(-x*decay),-1,1);
            }
            var clip=AudioClip.Create(name,n,1,rate,false);
            clip.SetData(pcm,0);
            return clip;
        }
        void Play(AudioClip clip,float volume,float pitch=1){
            if(Muted)return;
            speaker.pitch=pitch;speaker.PlayOneShot(clip,volume);
        }
        // Many parts can go in one step. One crash stands for all of them.
        void Crash(Structure s,Part p){
            if(Time.time-lastCrash<.07f)return;
            lastCrash=Time.time;
            Play(crash,.6f);
        }
        public static void Cut(){if(live)live.Play(live.cut,.55f);}
        public static void Boom(){if(live)live.Play(live.boom,.9f);}
        public static void Crack(){if(live)live.Play(live.crack,.35f,Random.Range(.6f,1.2f));}
        public static void Coin(){if(live)live.Play(live.coin,.5f);}
        public static void Toggle(){
            Muted=!Muted;
            PlayerPrefs.SetInt(key,Muted?1:0);PlayerPrefs.Save();
        }
    }
}
