using System.Collections;
using UnityEngine;

namespace MiniHelldivers
{
    internal static class SupportStrike
    {
        internal static IEnumerator Execute(StratagemType type,Transform root,Vector3 center,Vector3 heading,Terrain terrain)
        {
            Vector3 side=Vector3.Cross(Vector3.up,heading).normalized;
            if(type==StratagemType.Eagle500Kg)
            {
                SupportFlyover.Spawn(root,center,heading);
                EagleBomb.Spawn(root,Ground(center,terrain),18f,1900f,false,true);
                yield return new WaitForSeconds(2.2f);yield break;
            }
            if(type==StratagemType.OrbitalPrecision)
            {
                EagleBomb.Spawn(root,Ground(center,terrain),10f,1200f);
                yield return new WaitForSeconds(2.2f);yield break;
            }
            if(type==StratagemType.OrbitalBarrage)
            {
                RuntimeEffects.AttackTelegraph(center,new Color(1f,.28f,.06f),30f,9f);
                // The opening round hits the beacon, followed by irregular impacts across the area.
                for(int i=0;i<15;i++)
                {
                    Vector2 scatter=i==0 ? Vector2.zero : Random.insideUnitCircle*30f;
                    EagleBomb.Spawn(root,Ground(center+new Vector3(scatter.x,0f,scatter.y),terrain),9f,950f);
                    yield return new WaitForSeconds(Random.Range(.4f,.65f));
                }
                yield return new WaitForSeconds(1.3f);yield break;
            }
            SupportFlyover.Spawn(root,center,heading);
            bool napalm=type==StratagemType.EagleNapalm;
            int rounds=napalm ? 5 : 11;
            for(int i=0;i<rounds;i++)
            {
                Vector3 offset=(napalm ? side : heading)*(i-(rounds-1)*.5f)*(napalm ? 6f : 3.8f);
                EagleBomb.Spawn(root,Ground(center+offset,terrain),napalm ? 7f : 4f,napalm ? 500f : 240f,napalm);
                yield return new WaitForSeconds(napalm ? .18f : .08f);
            }
            yield return new WaitForSeconds(2f);
        }
        private static Vector3 Ground(Vector3 point,Terrain terrain)
        {point.y=MissionBuilder.GetSurfaceHeight(terrain,point.x,point.z)+.18f;return point;}
    }
    internal sealed class SupportFlyover : MonoBehaviour
    {
        private float elapsed;
        internal static void Spawn(Transform parent,Vector3 center,Vector3 forward)
        {
            var jet=new GameObject("Eagle flyover");jet.transform.SetParent(parent,false);
            jet.transform.SetPositionAndRotation(center-forward*140f+Vector3.up*50f,Quaternion.LookRotation(forward));
            Material hull=RuntimeAssets.GetMaterial("support_aircraft",new Color(.16f,.18f,.2f),.7f,.4f);
            RuntimeAssets.Primitive("Fuselage",PrimitiveType.Capsule,jet.transform,Vector3.zero,new Vector3(2f,6f,2f),hull)
                .transform.localRotation=Quaternion.Euler(90f,0f,0f);
            RuntimeAssets.Primitive("Wings",PrimitiveType.Cube,jet.transform,new Vector3(0f,0f,-1f),new Vector3(13f,.25f,2.4f),hull);
            RuntimeAssets.Primitive("Tail",PrimitiveType.Cube,jet.transform,new Vector3(0f,1f,-4f),new Vector3(.25f,2f,2f),hull);
            jet.AddComponent<SupportFlyover>();
        }
        private void Update()
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) return;
            elapsed+=Time.deltaTime;transform.position+=transform.forward*130f*Time.deltaTime;
            if(elapsed>3.5f) Destroy(gameObject);
        }
    }
}
