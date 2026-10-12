using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    // Persistent world-space emitters and reusable projectiles avoid allocations during bursts.
    internal sealed class ShootingEffects : MonoBehaviour
    {
        private sealed class Beam
        { internal LineRenderer Line; internal float Life, Duration; internal Color Color; }
        private readonly List<PlayerProjectile> bullets = new List<PlayerProjectile>();
        private readonly List<Beam> beams = new List<Beam>();
        private ParticleSystem smoke, sparks, dust, casings, flame;
        private MeshRenderer flash;
        private MaterialPropertyBlock flashProperties;
        private Color flashColor;
        private Light muzzleLight;
        private float flashTime;
        private Material glow, smokeMaterial;
        private Mesh casingMesh, muzzleMesh;
        internal int ProjectilePoolSize { get { return bullets.Count; } }
        internal int ActiveProjectiles { get { int n=0; foreach(PlayerProjectile bullet in bullets) if(bullet.Flying) n++; return n; } }
        internal static ShootingEffects Get(Transform root)
        {
            ShootingEffects effects = root.GetComponent<ShootingEffects>();
            if (effects == null) effects = root.gameObject.AddComponent<ShootingEffects>();
            return effects;
        }
        private void Awake()
        {
            glow = new Material(Shader.Find("MiniHelldivers/ShotGlow")); glow.SetColor("_BaseColor",Color.white);
            smokeMaterial = new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
            // Crossed flame tongues face out of the bore in world space, rather
            // than leaving a stretched billboard trailing back along the barrel.
            muzzleMesh=MakeMuzzleFlame();
            GameObject burst=new GameObject("Gunpowder flame");burst.transform.SetParent(transform,false);
            burst.AddComponent<MeshFilter>().sharedMesh=muzzleMesh;flash=burst.AddComponent<MeshRenderer>();
            flash.sharedMaterial=glow;flash.shadowCastingMode=ShadowCastingMode.Off;flash.receiveShadows=false;flash.enabled=false;
            flashProperties=new MaterialPropertyBlock();
            smoke=Emitter("Muzzle smoke",smokeMaterial,.48f,.12f,512); SetFade(smoke,new Color(.55f,.5f,.42f,.25f),new Color(.25f,.27f,.29f,.1f));
            var size=smoke.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0f,.5f,1f,3.2f));
            sparks=Emitter("Impact sparks",glow,.22f,.016f,1024);
            var sparkMain=sparks.main; sparkMain.gravityModifier=.7f;
            var sparkRenderer=sparks.GetComponent<ParticleSystemRenderer>(); sparkRenderer.renderMode=ParticleSystemRenderMode.Stretch;
            sparkRenderer.lengthScale=2f; sparkRenderer.velocityScale=.04f; SetFade(sparks,Color.white,new Color(1f,.22f,.02f));
            dust=Emitter("Impact dust",smokeMaterial,.5f,.13f,512); SetFade(dust,Color.white,Color.white);
            size=dust.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0f,.3f,1f,2.4f));
            casings=Emitter("Ejected brass",RuntimeAssets.GetMaterial("spent_brass",new Color(.58f,.38f,.12f),.82f,.45f),1.5f,1f,256);
            casingMesh=MakeCasing(); var caseRenderer=casings.GetComponent<ParticleSystemRenderer>();
            caseRenderer.renderMode=ParticleSystemRenderMode.Mesh; caseRenderer.mesh=casingMesh;
            var caseMain=casings.main; caseMain.gravityModifier=1f; caseMain.startRotation3D=true;
            var rotation=casings.rotationOverLifetime; rotation.enabled=true; rotation.separateAxes=true;
            rotation.x=15f; rotation.y=9f; rotation.z=12f;
            var collision=casings.collision; collision.enabled=true; collision.type=ParticleSystemCollisionType.World;
            collision.mode=ParticleSystemCollisionMode.Collision3D; collision.quality=ParticleSystemCollisionQuality.Low;
            collision.bounce=.25f; collision.dampen=.55f; collision.lifetimeLoss=.1f; collision.radiusScale=.04f;
            flame=Emitter("Fuel flame",glow,.3f,.26f,512); SetFade(flame,new Color(1f,.85f,.22f,.65f),new Color(1f,.12f,.01f,0f));
            size=flame.sizeOverLifetime; size.enabled=true; size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0f,.4f,1f,2.5f));
            muzzleLight=new GameObject("Shot illumination").AddComponent<Light>(); muzzleLight.transform.SetParent(transform,false);
            muzzleLight.type=LightType.Point; muzzleLight.shadows=LightShadows.None; muzzleLight.range=2.5f; muzzleLight.enabled=false;
        }
        private ParticleSystem Emitter(string name,Material material,float lifetime,float size,int maximum)
        {
            var obj=new GameObject(name); obj.transform.SetParent(transform,false);
            ParticleSystem particles=obj.AddComponent<ParticleSystem>(); particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main; main.loop=true; main.duration=1f; main.startLifetime=lifetime; main.startSpeed=0f;
            main.startSize=size; main.maxParticles=maximum; main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.playOnAwake=false; main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=particles.emission; emission.enabled=false;
            var shape=particles.shape; shape.enabled=false;
            var renderer=particles.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            particles.Play();
            return particles;
        }
        private static void SetFade(ParticleSystem particles,Color start,Color end)
        {
            var fade=particles.colorOverLifetime; fade.enabled=true; Gradient gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(start,0f),new GradientColorKey(end,.65f)},
                new[]{new GradientAlphaKey(start.a,0f),new GradientAlphaKey(start.a*.6f,.3f),
                    new GradientAlphaKey(end.a*.25f,.65f),new GradientAlphaKey(0f,1f)});
            fade.color=gradient;
        }
        private static void Emit(ParticleSystem system,Vector3 position,Vector3 velocity,Color color,float size,float life)
        {
            var particle=new ParticleSystem.EmitParams {position=position,velocity=velocity,startColor=color,startSize=size,startLifetime=life,
                rotation3D=Random.insideUnitSphere*180f};
            system.Emit(particle,1);
        }
        internal void Muzzle(Transform muzzle,Vector3 direction,WeaponType type,Transform breech)
        {
            Vector3 origin=muzzle.position, forward=direction.normalized;
            bool energy=type==WeaponType.TacticalLaserCannon || type==WeaponType.TacticalArcThrower || type==WeaponType.PrimaryScorcher || type==WeaponType.TacticalRailgun;
            Color color=energy ? GameContent.GetWeapon(type).Accent : new Color(1f,.72f,.28f);
            bool heavy=type==WeaponType.TacticalAutocannon || type==WeaponType.TacticalAntiMaterielRifle || type==WeaponType.PrimaryPunisher;
            float scale=heavy ? 1.6f : 1f;
            flash.transform.SetPositionAndRotation(origin+forward*.012f,
                Quaternion.LookRotation(forward)*Quaternion.AngleAxis(Random.Range(0f,360f),Vector3.forward));
            flash.transform.localScale=Vector3.one*scale*Random.Range(.9f,1.1f);
            flashColor=color;flashProperties.SetColor("_BaseColor",color);flash.SetPropertyBlock(flashProperties);flash.enabled=true;
            if(!energy && type!=WeaponType.TacticalFlamethrower)
            {
                Emit(smoke,origin,forward*1.3f+Vector3.up*.45f,Color.white,.14f,.42f);
                bool eject=type!=WeaponType.SecondarySenator && type!=WeaponType.TacticalGrenadeLauncher
                    && type!=WeaponType.TacticalRecoillessRifle && type!=WeaponType.TacticalCommando;
                if(eject)
                {
                    Vector3 port=(breech!=null ? breech.position : origin-forward*.55f)+muzzle.right*.025f;
                    Emit(casings,port,muzzle.right*Random.Range(1.7f,2.7f)+Vector3.up*Random.Range(1f,1.7f),Color.white,
                        GameContent.GetWeaponSlot(type)==WeaponSlot.Secondary ? .75f : heavy ? 1.7f : 1f,1.5f);
                }
            }
            muzzleLight.transform.position=origin+forward*.08f; muzzleLight.color=color;
            muzzleLight.intensity=heavy ? 1.1f : .6f; muzzleLight.enabled=true; flashTime=.055f;
        }
        internal PlayerProjectile Fire(PlayerController owner,WeaponSpec spec,WeaponType type,Vector3 origin,Vector3 direction,float range)
        {
            PlayerProjectile projectile=bullets.Find(p=>!p.Flying);
            if(projectile==null)
            {
                GameObject obj=new GameObject("Player projectile"); obj.transform.SetParent(transform,false);
                projectile=obj.AddComponent<PlayerProjectile>();
                projectile.Build(glow,RuntimeAssets.GetMaterial("bullet_copper",new Color(.65f,.4f,.16f),.85f,.5f)); bullets.Add(projectile);
            }
            projectile.Launch(owner,spec,type,origin,direction,range); return projectile;
        }
        internal void BeamShot(Vector3 origin,Vector3 end,WeaponType type)
        {
            if(type==WeaponType.TacticalFlamethrower)
            {
                Vector3 direction=(end-origin).normalized;
                for(int i=0;i<8;i++) Emit(flame,origin+direction*i*.09f,direction*26f+Random.insideUnitSphere*1.3f,Color.white,.18f,.28f);
                return;
            }
            Beam beam=beams.Find(b=>b.Life<=0f);
            if(beam==null)
            {
                LineRenderer line=new GameObject("Energy beam").AddComponent<LineRenderer>(); line.transform.SetParent(transform,false);
                line.sharedMaterial=glow; line.shadowCastingMode=ShadowCastingMode.Off; line.receiveShadows=false;
                beam=new Beam{Line=line}; beams.Add(beam);
            }
            bool arc=type==WeaponType.TacticalArcThrower; beam.Line.gameObject.SetActive(true);
            beam.Line.positionCount=arc ? 13 : 2; Vector3 side=Vector3.Cross((end-origin).normalized,Vector3.up);
            for(int i=0;i<beam.Line.positionCount;i++)
            {
                float t=i/(float)(beam.Line.positionCount-1); Vector3 position=Vector3.Lerp(origin,end,t);
                if(arc && i>0 && i<12) position+=(side*Random.Range(-.16f,.16f)+Vector3.up*Random.Range(-.12f,.12f));
                beam.Line.SetPosition(i,position);
            }
            beam.Color=arc ? new Color(.45f,.82f,1f) : new Color(1f,.22f,.06f);
            beam.Line.startColor=beam.Line.endColor=beam.Color; beam.Line.startWidth=arc ? .024f : .022f;
            beam.Line.endWidth=beam.Line.startWidth*.6f; beam.Life=beam.Duration=arc ? .12f : .14f;
        }
        internal void Impact(RaycastHit hit,EnemyController enemy)
        {
            CombatSurface surface=CombatPresentation.SurfaceAt(hit,enemy);
            HitParticles(hit.point,hit.normal,surface==CombatSurface.Metal,surface==CombatSurface.Chitin,surface);
            CombatPresentation presentation=CombatPresentation.Get(transform);
            if(presentation!=null) presentation.SurfaceImpact(hit,enemy);
        }
        internal void HitParticles(Vector3 position,Vector3 normal,bool metal,bool organic,CombatSurface? surface=null)
        {
            if(surface==null && (metal || organic)) CombatAudio.Play(transform,metal ? "enemy_metal_hit" : "enemy_chitin_hit",position,.36f,0,Random.Range(.94f,1.07f));
            if(surface==CombatSurface.Water) return;
            Color residue=organic || metal ? metal ? new Color(.4f,.38f,.32f,.6f) : new Color(.36f,.53f,.12f,.7f)
                : surface==CombatSurface.Wood ? new Color(.47f,.29f,.11f,.55f) : surface==CombatSurface.Stone
                ? new Color(.43f,.45f,.45f,.5f) : new Color(.4f,.34f,.23f,.55f);
            Vector3 point=position+normal*.015f;
            for(int i=0;i<(metal ? 12 : 5);i++)
            {
                Vector3 direction=(normal+Random.insideUnitSphere*.8f).normalized;
                Emit(metal ? sparks : dust,point,direction*Random.Range(1f,metal ? 6f : 2f),metal ? new Color(1f,.7f,.2f) : residue,
                    metal ? .018f : .06f,metal ? .2f : .4f);
            }
            Emit(dust,point,normal*.45f+Vector3.up*.15f,residue,.16f,.48f);
        }
        private void Update()
        {
            flashTime-=Time.deltaTime;
            if(flashTime<=0f) {muzzleLight.enabled=false;flash.enabled=false;}
            else
            {
                Color color=flashColor;color.a=Mathf.Clamp01(flashTime/.055f);
                flashProperties.SetColor("_BaseColor",color);flash.SetPropertyBlock(flashProperties);
            }
            foreach(Beam beam in beams)
            {
                if(beam.Life<=0f) continue;
                beam.Life-=Time.deltaTime;
                Color color=beam.Color; color.a=Mathf.Clamp01(beam.Life/beam.Duration);
                beam.Line.startColor=beam.Line.endColor=color;
                if(beam.Life<=0f) beam.Line.gameObject.SetActive(false);
            }
        }
        private static Mesh MakeMuzzleFlame()
        {
            const int planes=4;
            Vector3[] vertices=new Vector3[planes*6];Vector2[] uv=new Vector2[vertices.Length];
            int[] triangles=new int[planes*12];Color[] colors=new Color[vertices.Length];
            for(int plane=0;plane<planes;plane++)
            {
                Vector3 side=Quaternion.AngleAxis(plane*45f,Vector3.forward)*Vector3.right;
                int v=plane*6,t=plane*12;
                for(int row=0;row<3;row++)
                {
                    float z=row==0 ? 0f : row==1 ? .08f : .27f;
                    float width=row==0 ? .025f : row==1 ? .065f : .003f;
                    float textureY=row==0 ? .15f : row==1 ? .45f : 1f;
                    Color color=row<2 ? Color.white : new Color(1f,.25f,.025f,0f);
                    vertices[v+row*2]=Vector3.forward*z-side*width;vertices[v+row*2+1]=Vector3.forward*z+side*width;
                    uv[v+row*2]=new Vector2(0f,textureY);uv[v+row*2+1]=new Vector2(1f,textureY);
                    colors[v+row*2]=colors[v+row*2+1]=color;
                }
                for(int row=0;row<2;row++)
                {
                    int a=v+row*2,b=t+row*6;
                    triangles[b]=a;triangles[b+1]=a+1;triangles[b+2]=a+2;
                    triangles[b+3]=a+1;triangles[b+4]=a+3;triangles[b+5]=a+2;
                }
            }
            Mesh mesh=new Mesh{name="Muzzle flame tongues"};mesh.vertices=vertices;mesh.uv=uv;mesh.colors=colors;
            mesh.triangles=triangles;mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        private static Mesh MakeCasing()
        {
            const int sides=10; Vector3[] vertices=new Vector3[sides*2+2]; int[] triangles=new int[sides*12];
            for(int i=0;i<sides;i++)
            {
                float angle=i*Mathf.PI*2f/sides;
                vertices[i]=new Vector3(Mathf.Cos(angle)*.0045f,0f,Mathf.Sin(angle)*.0045f);
                vertices[i+sides]=vertices[i]+Vector3.up*.025f;
                int next=(i+1)%sides, t=i*12;
                triangles[t]=i;triangles[t+1]=i+sides;triangles[t+2]=next;
                triangles[t+3]=next;triangles[t+4]=i+sides;triangles[t+5]=next+sides;
                triangles[t+6]=sides*2;triangles[t+7]=i;triangles[t+8]=next;
                triangles[t+9]=sides*2+1;triangles[t+10]=next+sides;triangles[t+11]=i+sides;
            }
            vertices[sides*2+1]=Vector3.up*.025f;
            Mesh mesh=new Mesh{name="Spent cartridge"};mesh.vertices=vertices;mesh.triangles=triangles;mesh.RecalculateNormals();return mesh;
        }
        private void OnDestroy() { if(glow!=null) Destroy(glow); if(smokeMaterial!=null) Destroy(smokeMaterial); if(casingMesh!=null) Destroy(casingMesh); if(muzzleMesh!=null) Destroy(muzzleMesh); }
    }
}
