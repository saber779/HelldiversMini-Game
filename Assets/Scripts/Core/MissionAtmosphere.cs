using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MiniHelldivers
{
    // One palette drives world lighting, distance haze and the active URP stack.
    internal sealed class MissionAtmosphere : MonoBehaviour
    {
        internal static MissionAtmosphere Current {get;private set;}
        internal bool Robots {get;private set;}
        internal float DistanceDensity {get {return Robots ? .0065f : .0052f;}}
        internal float HazeIntensity {get {return Robots ? .42f : .36f;}}
        internal VolumeProfile Profile {get;private set;}
        internal void Initialize(bool robots)
        {
            Robots=robots;Current=this;
            var volume=gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=10f;
            Profile=ScriptableObject.CreateInstance<VolumeProfile>();Profile.name="Runtime faction atmosphere";
            volume.sharedProfile=Profile;
            var tone=Profile.Add<Tonemapping>();tone.mode.Override(TonemappingMode.Neutral);
            var color=Profile.Add<ColorAdjustments>();
            color.postExposure.Override(robots ? .18f : .25f);
            color.contrast.Override(robots ? 6f : 4f);
            color.saturation.Override(robots ? -8f : -3f);
            color.colorFilter.Override(robots ? new Color(.96f,.985f,1f) : new Color(1f,.99f,.94f));
            var bloom=Profile.Add<Bloom>();bloom.threshold.Override(1.05f);bloom.intensity.Override(.13f);bloom.scatter.Override(.58f);
            var vignette=Profile.Add<Vignette>();vignette.intensity.Override(.12f);vignette.smoothness.Override(.65f);
            var balance=Profile.Add<WhiteBalance>();balance.temperature.Override(robots ? -5f : 4f);balance.tint.Override(robots ? 1f : -2f);
        }
        private void OnDestroy()
        {
            if(Current==this) Current=null;
            if(Profile==null) return;
            foreach(var component in Profile.components) if(component!=null) Destroy(component);
            Destroy(Profile);
        }
    }
}
