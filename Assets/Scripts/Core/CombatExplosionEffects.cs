using UnityEngine;
using UnityEngine.Rendering;

namespace MiniHelldivers
{
    // Three emitters and two lights replace nine temporary objects per explosion.
    internal sealed class CombatExplosionEffects : MonoBehaviour
    {
        private ParticleSystem fire,dust,debris;
        private Material glow,smoke;
        private readonly Light[] lights=new Light[2];
        private readonly float[] life=new float[2];
        internal const int ParticlesPerFrame=240;
        private int budgetFrame=-1,particlesRemaining;
        internal int BurstCount {get;private set;}
        internal int LiveParticles {get {return fire.particleCount+dust.particleCount+debris.particleCount;}}
        internal static CombatExplosionEffects Get(Transform root)
        {if(root==null) return null;var effect=root.GetComponent<CombatExplosionEffects>();return effect!=null ? effect : root.gameObject.AddComponent<CombatExplosionEffects>();}
        private void Awake()
        {
            glow=new Material(Shader.Find("MiniHelldivers/ShotGlow"));glow.SetColor("_BaseColor",Color.white);
            smoke=new Material(Shader.Find("MiniHelldivers/IndustrialSmoke"));
            fire=Emitter("Pooled blast flash",glow,.26f,768);dust=Emitter("Pooled blast dust",smoke,1.6f,1024);
            debris=Emitter("Pooled blast sparks",glow,.65f,1024);var gravity=debris.main;gravity.gravityModifier=1f;
            var renderer=debris.GetComponent<ParticleSystemRenderer>();renderer.renderMode=ParticleSystemRenderMode.Stretch;renderer.lengthScale=1.8f;renderer.velocityScale=.025f;
            for(int i=0;i<2;i++)
            {
                lights[i]=new GameObject("Shared explosion light "+i).AddComponent<Light>();lights[i].transform.SetParent(transform,false);
                lights[i].type=LightType.Point;lights[i].shadows=LightShadows.None;lights[i].enabled=false;
            }
        }
        private ParticleSystem Emitter(string name,Material material,float lifetime,int maximum)
        {
            ParticleSystem particles=new GameObject(name).AddComponent<ParticleSystem>();particles.transform.SetParent(transform,false);
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=particles.main;main.loop=true;main.startLifetime=lifetime;main.startSpeed=0;main.maxParticles=maximum;
            main.simulationSpace=ParticleSystemSimulationSpace.World;main.playOnAwake=false;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=particles.emission;emission.enabled=false;var shape=particles.shape;shape.enabled=false;
            var fade=particles.colorOverLifetime;fade.enabled=true;Gradient gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.8f,.15f),new GradientAlphaKey(0,1)});fade.color=gradient;
            var size=particles.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.55f,1,1.9f));
            var renderer=particles.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            particles.Play();return particles;
        }
        private void Emit(ParticleSystem system,Vector3 point,Vector3 velocity,Color color,float size,float duration)
        {if(particlesRemaining<=0)return;particlesRemaining--;system.Emit(new ParticleSystem.EmitParams{position=point,velocity=velocity,startColor=color,startSize=size,startLifetime=duration},1);}
        internal void Burst(Vector3 point,Color color,float radius)
        {
            BurstCount++;
            PlayerController player=GameManager.Instance!=null ? GameManager.Instance.Player : null;
            float distance=player!=null ? Vector3.Distance(point,player.transform.position) : 0;
            CombatAudio.Play(transform,"explosion",point,Mathf.Clamp(radius*.085f,.35f,1f),3,Mathf.Clamp(1.12f-radius*.012f,.8f,1.1f));
            if(distance>155f) return;
            if(budgetFrame!=Time.frameCount) {budgetFrame=Time.frameCount;particlesRemaining=ParticlesPerFrame;}
            if(particlesRemaining<=0) return;
            float scale=Mathf.Clamp(radius,.3f,24f),quality=distance>75f ? .45f : 1f;
            Color hot=Color.Lerp(new Color(1f,.52f,.15f,1),color,.25f);hot.a=.9f;
            for(int i=0;i<Mathf.CeilToInt(12*quality);i++)
            {
                Vector3 direction=Random.onUnitSphere;direction.y=Mathf.Abs(direction.y)*.65f+.2f;
                Emit(fire,point+direction*scale*.12f,direction*scale*2.1f,hot,scale*.4f,Random.Range(.16f,.32f));
            }
            for(int i=0;i<Mathf.CeilToInt(18*quality);i++)
            {
                Vector3 direction=Random.onUnitSphere;direction.y=Mathf.Abs(direction.y)*.5f;
                Emit(dust,point+direction*scale*.25f,direction*scale*.6f+Vector3.up*.45f,new Color(.31f,.29f,.25f,.38f),scale*.32f,Random.Range(1.1f,1.8f));
            }
            for(int i=0;i<Mathf.CeilToInt(24*quality);i++)
            {
                Vector3 direction=Random.onUnitSphere;direction.y=Mathf.Abs(direction.y)+.15f;
                Emit(debris,point,direction*Random.Range(3f,8f)*Mathf.Sqrt(scale),new Color(1f,.62f,.25f,.85f),Random.Range(.025f,.055f),Random.Range(.35f,.7f));
            }
            if(distance<48f)
            {
                int index=life[0]<life[1] ? 0 : 1;life[index]=.18f;lights[index].transform.position=point+Vector3.up*.3f;
                lights[index].color=hot;lights[index].range=Mathf.Min(28f,scale*2.8f);lights[index].enabled=true;
            }
        }
        private void Update()
        {for(int i=0;i<2;i++) {life[i]-=Time.deltaTime;lights[i].enabled=life[i]>0;lights[i].intensity=8f*Mathf.Clamp01(life[i]/.18f);}}
        private void OnDestroy() {if(glow!=null) Destroy(glow);if(smoke!=null) Destroy(smoke);}
    }
}
