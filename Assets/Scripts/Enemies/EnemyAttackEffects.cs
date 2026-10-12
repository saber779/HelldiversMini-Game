using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    internal enum EnemyShotStyle { Plasma, HeavyPlasma, Acid, Rocket, Cannon }

    // Shared world-space emitters and two brief lights for an entire battle.
    internal sealed class EnemyAttackEffects : MonoBehaviour
    {
        internal const int ProjectileLimit = 96;
        private readonly List<EnemyProjectile> pool=new List<EnemyProjectile>();
        private ParticleSystem flashes, sparks, smoke, droplets, residue;
        private readonly Light[] lights=new Light[2];
        private readonly float[] lightLife=new float[2];
        internal Material BoltMaterial { get; private set; }
        internal Material AcidMaterial { get; private set; }
        internal Material RocketMaterial { get; private set; }
        internal Mesh RoundMesh { get; private set; }
        internal Mesh RocketMesh { get; private set; }
        private Material glowMaterial, smokeMaterial;
        internal int PoolSize { get { return pool.Count; } }
        internal int ActiveProjectiles { get { int count=0; foreach(var p in pool) if(p!=null && p.Flying) count++; return count; } }

        internal static EnemyAttackEffects Get(Transform root)
        {
            if(root==null && GameManager.Instance!=null && GameManager.Instance.Player!=null)
                root=GameManager.Instance.Player.transform.parent;
            if(root==null) root=new GameObject("Standalone enemy effects").transform;
            EnemyAttackEffects result=root.GetComponent<EnemyAttackEffects>();
            return result!=null ? result : root.gameObject.AddComponent<EnemyAttackEffects>();
        }
        internal static EnemyShotStyle StyleFor(EnemyKind kind)
        {
            switch(kind)
            {
                case EnemyKind.BileSpewer: return EnemyShotStyle.Acid;
                case EnemyKind.RocketTrooper:
                case EnemyKind.RocketDevastator: return EnemyShotStyle.Rocket;
                case EnemyKind.AnnihilatorTank: return EnemyShotStyle.Cannon;
                case EnemyKind.Devastator:
                case EnemyKind.ScoutStrider:
                case EnemyKind.Gunship: return EnemyShotStyle.HeavyPlasma;
                default: return EnemyShotStyle.Plasma;
            }
        }
        private void Awake()
        {
            BoltMaterial=new Material(Shader.Find("MiniHelldivers/EnemyBoltGlow"));
            glowMaterial=new Material(Shader.Find("MiniHelldivers/ShotGlow"));
            smokeMaterial=new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
            AcidMaterial=RuntimeAssets.GetMaterial("enemy_wet_acid",new Color(.34f,.57f,.065f),.05f,.92f,.38f);
            RocketMaterial=RuntimeAssets.GetMaterial("enemy_missile_casing",new Color(.19f,.22f,.24f),.8f,.58f);
            RoundMesh=BuildDroplet();
            RocketMesh=BuildRocket();
            flashes=Emitter("Enemy muzzle and blast glow",glowMaterial,.1f,.15f,768);
            sparks=Emitter("Enemy impact hot fragments",glowMaterial,.3f,.02f,1024);
            var main=sparks.main; main.gravityModifier=.65f;
            var renderer=sparks.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode=ParticleSystemRenderMode.Stretch; renderer.lengthScale=2.3f; renderer.velocityScale=.035f;
            smoke=Emitter("Enemy exhaust and impact smoke",smokeMaterial,.9f,.22f,768);
            var size=smoke.sizeOverLifetime; size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0f,.5f,1f,3f));
            droplets=Emitter("Bile spray and falling droplets",AcidMaterial,.5f,.04f,1024);
            renderer=droplets.GetComponent<ParticleSystemRenderer>(); renderer.renderMode=ParticleSystemRenderMode.Mesh; renderer.mesh=RoundMesh;
            main=droplets.main; main.gravityModifier=.8f;
            residue=Emitter("Bile impact mist",smokeMaterial,.85f,.2f,512);
            size=residue.sizeOverLifetime; size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0f,.6f,1f,2.1f));
            for(int i=0;i<lights.Length;i++)
            {
                lights[i]=new GameObject("Enemy brief impact illumination").AddComponent<Light>();
                lights[i].transform.SetParent(transform,false); lights[i].shadows=LightShadows.None;
                lights[i].type=LightType.Point; lights[i].enabled=false;
            }
        }
        private ParticleSystem Emitter(string label,Material material,float lifetime,float size,int maximum)
        {
            var obj=new GameObject(label); obj.transform.SetParent(transform,false);
            ParticleSystem system=obj.AddComponent<ParticleSystem>(); system.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=system.main; main.loop=true; main.duration=1f; main.playOnAwake=false; main.startLifetime=lifetime;
            main.startSize=size; main.startSpeed=0f; main.maxParticles=maximum;
            main.simulationSpace=ParticleSystemSimulationSpace.World; main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=system.emission; emission.enabled=false;
            var shape=system.shape; shape.enabled=false;
            var fade=system.colorOverLifetime; fade.enabled=true;
            Gradient gradient=new Gradient(); gradient.SetKeys(new[]{new GradientColorKey(Color.white,0f),new GradientColorKey(Color.white,1f)},
                new[]{new GradientAlphaKey(1f,0f),new GradientAlphaKey(.65f,.3f),new GradientAlphaKey(0f,1f)}); fade.color=gradient;
            var renderer=system.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            system.Play(); return system;
        }
        private static void Emit(ParticleSystem system,Vector3 position,Vector3 velocity,Color color,float size,float lifetime)
        {
            var particle=new ParticleSystem.EmitParams {position=position,velocity=velocity,startColor=color,
                startSize=size,startLifetime=lifetime,rotation3D=Random.insideUnitSphere*180f}; system.Emit(particle,1);
        }
        internal EnemyProjectile Acquire()
        {
            for(int i=0;i<pool.Count;i++) if(pool[i]!=null && !pool[i].gameObject.activeSelf) return pool[i];
            if (pool.Count >= ProjectileLimit) return null;
            var obj=new GameObject("Enemy Projectile"); obj.transform.SetParent(transform,false);
            var projectile=obj.AddComponent<EnemyProjectile>(); projectile.Build(this); pool.Add(projectile); return projectile;
        }
        internal void Prewarm(int count)
        {
            count = Mathf.Clamp(count, 0, ProjectileLimit);
            for(int i=pool.Count;i<count;i++)
            {
                var obj=new GameObject("Enemy Projectile"); obj.transform.SetParent(transform,false);
                var projectile=obj.AddComponent<EnemyProjectile>(); projectile.Build(this); projectile.Retire(); pool.Add(projectile);
            }
        }
        internal void Muzzle(Vector3 position,Vector3 direction,EnemyShotStyle style)
        {
            CombatAudio.Play(transform,style==EnemyShotStyle.Acid ? "bug_spit" : style==EnemyShotStyle.Rocket ? "robot_rocket"
                : style==EnemyShotStyle.Cannon || style==EnemyShotStyle.HeavyPlasma ? "robot_heavy" : "robot_shot",position,.58f,2);
            if(style==EnemyShotStyle.Acid)
            {
                for(int i=0;i<9;i++) Emit(droplets,position,direction*Random.Range(3f,7f)+Random.insideUnitSphere*.8f,
                    new Color(.72f,.85f,.16f),Random.Range(.025f,.065f),Random.Range(.12f,.32f));
                Emit(residue,position,direction*1.5f,new Color(.48f,.61f,.12f,.28f),.2f,.28f); return;
            }
            bool rocket=style==EnemyShotStyle.Rocket, cannon=style==EnemyShotStyle.Cannon;
            Color color=rocket || cannon ? new Color(1f,.55f,.12f) : new Color(1f,.12f,.035f);
            float scale=cannon ? 2.6f : rocket ? 1.6f : style==EnemyShotStyle.HeavyPlasma ? 1.3f : 1f;
            for(int i=0;i<4;i++) Emit(flashes,position+direction*i*.06f*scale,direction*.5f,color,(.16f-i*.024f)*scale,.065f+i*.008f);
            Emit(smoke,position,direction*.5f+Vector3.up*.3f,new Color(.39f,.38f,.36f,.24f),.13f*scale,.5f);
            if(rocket) for(int i=0;i<5;i++) Emit(smoke,position-direction*.16f,-direction*Random.Range(1.5f,3f)+Random.insideUnitSphere*.4f,
                new Color(.56f,.54f,.49f,.42f),.22f,.8f);
            Illuminate(position,color,scale*.5f,.075f,3f*scale);
        }
        internal void Flight(EnemyShotStyle style,Vector3 previous,Vector3 next,Vector3 direction,ref float spacing)
        {
            if(style!=EnemyShotStyle.Rocket && style!=EnemyShotStyle.Acid) return;
            float length=Vector3.Distance(previous,next), interval=style==EnemyShotStyle.Rocket ? .32f : .42f;
            if(length<.0001f) return;
            float first=interval-spacing; int emitted=0;
            for(float along=first;along<=length && emitted<18;along+=interval,emitted++)
            {
                Vector3 point=Vector3.Lerp(previous,next,along/length);
                if(style==EnemyShotStyle.Rocket)
                {
                    Emit(smoke,point-direction*.19f,Vector3.up*.23f+Random.insideUnitSphere*.12f,new Color(.54f,.52f,.48f,.31f),.14f,.85f);
                    Emit(flashes,point-direction*.17f,-direction*.6f,new Color(1f,.45f,.04f,.8f),.14f,.07f);
                }
                else Emit(droplets,point,Random.insideUnitSphere*.75f-direction*.3f,new Color(.7f,.86f,.18f),Random.Range(.018f,.035f),.38f);
            }
            spacing=Mathf.Repeat(spacing+length,interval);
        }
        internal void Impact(Vector3 position,Vector3 normal,EnemyShotStyle style,Color color)
        {
            Vector3 point=position+normal*.025f;
            if(style==EnemyShotStyle.Acid)
            {
                for(int i=0;i<22;i++) Emit(droplets,point,(normal*.9f+Random.insideUnitSphere)*Random.Range(1f,3.6f),
                    new Color(.69f,.83f,.16f),Random.Range(.025f,.08f),Random.Range(.25f,.7f));
                for(int i=0;i<5;i++) Emit(residue,point,normal*.35f+Random.insideUnitSphere*.5f,
                    new Color(.36f,.5f,.095f,.48f),Random.Range(.25f,.48f),.9f); return;
            }
            bool explosive=style==EnemyShotStyle.Rocket || style==EnemyShotStyle.Cannon;
            if(explosive) CombatAudio.Play(transform,"explosion",point,.64f,3,1.1f);
            float scale=style==EnemyShotStyle.Cannon ? 1.65f : explosive ? 1.3f : .55f;
            Color hot=explosive ? new Color(1f,.65f,.24f) : new Color(1f,.23f,.08f);
            Emit(flashes,point,normal*.4f,hot,scale*.75f,explosive ? .18f : .075f);
            for(int i=0;i<(explosive ? 22 : 8);i++) Emit(sparks,point,(normal+Random.insideUnitSphere*1.4f).normalized*Random.Range(2f,8f)*scale,
                new Color(1f,.65f,.3f),Random.Range(.013f,.026f)*scale,Random.Range(.18f,.44f));
            for(int i=0;i<(explosive ? 9 : 2);i++) Emit(smoke,point,normal*Random.Range(.3f,1.8f)+Random.insideUnitSphere*scale,
                new Color(.27f,.28f,.29f,explosive ? .62f : .25f),Random.Range(.16f,.38f)*scale,explosive ? 1.25f : .45f);
            Illuminate(point,hot,explosive ? 2f : .7f,explosive ? .12f : .06f,explosive ? 5f : 2f);
        }
        private void Illuminate(Vector3 position,Color color,float intensity,float duration,float range)
        {
            PlayerController player=GameManager.Instance!=null ? GameManager.Instance.Player : null;
            if(player==null || (player.transform.position-position).sqrMagnitude>32f*32f) return;
            int index=lightLife[0]<=lightLife[1] ? 0 : 1;
            Light light=lights[index]; light.transform.position=position; light.color=color;
            light.intensity=intensity; light.range=range; light.enabled=true; lightLife[index]=duration;
        }
        private void Update()
        {
            bool playing=GameManager.Instance!=null && GameManager.Instance.State==GameState.Playing;
            for(int i=0;i<lights.Length;i++) {lightLife[i]-=Time.deltaTime; lights[i].enabled=playing && lightLife[i]>0f;}
            if(playing || GameManager.Instance!=null && GameManager.Instance.State==GameState.Paused) return;
            foreach(var projectile in pool) if(projectile!=null && projectile.gameObject.activeSelf) projectile.Retire();
            flashes.Clear(); sparks.Clear(); smoke.Clear(); droplets.Clear(); residue.Clear();
        }
        private void OnDestroy() {Destroy(BoltMaterial); Destroy(glowMaterial); Destroy(smokeMaterial); Destroy(RocketMesh); Destroy(RoundMesh);}
        private static Mesh BuildDroplet()
        {
            const int sides=8, rings=5;
            var vertices=new Vector3[(sides+1)*(rings+1)]; var normals=new Vector3[vertices.Length];
            var triangles=new int[sides*rings*6];
            for(int ring=0;ring<=rings;ring++) for(int side=0;side<=sides;side++)
            {
                float a=ring*Mathf.PI/rings,b=side*Mathf.PI*2f/sides;
                int index=ring*(sides+1)+side;
                normals[index]=new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b));
                vertices[index]=normals[index]*.5f;
            }
            for(int ring=0;ring<rings;ring++) for(int side=0;side<sides;side++)
            {
                int a=ring*(sides+1)+side,b=a+1,c=a+sides+1,d=c+1,index=(ring*sides+side)*6;
                triangles[index]=a; triangles[index+1]=b; triangles[index+2]=c;
                triangles[index+3]=b; triangles[index+4]=d; triangles[index+5]=c;
            }
            return new Mesh {name="Shared low polygon wet droplet",vertices=vertices,normals=normals,triangles=triangles};
        }
        private static Mesh BuildRocket()
        {
            const int sides=10;
            var vertices=new List<Vector3>(); var normals=new List<Vector3>(); var triangles=new List<int>();
            for(int ring=0;ring<3;ring++)
            {
                float z=ring==0 ? -.2f : ring==1 ? .15f : .28f, radius=ring==2 ? .002f : .045f;
                for(int i=0;i<sides;i++)
                {
                    float angle=i*Mathf.PI*2f/sides; Vector3 n=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
                    vertices.Add(n*radius+Vector3.forward*z); normals.Add(n);
                }
            }
            for(int ring=0;ring<2;ring++) for(int i=0;i<sides;i++)
            {
                int a=ring*sides+i,b=ring*sides+(i+1)%sides,c=a+sides,d=b+sides; triangles.AddRange(new[]{a,b,c,b,d,c});
            }
            for(int fin=0;fin<4;fin++)
            {
                Vector3 side=Quaternion.AngleAxis(fin*90f,Vector3.forward)*Vector3.right; int start=vertices.Count;
                vertices.Add(side*.04f-Vector3.forward*.18f); vertices.Add(side*.11f-Vector3.forward*.19f); vertices.Add(side*.04f-Vector3.forward*.02f);
                normals.Add(Vector3.up); normals.Add(Vector3.up); normals.Add(Vector3.up); triangles.AddRange(new[]{start,start+1,start+2,start+2,start+1,start});
            }
            var mesh=new Mesh{name="Reusable finned enemy missile"}; mesh.SetVertices(vertices); mesh.SetNormals(normals);
            mesh.SetTriangles(triangles,0); mesh.RecalculateBounds(); return mesh;
        }
    }
}
