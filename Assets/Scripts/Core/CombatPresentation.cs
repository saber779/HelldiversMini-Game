using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal enum CombatSurface { Soil, Stone, Wood, Metal, Chitin, Water }
    internal enum CombatHitFeedback { Hit, ArmorResisted, ArmorBreak, Kill }

    // Presentation observes gameplay state and never alters movement, damage or aim.
    internal sealed class CombatPresentation : MonoBehaviour
    {
        internal const int MarkLimit=40;
        private sealed class Mark {internal MeshRenderer Renderer;internal Collider Contact;internal float Life,Duration;internal Color Color;}
        private readonly Mark[] marks=new Mark[MarkLimit];
        private readonly RaycastHit[] groundHits=new RaycastHit[12];
        private MaterialPropertyBlock properties;
        private MissionContext context;
        private Mesh markMesh;
        private Material markMaterial;
        private int markCursor,stepVariant;
        private PlayerController observed;
        private Vector3 previousPosition;
        private float stepDistance, previousHealth, nextHurt, previousReload;
        private bool airborne, throwing, wasReloading;
        private float previousVertical;
        internal int ActiveMarks { get {int n=0;foreach(var m in marks) if(m!=null && m.Life>0) n++;return n;} }
        internal int FootstepCount {get;private set;}
        internal static CombatPresentation Get(Transform root)
        {return root!=null ? root.GetComponentInParent<CombatPresentation>() : null;}
        internal void Initialize(MissionContext mission)
        {
            context=mission;CombatAudio.Get(transform);
            properties=new MaterialPropertyBlock();
            markMesh=new Mesh{name="Shared impact footprint"};
            markMesh.vertices=new[]{new Vector3(-.5f,-.5f,0),new Vector3(.5f,-.5f,0),new Vector3(-.5f,.5f,0),new Vector3(.5f,.5f,0)};
            markMesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};markMesh.triangles=new[]{0,2,1,1,2,3};markMesh.RecalculateBounds();
            markMaterial=new Material(Shader.Find("MiniHelldivers/CombatSurfaceMark"));
            for(int i=0;i<marks.Length;i++)
            {
                var obj=new GameObject("Reusable surface impact "+i);obj.transform.SetParent(transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=markMesh;var renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=markMaterial;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.enabled=false;
                marks[i]=new Mark{Renderer=renderer};
            }
        }
        internal static CombatSurface SurfaceAt(RaycastHit hit,EnemyController enemy=null)
        {
            if(enemy!=null) return enemy.Faction==MissionFaction.Automatons ? CombatSurface.Metal : CombatSurface.Chitin;
            if(MissionBuilder.GetWaterDepthAtGround(hit.point)>.08f && hit.point.y<MissionBuilder.GetWaterSurfaceHeight(hit.point)+.02f) return CombatSurface.Water;
            Collider collider=hit.collider;
            if(collider==null || collider is TerrainCollider) return hit.normal.y<.78f ? CombatSurface.Stone : CombatSurface.Soil;
            string name=collider.name;
            if(Contains(name,"tree") || Contains(name,"trunk") || Contains(name,"wood")) return CombatSurface.Wood;
            if(Contains(name,"chitin") || Contains(name,"egg") || Contains(name,"nest") || Contains(name,"bile")) return CombatSurface.Chitin;
            if(Contains(name,"rock") || Contains(name,"basalt") || Contains(name,"cliff") || Contains(name,"concrete") || Contains(name,"sandbag") || Contains(name,"trench")) return CombatSurface.Stone;
            return CombatSurface.Metal;
        }
        private static bool Contains(string name,string value)
        { return name.IndexOf(value,System.StringComparison.OrdinalIgnoreCase)>=0; }
        private static readonly string[] SurfaceCues={"impact_soil","impact_stone","impact_wood","impact_metal","impact_chitin","step_water_0"};
        internal void SurfaceImpact(RaycastHit hit,EnemyController enemy=null)
        {
            if(hit.collider!=null)
            {
                if(hit.collider.GetComponentInParent<PlayerController>()!=null) return;
                if(enemy==null) enemy=hit.collider.GetComponentInParent<EnemyController>();
            }
            CombatSurface surface=SurfaceAt(hit,enemy);
            PlayerController player=context!=null ? context.Player : null;
            if(player!=null && (hit.point-player.transform.position).sqrMagnitude>85f*85f) return;
            if(surface==CombatSurface.Water)
            {
                WaterInteraction.EmitFootstep(new Vector3(hit.point.x,MissionBuilder.GetWaterSurfaceHeight(hit.point),hit.point.z),.28f);
                CombatAudio.Play(transform,"step_water_0",hit.point,.28f,0);return;
            }
            string cue=enemy!=null ? surface==CombatSurface.Metal ? "enemy_metal_hit" : "enemy_chitin_hit"
                : SurfaceCues[(int)surface];
            CombatAudio.Play(transform,cue,hit.point,enemy!=null ? .36f : .28f,0,Random.Range(.94f,1.07f));
            if(enemy!=null || marks[0]==null) return;
            Mark mark=marks[markCursor++%marks.Length];mark.Life=mark.Duration=12f;
            mark.Contact=hit.collider;
            mark.Color=surface==CombatSurface.Chitin ? new Color(.19f,.25f,.055f,.65f) : surface==CombatSurface.Metal ? new Color(.025f,.025f,.027f,.8f)
                : surface==CombatSurface.Wood ? new Color(.11f,.07f,.028f,.7f) : new Color(.13f,.11f,.08f,.65f);
            Vector3 normal=hit.normal.sqrMagnitude>.1f ? hit.normal.normalized : Vector3.up;
            mark.Renderer.transform.SetPositionAndRotation(hit.point+normal*.012f,Quaternion.LookRotation(normal)*Quaternion.Euler(0,0,Random.Range(0,360f)));
            mark.Renderer.transform.localScale=Vector3.one*(surface==CombatSurface.Metal ? .105f : .24f);
            properties.SetColor("_BaseColor",mark.Color);mark.Renderer.SetPropertyBlock(properties);mark.Renderer.enabled=true;
        }
        private void Update()
        {
            if(context==null || context.Game.State!=GameState.Playing) return;
            foreach(Mark mark in marks)
            {
                if(mark==null || mark.Life<=0f) continue;
                if(mark.Contact==null || !mark.Contact.enabled || !mark.Contact.gameObject.activeInHierarchy)
                {mark.Life=0;mark.Renderer.enabled=false;continue;}
                mark.Life-=Time.deltaTime;
                if(mark.Life<=0f) {mark.Renderer.enabled=false;continue;}
                Color color=mark.Color;color.a*=Mathf.Clamp01(mark.Life/3f);properties.SetColor("_BaseColor",color);mark.Renderer.SetPropertyBlock(properties);
            }
            PlayerController player=context.Player;if(player==null) return;
            if(observed!=player)
            {
                observed=player;previousPosition=player.transform.position;previousHealth=player.Health;previousReload=0;
                airborne=player.IsAirborne;stepDistance=0f;wasReloading=throwing=false;
            }
            Vector3 delta=player.transform.position-previousPosition;delta.y=0;
            if(player.Health<previousHealth && Time.time>=nextHurt)
            {CombatAudio.Play(transform,"player_hurt",player.transform.position,.55f,3);nextHurt=Time.time+.38f;}
            previousHealth=player.Health;
            if(!player.IsAlive) {previousPosition=player.transform.position;return;}
            if(!player.IsAirborne && airborne && previousVertical<-2f)
            {CombatAudio.Play(transform,"landing",player.transform.position,Mathf.Clamp01(-previousVertical*.07f),2);stepDistance=0f;}
            bool canStep=!player.IsAirborne && !player.IsDiving && !player.IsDiveLanding && player.MovementSpeed>.35f && delta.sqrMagnitude<4f;
            if(canStep)
            {
                stepDistance+=delta.magnitude;
                float stride=player.IsRunning ? 2.65f : Mathf.Lerp(1.25f,1.85f,Mathf.Clamp01(player.MovementSpeed/5.2f));
                if(stepDistance>=stride) {stepDistance%=stride;Step(player);}
            }
            else stepDistance=0;
            WeaponSystem weapon=player.Weapon;
            if(weapon!=null)
            {
                if(weapon.IsReloading)
                {
                    if(!wasReloading) previousReload=0;
                    if(previousReload<.12f && weapon.ReloadProgress>=.12f) CombatAudio.Play(transform,"reload_out",player.transform.position,.47f,2);
                    if(previousReload<.57f && weapon.ReloadProgress>=.57f) CombatAudio.Play(transform,"reload_in",player.transform.position,.52f,2);
                    if(previousReload<.82f && weapon.ReloadProgress>=.82f) CombatAudio.Play(transform,"reload_bolt",player.transform.position,.48f,2);
                    previousReload=weapon.ReloadProgress;
                }
                wasReloading=weapon.IsReloading;
            }
            if(throwing && !player.IsHandThrowing) CombatAudio.Play(transform,"throw_release",player.transform.position,.35f,2);
            throwing=player.IsHandThrowing;airborne=player.IsAirborne;previousVertical=player.VerticalSpeed;previousPosition=player.transform.position;
        }
        private void Step(PlayerController player)
        {
            string surface=player.WaterImmersionDepth>.08f ? "water" : "dirt";
            Vector3 position=player.transform.position+player.transform.right*((stepVariant%2)==0 ? -.12f : .12f);
            if(surface!="water")
            {
                int count=Physics.RaycastNonAlloc(position+Vector3.up*.6f,Vector3.down,groundHits,1.6f,~0,QueryTriggerInteraction.Ignore);
                float nearest=float.MaxValue;int found=-1;
                for(int i=0;i<count;i++) if(!groundHits[i].collider.transform.IsChildOf(player.transform) && groundHits[i].distance<nearest) {nearest=groundHits[i].distance;found=i;}
                if(found>=0) {CombatSurface type=SurfaceAt(groundHits[found]);surface=type==CombatSurface.Metal ? "metal" : type==CombatSurface.Stone ? "rock" : "dirt";}
            }
            CombatAudio.Play(transform,"step_"+surface+"_"+(stepVariant++%2),position,player.IsRunning ? .43f : .28f,1,Random.Range(.95f,1.06f));FootstepCount++;
        }
        private void OnDestroy() {if(markMesh!=null) Destroy(markMesh);if(markMaterial!=null) Destroy(markMaterial);}
    }
}
