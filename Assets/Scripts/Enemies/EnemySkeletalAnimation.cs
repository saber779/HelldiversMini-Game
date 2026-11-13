using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace MiniHelldivers
{
    // One exclusive manually sampled graph; final IK runs afterwards in LateUpdate.
    internal sealed class EnemySkeletalAnimation
    {
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private readonly AnimationClipPlayable[] inputs = new AnimationClipPlayable[5];
        private readonly AnimationClip[] clips = new AnimationClip[5];
        private readonly float[] weights = new float[5];
        private readonly float[] blendVelocities = new float[5];
        private int inputCount=4;
        private float attackSample,callSample,specialSample;
        internal bool IsValid { get { return graph.IsValid(); } }
        internal string CurrentAction { get; private set; }
        internal int EvaluationCount { get; private set; }
        internal static int LiveGraphCount { get; private set; }
        internal bool Initialize(GameObject model, EnemyKind kind)
        {
            string[] names = { "Idle", "Walk", "Attack", "Call" };
            for (int i = 0; i < names.Length; i++)
            {
                clips[i] = DeploymentAssets.Load<AnimationClip>("Enemies/Animations/" + kind + "/" + names[i]);
                if (clips[i] == null) return false;
            }
            if(EliteEnemyAssets.Special(kind))
            {clips[4]=DeploymentAssets.Load<AnimationClip>("Enemies/Animations/"+kind+"/Special");if(clips[4]!=null)inputCount=5;}
            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.enabled = true;
            animator.Rebind();
            graph = PlayableGraph.Create("Enemy skeletal actions " + kind);
            LiveGraphCount++;
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, inputCount);
            for (int i = 0; i < inputCount; i++)
            {
                inputs[i] = AnimationClipPlayable.Create(graph, clips[i]); inputs[i].SetSpeed(0d);
                graph.Connect(inputs[i], 0, mixer, i);
            }
            weights[0] = 1f; mixer.SetInputWeight(0, 1f);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Enemy body", animator);
            output.SetSourcePlayable(mixer); graph.Play();
            return true;
        }
        internal void Sample(float movement, float gait, float idle, float attack, float call, float dt,float special=-1f)
        {
            if (!IsValid || dt <= 0f) return;
            int action = call >= 0f ? 3 : special>=0f && inputCount==5 ? 4 : attack >= 0f ? 2 : movement > 0.05f ? 1 : 0;
            float move = Mathf.Clamp01(movement);
            // Finish the outgoing follow-through while it fades, including an
            // interrupted attack. Never restart a one-shot at its first frame.
            attackSample=attack>=0f?Mathf.Clamp01(attack):Mathf.MoveTowards(attackSample,1f,dt/Mathf.Max(.1f,clips[2].length));
            callSample=call>=0f?Mathf.Clamp01(call):Mathf.MoveTowards(callSample,1f,dt/Mathf.Max(.1f,clips[3].length));
            if(inputCount==5)specialSample=special>=0f?Mathf.Clamp01(special):Mathf.MoveTowards(specialSample,1f,dt/Mathf.Max(.1f,clips[4].length));
            float total = 0f;
            for (int i = 0; i < inputCount; i++)
            {
                float desired = action >= 2 ? i == action ? 1f : 0f : i == 0 ? 1f-move : i == 1 ? move : 0f;
                // A quick attack entry retains the strike timing. Longer release
                // lets the authored recovery settle into idle/walk without a snap.
                float duration = i == 2 && desired > weights[i] ? .06f : i >= 2 ? .14f : .12f;
                weights[i] = Mathf.SmoothDamp(weights[i], desired, ref blendVelocities[i], duration, Mathf.Infinity, Mathf.Min(dt,.1f));
                total += weights[i];
                if (i == 0) inputs[i].SetTime(Mathf.Repeat(idle, clips[i].length));
                else if (i == 1) inputs[i].SetTime(Mathf.Repeat(gait, 1f)*clips[i].length);
                else if (i == 2) inputs[i].SetTime(attackSample*clips[i].length);
                else if (i == 3) inputs[i].SetTime(callSample*clips[i].length);
                else if (i == 4) inputs[i].SetTime(specialSample*clips[i].length);
            }
            for (int i = 0; i < inputCount; i++) mixer.SetInputWeight(i, weights[i] / Mathf.Max(.001f,total));
            CurrentAction = clips[action].name;
            graph.Evaluate(0f); EvaluationCount++;
        }
        internal void Dispose()
        {
            if (!graph.IsValid()) return;
            graph.Destroy(); LiveGraphCount--;
        }
    }
}
