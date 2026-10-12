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
        private readonly AnimationClipPlayable[] inputs = new AnimationClipPlayable[4];
        private readonly AnimationClip[] clips = new AnimationClip[4];
        private readonly float[] weights = new float[4];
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
            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = null; animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.enabled = true;
            animator.Rebind();
            graph = PlayableGraph.Create("Enemy skeletal actions " + kind);
            LiveGraphCount++;
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, 4);
            for (int i = 0; i < inputs.Length; i++)
            {
                inputs[i] = AnimationClipPlayable.Create(graph, clips[i]); inputs[i].SetSpeed(0d);
                graph.Connect(inputs[i], 0, mixer, i);
            }
            weights[0] = 1f; mixer.SetInputWeight(0, 1f);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Enemy body", animator);
            output.SetSourcePlayable(mixer); graph.Play();
            return true;
        }
        internal void Sample(float movement, float gait, float idle, float attack, float call, float dt)
        {
            if (!IsValid) return;
            int action = call >= 0f ? 3 : attack >= 0f ? 2 : movement > 0.05f ? 1 : 0;
            float move = Mathf.Clamp01(movement);
            for (int i = 0; i < inputs.Length; i++)
            {
                float desired = action >= 2 ? i == action ? 1f : 0f : i == 0 ? 1f-move : i == 1 ? move : 0f;
                weights[i] = Mathf.Lerp(weights[i], desired, 1f-Mathf.Exp(-dt*16f));
                mixer.SetInputWeight(i, weights[i]);
                if (i == 0) inputs[i].SetTime(Mathf.Repeat(idle, clips[i].length));
                else if (i == 1) inputs[i].SetTime(Mathf.Repeat(gait, 1f)*clips[i].length);
                else if (i == 2 && attack >= 0f) inputs[i].SetTime(Mathf.Clamp01(attack)*clips[i].length);
                else if (i == 3 && call >= 0f) inputs[i].SetTime(Mathf.Clamp01(call)*clips[i].length);
                // Outgoing one-shots hold their final sample while fading out.
            }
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
