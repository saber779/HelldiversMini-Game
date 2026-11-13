using System.Collections;
using UnityEngine;

namespace MiniHelldivers
{
    internal static class SupportStrike
    {
        internal static IEnumerator Execute(StratagemType type,Transform root,Vector3 center,Vector3 heading,Terrain terrain)
        {
            Vector3 side=Vector3.Cross(Vector3.up,heading).normalized;
            if(type==StratagemType.EagleClusterBomb)
            {
                SupportFlyover.Spawn(root,center,heading);
                for(int row=0;row<3;row++)
                    for(int i=0;i<7;i++)
                    {
                        EagleBomb.Spawn(root,Ground(center+side*(i-3)*5f+heading*(row-1)*5f,terrain),4.5f,360f);
                        yield return new WaitForSeconds(.07f);
                    }
                yield return new WaitForSeconds(2f);yield break;
            }
            if(type==StratagemType.EagleRocketPods)
            {
                SupportFlyover.Spawn(root,center,heading);
                EnemyController target=null;float score=0;
                foreach(var enemy in EnemyController.Active)
                {
                    if(enemy==null || enemy.IsDead || (enemy.Position-center).sqrMagnitude>625f)continue;
                    float value=(int)enemy.ArmorTier*1000f+enemy.HeadWorldOffset*100f;
                    if(value>score){target=enemy;score=value;}
                }
                for(int i=0;i<3;i++)
                {EagleBomb.Spawn(root,Ground(target!=null && !target.IsDead ? target.Position : center,terrain),5f,900f);yield return new WaitForSeconds(.45f);}
                yield return new WaitForSeconds(2f);yield break;
            }
            if(type==StratagemType.OrbitalGasStrike)
            {
                EagleBomb.Spawn(root,Ground(center,terrain),7f,650f);
                yield return new WaitForSeconds(1.8f);
                AreaHazard.Spawn(root,Ground(center,terrain),AreaHazardType.Gas,14f,22f);
                yield break;
            }
            if(type==StratagemType.OrbitalAirburst || type==StratagemType.OrbitalWalkingBarrage)
            {
                bool walking=type==StratagemType.OrbitalWalkingBarrage;
                RuntimeEffects.AttackTelegraph(center,new Color(1f,.28f,.06f),walking ? 30f : 20f,walking ? 12f : 7f);
                for(int wave=0;wave<(walking ? 5 : 3);wave++)
                {
                    if(walking)RuntimeEffects.AttackTelegraph(center+heading*(wave*13f),new Color(1f,.28f,.06f),15f,2.5f);
                    for(int i=0;i<(walking ? 3 : 7);i++)
                    {
                        Vector3 point;
                        if(walking)point=center+heading*(wave*13f)+side*((i-1)*7f);
                        else {float angle=(i+wave*.37f)*Mathf.PI*2f/6f;point=center+(i==0 ? Vector3.zero : new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*11f);}
                        EagleBomb.Spawn(root,Ground(point,terrain)+(walking ? Vector3.zero : Vector3.up*4f),walking ? 9f : 7f,walking ? 1000f : 420f);
                        yield return new WaitForSeconds(.1f);
                    }
                    yield return new WaitForSeconds(walking ? 1.5f : 1.15f);
                }
                yield return new WaitForSeconds(2f);yield break;
            }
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
            SupportModels.Attach(jet.transform,"SupportAircraft");
            jet.AddComponent<SupportFlyover>();
        }
        private void Update()
        {
            if(GameManager.Instance==null || GameManager.Instance.State!=GameState.Playing) return;
            elapsed+=Time.deltaTime;transform.position+=transform.forward*130f*Time.deltaTime;
            if(elapsed>3.5f) Destroy(gameObject);
        }
    }
    internal static class SupportModels
    {
        internal static bool Attach(Transform parent,string name)
        {
            var source=DeploymentAssets.Load<GameObject>("Support/"+name);if(source==null)return false;
            var model=Object.Instantiate(source,parent,false);
            var material=DeploymentAssets.Load<Material>("Weapons/Surfaces/Roster_PBR");
            foreach(var renderer in model.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=material;
            return true;
        }
    }
}
