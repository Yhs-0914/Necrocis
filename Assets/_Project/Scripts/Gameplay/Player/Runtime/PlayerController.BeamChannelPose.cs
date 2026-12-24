using UnityEngine;

namespace Necrocis
{
    public partial class PlayerController
    {
        private bool channelPose;
        private float channelPoseStarted;
        private Vector3 channelRestScale;

        internal void UpdateBeamChannelPose()
        {
            if (isPlayingDeathAnimation || IsDead || spriteRenderer == null) return;
            var frames = GetRangedSprites();
            if (frames == null || frames.Length == 0) return;
            if (!channelPose)
            {
                channelPose = true;
                channelPoseStarted = Time.time;
                channelRestScale = spriteRenderer.transform.localScale;
                isPlayingAttackAnim = false;
                currentAnimation = null;
            }

            float age = Time.time - channelPoseStarted;
            // The back-facing sheet braces on its third frame; the other seven peak one frame later.
            int hold = frames == rangedUp ? 2 : 3;
            int pose = age < .045f ? 1 : age < .095f ? 2 : hold;
            spriteRenderer.sprite = RangedMuzzleSockets.BeamPoseFor(frames[Mathf.Min(pose, frames.Length - 1)]);
            if (spriteRenderer.transform != transform)
            {
                float heldTime = Mathf.Max(0f, age - .095f);
                float breath = Mathf.SmoothStep(0, 1, heldTime * 12f)
                    * (.5f - .5f * Mathf.Cos(heldTime * Mathf.PI * 2f / .59f));
                spriteRenderer.transform.localScale = Vector3.Scale(channelRestScale, new Vector3(1f + .035f * breath, 1f - .045f * breath, 1f));
            }
        }

        internal void EndBeamChannelPose(bool interrupted)
        {
            if (!channelPose) return;
            channelPose = false;
            if (spriteRenderer == null) return;
            if (spriteRenderer.transform != transform) spriteRenderer.transform.localScale = channelRestScale;
            if (isPlayingDeathAnimation || IsDead) return;
            var frames = GetRangedSprites();
            if (interrupted || frames == null || frames.Length == 0)
            {
                UpdateAnimationState();
                return;
            }
            spriteRenderer.sprite = RangedMuzzleSockets.BeamPoseFor(frames[Mathf.Min(4, frames.Length - 1)]);
            currentAnimation = null;
            isPlayingAttackAnim = true;
            attackAnimEndTime = Time.time + .08f;
        }
    }
}
