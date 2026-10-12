using System.Collections.Generic;
using UnityEngine;

namespace MiniHelldivers
{
    // Regional art direction is independent of navigation and objective spawning.
    // A coarse, persistent lookup makes blended biome sampling inexpensive while
    // the existing terrain, river and safe landing rules remain authoritative.
    internal static class BattlefieldRegions
    {
        internal sealed class Region
        {
            internal readonly string Name, Theme;
            internal readonly Vector2 Center, Extent;
            internal readonly float Heading, Woodland, Rock;
            internal readonly Color Tint;
            internal Region(string name,string theme,Vector2 center,Vector2 extent,float heading,Color tint,float woodland,float rock)
            {Name=name;Theme=theme;Center=center;Extent=extent;Heading=heading;Tint=tint;Woodland=woodland;Rock=rock;}
        }
        internal struct SurfaceSample
        {
            internal Color Tint;
            internal float Woodland, Rock;
            internal static SurfaceSample Lerp(SurfaceSample a,SurfaceSample b,float t)
            {return new SurfaceSample{Tint=Color.Lerp(a.Tint,b.Tint,t),Woodland=Mathf.Lerp(a.Woodland,b.Woodland,t),Rock=Mathf.Lerp(a.Rock,b.Rock,t)};}
        }
        private const int Resolution=129;
        private static readonly Dictionary<MissionFaction,SurfaceSample[]> Fields=new Dictionary<MissionFaction,SurfaceSample[]>();
        private static readonly Region[] Terminids=
        {
            new Region("Amber Brood Basin","Hatchery",new Vector2(-230,245),new Vector2(101,112),25,new Color(1.13f,.95f,.72f,1),.06f,.08f),
            new Region("Fossil Scrubland","FossilGully",new Vector2(-245,-215),new Vector2(105,111),-32,new Color(1.09f,1.02f,.87f,1),.12f,.25f),
            new Region("Weathered Stone Belt","ErodedArches",new Vector2(-214,25),new Vector2(112,105),-15,new Color(.96f,.97f,.91f,1),.04f,.46f),
            new Region("Overgrown Settlement","OverrunColony",new Vector2(233,217),new Vector2(106,114),25,new Color(.87f,1.02f,.84f,1),.48f,.08f),
            new Region("Crash Debris Valley","CrashSite",new Vector2(244,-227),new Vector2(108,104),58,new Color(.96f,.89f,.79f,1),.12f,.22f),
            new Region("Infested Woodland Edge","InfestedSurveyCamp",new Vector2(204,-17),new Vector2(105,104),-18,new Color(.82f,.97f,.79f,1),.55f,.06f)
        };
        private static readonly Region[] Automatons=
        {
            new Region("Northern Supply Sector","SupplyDepot",new Vector2(-233,246),new Vector2(104,112),15,new Color(.97f,.94f,.86f,1),.06f,.1f),
            new Region("Western Defensive Front","TrenchLine",new Vector2(-239,-216),new Vector2(106,112),-38,new Color(.9f,.94f,.9f,1),.1f,.17f),
            new Region("Signal Ridge","CommunicationsPost",new Vector2(-214,24),new Vector2(108,104),-12,new Color(.84f,.95f,1.05f,1),.2f,.39f),
            new Region("Eastern Industrial Basin","RefineryYard",new Vector2(233,215),new Vector2(106,111),15,new Color(.9f,.86f,.83f,1),.025f,.1f),
            new Region("Armor Wreck Lowlands","ArmorGraveyard",new Vector2(248,-226),new Vector2(105,106),52,new Color(1.05f,.9f,.82f,1),.08f,.22f),
            new Region("Ruined Forward Garrison","FortifiedRuin",new Vector2(207,-18),new Vector2(109,101),-20,new Color(.83f,.92f,.94f,1),.23f,.27f)
        };
        internal static Region[] Get(MissionFaction faction) {return faction==MissionFaction.Automatons ? Automatons : Terminids;}
        internal static IEnumerable<object> PrepareSteps(MissionFaction faction)
        {
            if(Fields.ContainsKey(faction))yield break;
            var field=new SurfaceSample[Resolution*Resolution];
            for(int z=0;z<Resolution;z++)
            {
                if(z%4==0)yield return null;
                for(int x=0;x<Resolution;x++)field[z*Resolution+x]=Evaluate(faction,
                    Mathf.Lerp(-390f,390f,x/(Resolution-1f)),Mathf.Lerp(-390f,390f,z/(Resolution-1f)));
            }
            // Commit only when complete so cancelling deployment cannot reuse a
            // half-filled array or leave a seam through the middle of the ground.
            Fields[faction]=field;
        }
        internal static SurfaceSample Sample(MissionFaction faction,float x,float z)
        {
            if(!Fields.TryGetValue(faction,out SurfaceSample[] field))return Evaluate(faction,x,z);
            float u=Mathf.Clamp((x+390f)/780f*(Resolution-1),0,Resolution-1.001f);
            float v=Mathf.Clamp((z+390f)/780f*(Resolution-1),0,Resolution-1.001f);
            int ix=(int)u,iz=(int)v;float tx=u-ix,tz=v-iz;
            return SurfaceSample.Lerp(SurfaceSample.Lerp(field[iz*Resolution+ix],field[iz*Resolution+ix+1],tx),
                SurfaceSample.Lerp(field[(iz+1)*Resolution+ix],field[(iz+1)*Resolution+ix+1],tx),tz);
        }
        internal static int Dominant(MissionFaction faction,Vector2 point)
        {
            Region[] regions=Get(faction);int best=0;float maximum=-1;
            Vector2 warped=Warp(point);
            for(int i=0;i<regions.Length;i++) {float w=Weight(regions[i],warped);if(w>maximum){best=i;maximum=w;}}
            return best;
        }
        private static SurfaceSample Evaluate(MissionFaction faction,float x,float z)
        {
            Vector2 p=Warp(new Vector2(x,z));Region[] regions=Get(faction);
            Color tint=Color.clear;float woodland=0f,rock=0f,total=0f;
            foreach(Region region in regions)
            {
                float weight=Weight(region,p);total+=weight;tint+=region.Tint*weight;
                woodland+=region.Woodland*weight;rock+=region.Rock*weight;
            }
            // Broad organic streaks join places without exposing the invisible
            // enemy road network or laying down a conspicuous straight road.
            float habitat=Mathf.PerlinNoise(x*.011f+17f,z*.017f+79f);
            return new SurfaceSample{Tint=tint/total,Woodland=woodland/total*Mathf.SmoothStep(.12f,.87f,habitat),Rock=rock/total};
        }
        private static Vector2 Warp(Vector2 p)
        {return p+new Vector2((Mathf.PerlinNoise(p.x*.007f+37f,p.y*.007f+19f)-.5f)*35f,
            (Mathf.PerlinNoise(p.x*.007f+81f,p.y*.007f+53f)-.5f)*35f);}
        private static float Weight(Region region,Vector2 point)
        {
            Vector2 delta=point-region.Center;float a=region.Heading*Mathf.Deg2Rad;
            float u=(delta.x*Mathf.Cos(a)+delta.y*Mathf.Sin(a))/region.Extent.x;
            float v=(-delta.x*Mathf.Sin(a)+delta.y*Mathf.Cos(a))/region.Extent.y;
            float denominator=.12f+u*u+v*v;return 1f/(denominator*denominator);
        }
    }
}
