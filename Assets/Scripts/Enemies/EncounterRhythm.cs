using UnityEngine;

namespace MiniHelldivers
{
    internal enum EncounterBeat { Traversal, Warning, Combat, Regroup, Extraction }

    // Measures actual encounters rather than repeating a fixed spawn/silence cycle.
    internal sealed class EncounterRhythm
    {
        internal EncounterBeat Beat { get; private set; }
        internal float FightSeconds { get; private set; }
        private float quietSeconds, reliefCooldown;
        private bool hadContact;

        internal float Tick(float dt, int engaged, bool firing, float health, int difficulty,
            bool recovering, bool warning, bool extraction)
        {
            dt=Mathf.Max(0f,dt);
            reliefCooldown=Mathf.Max(0f,reliefCooldown-dt);
            bool contact=engaged>0;
            if(contact) {hadContact=true;quietSeconds=0f;FightSeconds+=dt;}
            else if(!firing)quietSeconds+=dt;
            else quietSeconds=0f;
            float grant=0f;
            if(!recovering && reliefCooldown<=0f)
            {
                // Defer new squads; never heal the player or remove existing enemies.
                if(health<.3f && engaged>=4 && FightSeconds>=14f)
                    grant=extraction ? 8f : 18f;
                else if(hadContact && FightSeconds>=12f && quietSeconds>=4.5f)
                    grant=extraction ? 6f : Mathf.Lerp(22f,14f,(difficulty-1)/4f);
                else if(FightSeconds>=Mathf.Lerp(74f,52f,(difficulty-1)/4f))
                    grant=extraction ? 8f : 20f;
                if(grant>0f)
                {FightSeconds=0f;hadContact=false;quietSeconds=0f;reliefCooldown=extraction?42f:65f;}
            }
            if(!contact && quietSeconds>35f){FightSeconds=0f;hadContact=false;}
            Beat=recovering||grant>0f ? EncounterBeat.Regroup : warning ? EncounterBeat.Warning
                : extraction ? EncounterBeat.Extraction : contact||firing ? EncounterBeat.Combat : EncounterBeat.Traversal;
            return grant;
        }
    }
}
