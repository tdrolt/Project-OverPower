using Overpower.Combat;
using UnityEngine;

namespace Overpower.Abilities
{
    /// <summary>
    /// A body thrown up by Tobias's Earth ultimate, on every client's copy: its model (the Animator's object) rises and falls in an arc for
    /// the throw's length, then is put back. Look only: the body, its hitbox and its nameplate stay where they are, so it can still be hit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ThrownUpLift : MonoBehaviour
    {
        private Transform model;
        private Vector3 rest;
        private float height;
        private float startedAt;
        private float seconds;

        public static void Lift(Transform body, float height, float seconds)
        {
            if (body == null || seconds <= 0f)
                return;
            ThrownUpLift lift = body.GetComponent<ThrownUpLift>();
            if (lift == null)
            {
                Animator animator = body.GetComponentInChildren<Animator>();
                if (animator == null || animator.transform == body)
                    return;
                lift = body.gameObject.AddComponent<ThrownUpLift>();
                lift.model = animator.transform;
                lift.rest = lift.model.localPosition;
            }
            lift.height = height;
            lift.startedAt = Time.time;
            lift.seconds = seconds;
        }

        private void LateUpdate()
        {
            if (model == null)
            {
                Destroy(this);
                return;
            }
            float t = (Time.time - startedAt) / seconds;
            if (t >= 1f)
            {
                model.localPosition = rest;
                Destroy(this);
                return;
            }
            model.localPosition = rest + Vector3.up * BoulderRule.ArcHeight(t, 1f, height);
        }

        private void OnDestroy()
        {
            if (model != null)
                model.localPosition = rest;
        }
    }
}
