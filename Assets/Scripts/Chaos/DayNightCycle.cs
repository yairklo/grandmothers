using System.Collections.Generic;
using UnityEngine;

namespace GrannyChaos
{
    // Extended only. Keep the network clock from night-design. Light is composited
    // below traffic so even coincident beams cannot wash out a bumper.
    public class DayNightCycle : MonoBehaviour
    {
        private GameController game;
        private ChaosSettings s;
        private int roundIndex;
        public float Darkness { get { return NightFactor * (s == null ? 0 : s.maxDarkness); } }
        public float NightFactor { get; private set; }
        public string PhaseLabel { get; private set; } = "DAY";
        internal void Init(GameController controller, ChaosSettings settings)
        {
            game = controller;
            s = settings;
        }
        public void OnMatchStart()
        {
            roundIndex++;
        }

        /// <summary>Where in the day we are, 0..1 (0 = noon, 0.5 = midnight). The whole look follows from it.</summary>
        internal float Position { get; private set; }

        /// <summary>Move the day on for this frame. <paramref name="clock"/> is seconds since the grannies were released.</summary>
        public void Tick(float clock, bool inMatch, float dt)
        {
            if (s == null) return;

            bool night = s.dayNightMode == DayNightMode.AlwaysNight ||
                         (s.dayNightMode == DayNightMode.AlternatingRounds && roundIndex % 2 == 0);
            if (!s.dayNightEnabled) Show(0f);
            else if (inMatch && s.dayNightMode == DayNightMode.Cycle)
                Show(s.startPhase + Mathf.Max(0f, clock) / Mathf.Max(5f, s.cycleSeconds));
            else
            {
                // After a round, and in the other modes: fade to day or night the short way round the clock.
                float target = inMatch && night ? 0.5f : Position > 0.5f ? 1f : 0f;
                Show(Mathf.MoveTowards(Position, target, 0.5f / Mathf.Max(0.2f, s.roundFadeSeconds) * dt));
            }
        }

        /// <summary>Show the day at <paramref name="position"/>. An online guest calls this every frame instead of Tick.</summary>
        internal void Show(float position)
        {
            if (s == null) return;
            Position = Mathf.Repeat(position, 1f);
            float t = Position;
            NightFactor = Ease(.24f,.42f,t) * (1f-Ease(.74f,.92f,t));
            PhaseLabel = t <= .13f || t >= .95f ? "DAY" : t < .42f ? "DUSK" : t <= .74f ? "NIGHT" : "DAWN";
        }

        private static float Ease(float a,float b,float t)
        {
            return Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,t));
        }

        private static readonly Vector2[] Sites = {
            new Vector2(-29.9f,14.2f), new Vector2(-29.9f,-1.2f), new Vector2(-29.9f,-18.6f),
            new Vector2(29.9f,19f), new Vector2(29.9f,-6.2f), new Vector2(29.9f,-21f),
            new Vector2(-6.5f,3.4f), new Vector2(5.6f,3.4f), new Vector2(-6.5f,-15.5f), new Vector2(5.6f,17.5f)
        };
        private class Rig
        {
            public SpriteRenderer body,beam,shadow,trim,tail;
        }
        private readonly Dictionary<Car,Rig> rigs = new Dictionary<Car,Rig>();
        private readonly Dictionary<SpriteRenderer,int> orders = new Dictionary<SpriteRenderer,int>();
        private readonly List<Sprite> slices = new List<Sprite>();
        private readonly List<SpriteRenderer> feet = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> flags = new List<SpriteRenderer>();
        private readonly SpriteRenderer[] lamps = new SpriteRenderer[10], pools = new SpriteRenderer[10],
            glows = new SpriteRenderer[10], glints = new SpriteRenderer[16];
        private readonly Sprite[] water = new Sprite[4], rims = new Sprite[2];
        private SpriteRenderer west,east,sky,moon,bridge,deck,rail;
        private Sprite pool,beam,shadow;
        private Transform root;
        private Texture2D atlas;
        private static readonly Color Warm = new Color(1f,.73f,.30f);
        private static readonly Color Cool = new Color(.58f,.76f,1f);

        private Sprite Cut(int x,int y,int w,int h)
        {
            Sprite result = Sprite.Create(atlas,new Rect(x,atlas.height-y-h,w,h),new Vector2(.5f,.5f),
                20f,0,SpriteMeshType.FullRect);
            slices.Add(result);
            return result;
        }

        private SpriteRenderer Layer(string label,Sprite sprite,int order,float w,float h,float x=0,float y=0)
        {
            var sr = new GameObject(label).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(root,false);
            sr.transform.position = new Vector3(x,y,0);
            sr.transform.localScale = new Vector3(w*20/sprite.rect.width,h*20/sprite.rect.height,1);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private void Awake()
        {
            atlas = Resources.Load<Texture2D>("Night/Dusk");
            if (atlas == null) { Debug.LogError("Missing Night/Dusk atlas"); enabled=false; return; }
            root = new GameObject("Twilight").transform;
            root.SetParent(transform,false);
            root.gameObject.SetActive(false);
            Sprite pole=Cut(0,0,26,82),fill=Cut(102,249,4,4);
            pool=Cut(32,0,128,128);
            beam=Cut(160,0,128,128);
            shadow=Cut(288,0,128,128);
            for(int i=0;i<2;i++) rims[i]=Cut(256+90*i,128,90,90);
            for(int i=0;i<4;i++) water[i]=Cut(i*64,128,64,116);
            west=Layer("Sunset",Cut(0,248,96,3),3,104,62);
            east=Layer("Sunrise",Cut(0,251,96,3),3,104,62);
            sky=Layer("Blue hour",fill,4,104,62);
            moon=Layer("Reflection",water[0],5,6.4f,11.6f);
            bridge=Layer("Bridge",pool,5,15,11,-.45f,-1.3f);
            for(int i=0;i<Sites.Length;i++)
            {
                Vector2 p=Sites[i];
                lamps[i]=Layer("Street lamp",pole,5,1.3f,4.1f,p.x,p.y+2.05f);
                pools[i]=Layer("Island",pool,5,9,15,p.x,p.y+.4f);
                glows[i]=Layer("Glass",pool,5,4,4,p.x,p.y+3.15f);
            }
            for(int i=0;i<glints.Length;i++)
                glints[i]=Layer("Ripple",fill,5,.2f+.2f*(i%3),.1f);
            foreach(var sr in FindObjectsOfType<SpriteRenderer>())
            {
                if(sr.sprite==null) continue;
                if(sr.sprite.name.Contains("flag HD")) flags.Add(sr);
                // Reuse the original planks and rail. A soft pool alone blurs the
                // crossing into the river at phone size. No material edits.
                if(sr.sprite.name=="bridge HD" || sr.sprite.name=="bridge rail HD")
                {
                    // The original deck has a fringe of bright grass, which would glow
                    // above the darkness. Night/Deck is the same drawing without it.
                    Sprite wood=sr.sprite.name=="bridge HD" ? Resources.Load<Sprite>("Night/Deck") : null;
                    var detail=Layer("Timber",wood!=null ? wood : sr.sprite,5,12,9);
                    detail.transform.SetPositionAndRotation(sr.transform.position,sr.transform.rotation);
                    detail.transform.localScale=sr.transform.lossyScale;
                    if(sr.sprite.name=="bridge HD") deck=detail;
                    else rail=detail;
                }
            }
        }

        private static void Tint(SpriteRenderer sr,Color c,float a)
        {
            sr.enabled = a > .002f;
            c.a = Mathf.Clamp01(a);
            sr.color = c;
        }
        private void Raise(SpriteRenderer sr,int order)
        {
            if(sr==null) return;
            if(!orders.ContainsKey(sr)) orders.Add(sr,sr.sortingOrder);
            sr.sortingOrder=order;
        }
        private void LateUpdate()
        {
            if(s==null || game==null) return;
            if(!s.dayNightEnabled || PhaseLabel=="DAY") { RestoreOrders(); return; }
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            float t=Position, n=NightFactor, k=n*s.lightIntensity;
            float evening=Ease(.13f,.25f,t)*(1-Ease(.30f,.42f,t));
            float morning=Ease(.74f,.86f,t)*(1-Ease(.86f,.95f,t));
            Color gold=new Color(1,.51f,.14f), rose=new Color(.89f,.25f,.38f);
            Color sun=Color.Lerp(gold,rose,Ease(.22f,.30f,t)*(1-Ease(.80f,.87f,t)));
            Color violet=new Color(.24f,.15f,.52f);
            Tint(west,t<.5f?sun:violet,(evening+morning)*.47f);
            Tint(east,t<.5f?violet:sun,(evening+morning)*.47f);
            Tint(sky,new Color(.012f,.018f,.14f),n*Mathf.Min(.85f,s.maxDarkness*1.29f));
            Tint(bridge,Warm,k*.105f);
            if(deck!=null) Tint(deck,new Color(1,.91f,.93f),n*.46f);
            if(rail!=null) Tint(rail,new Color(1,.95f,.84f),n*.75f);
            foreach(var f in flags) Raise(f,6);
            for(int i=0;i<Sites.Length;i++)
            {
                float near=1f;
                foreach(var g in game.Everyone)
                    if(g!=null && game.InPlay(g)) near=Mathf.Min(near,Ease(1,4,Vector2.Distance(g.transform.position,Sites[i]+Vector2.up*2)));
                float fade=Ease((i*7%10)*.032f,.97f,n);
                Tint(lamps[i],Color.white,fade*(.25f+.75f*near));
                Tint(pools[i],Warm,k*.56f);
                Tint(glows[i],Warm,fade*near*.27f);
            }
            Water(t,n,evening,morning);
            Traffic(k);
            int count=0;
            foreach(var g in game.Everyone)
            {
                if(g==null || !game.InPlay(g)) continue;
                Raise(g.Body,8);
                if(g.Pointer!=null) Raise(g.Pointer.GetComponent<SpriteRenderer>(),9);
                if(count==feet.Count) feet.Add(Layer("Lantern",pool,5,10,9));
                var light=feet[count++];
                light.transform.position=g.transform.position+Vector3.down*.5f;
                Tint(light,Warm,k*.33f);
            }
            for(int i=count;i<feet.Count;i++) feet[i].enabled=false;
        }

        private void Water(float t,float n,float evening,float morning)
        {
            // Dwell on either side of the bridge, cross the occluded span quickly.
            float y = t<.53f ? Mathf.Lerp(30,11,Mathf.InverseLerp(.14f,.53f,t)) :
                      t<.61f ? Mathf.Lerp(11,-14,Ease(.53f,.61f,t)) :
                      Mathf.Lerp(-14,-30,Mathf.InverseLerp(.61f,.94f,t));
            float away=Ease(9,12,Mathf.Abs(y+1.3f));
            // Both peers sample the transmitted cycle, even for late joins.
            float waterTime = JuiceLayer.Reduced ? 0f : t * Mathf.Max(5f, s.cycleSeconds);
            moon.sprite=water[Mathf.FloorToInt(waterTime*4)%4];
            moon.transform.position=new Vector3(-.7f,y,0);
            Tint(moon,Color.Lerp(Warm,Cool,n),away*(.79f*n+.45f*(evening+morning)));
            for(int i=0;i<glints.Length;i++)
            {
                Vector2 site=Sites[6+i/4];
                float v=site.y-.8f-(i%4)*.65f;
                float wave=Mathf.Sin(waterTime*2+i*2.4f);
                glints[i].transform.position=new Vector3(-.7f+Mathf.Sign(site.x)*(2.7f+.25f*wave),v,0);
                Tint(glints[i],Warm,(v>2.8f || v< -5.3f)?n*(.34f+.17f*wave):0);
            }
        }

        private void Traffic(float k)
        {
            foreach(Car car in game.Traffic)
            {
                if(car==null || rigs.ContainsKey(car)) continue;
                rigs.Add(car,new Rig {
                    body=car.GetComponent<SpriteRenderer>(), beam=Layer("Headlights",beam,5,5.1f,8),
                    shadow=Layer("Contact",shadow,5,5.4f,9.2f), trim=Layer("Glass",rims[0],7,9,9),
                    tail=Layer("Rear",pool,5,5,3.6f)
                });
            }
            foreach(var pair in rigs)
            {
                Car c=pair.Key;
                Rig r=pair.Value;
                if(c==null || !c.isActiveAndEnabled || c.IsExploded || r.body==null || !r.body.enabled)
                {
                    r.beam.enabled=r.shadow.enabled=r.trim.enabled=r.tail.enabled=false;
                    continue;
                }
                Raise(r.body,6);
                Transform tr=c.transform;
                Vector3 d=c.Direction;
                Vector3 centre=tr.TransformPoint(new Vector3(-.45f,0,0));
                float scale=Mathf.Abs(tr.lossyScale.x);
                r.trim.sprite=rims[Vector3.Dot(d,tr.up)>0?1:0];
                r.trim.transform.SetPositionAndRotation(tr.position,tr.rotation);
                r.trim.transform.localScale=tr.lossyScale*2f;
                Tint(r.trim,Color.white,k);
                r.shadow.transform.position=centre;
                Tint(r.shadow,Color.black,.60f*k);
                r.tail.transform.position=centre-d*(4.25f*scale);
                Tint(r.tail,new Color(1,.12f,.05f),.29f*k);
                float len=Mathf.Max(1,s.headlightBeamLength);
                r.beam.transform.SetPositionAndRotation(centre+d*((3.75f+len*.5f)*scale),
                    Quaternion.Euler(0,0,d.y>0?0:180));
                r.beam.transform.localScale=new Vector3(5.1f*scale/6.4f,len*scale/6.4f,1);
                Tint(r.beam,new Color(1,.87f,.58f)*s.headlightColor,.44f*k);
            }
        }

        public void RestoreOrders()
        {
            if(root!=null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
            foreach(var pair in orders) if(pair.Key!=null) pair.Key.sortingOrder=pair.Value;
            orders.Clear();
        }
        public void ResetToDay() { Show(0); RestoreOrders(); }
        private void OnDisable() { RestoreOrders(); }
        private void OnDestroy() { foreach(var slice in slices) Destroy(slice); }
    }
}
