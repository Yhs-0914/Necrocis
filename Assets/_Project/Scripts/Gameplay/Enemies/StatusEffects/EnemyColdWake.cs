using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    // One continuous strip. Samples stay in world space until their game-time lifetime ends.
    internal sealed class EnemyColdWake
    {
        private const double Lifetime = 1.1;
        private const int MaxSamples = 64;
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private static Material material;

        private readonly struct Sample
        {
            internal readonly Vector3 Position;
            internal readonly double Time;

            internal Sample(Vector3 position, double time)
            {
                Position = position;
                Time = time;
            }
        }

        private readonly Transform actor;
        private readonly LineRenderer line;
        private readonly MaterialPropertyBlock tint = new MaterialPropertyBlock();
        private readonly List<Sample> samples = new List<Sample>(MaxSamples);
        private Vector3 groundOffset;
        private Vector3 previousPosition;
        private Vector3 head;
        private double lastMove;
        private double previousTime;
        private bool tracking;

        internal EnemyColdWake(Transform actor)
        {
            this.actor = actor;
            var child = new GameObject("ColdWake");
            child.transform.SetParent(actor, false);
            line = child.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.alignment = LineAlignment.TransformZ;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 4;
            line.numCapVertices = 0;
            line.sharedMaterial = GetMaterial();
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, .12f), new Keyframe(.40f, .70f),
                new Keyframe(.82f, 1f), new Keyframe(1f, .65f));
            line.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(new Color(.56f,.73f,.79f), 0f),
                    new GradientColorKey(new Color(.72f,.85f,.90f), 1f) },
                alphaKeys = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.50f, .42f),
                    new GradientAlphaKey(.68f, .85f), new GradientAlphaKey(.24f, 1f) }
            };
            Clear();
        }

        private static Material GetMaterial()
        {
            if (material != null) return material;
            const int height = 32;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
            {
                name = "Cold wake feather",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            for (int y = 0; y < height; y++)
            {
                float v = 2f*y/(height-1) - 1f;
                float alpha = (1f-v*v) * Mathf.Exp(-3f*v*v);
                texture.SetPixel(0, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply(false, true);
            material = new Material(TextureSpriteCache.GetSpriteMaterial()) { name = "Cold wake", mainTexture = texture };
            return material;
        }

        internal void Update(SpriteRenderer body, float slowRatio)
        {
            Vector3 position = actor.position;
            double now = Time.timeAsDouble;
            var bounds = EnemyStatusSpriteBounds.Get(body.sprite);
            float bodyWidth = Mathf.Abs(bounds.size.x * body.transform.lossyScale.x);
            float width = Mathf.Clamp(bodyWidth * .25f, .16f, .48f);
            Vector3 delta = position - previousPosition;
            float breakDistance = Mathf.Max(2f, width * 5f);
            if (!tracking || delta.sqrMagnitude > breakDistance * breakDistance || now - previousTime > Lifetime)
            {
                Clear();
                tracking = true;
                // Calibrate once. Changing a sprite frame or turning in place cannot lay down mist.
                groundOffset = GroundOffset(body, bounds, position);
                head = position + groundOffset;
            }
            else if (delta.x*delta.x + delta.z*delta.z > .00000001f)
            {
                if (samples.Count == 0)
                    samples.Add(new Sample(previousPosition + groundOffset, previousTime));
                head = position + groundOffset;
                float spacing = width * .20f;
                if ((head - samples[samples.Count-1].Position).sqrMagnitude >= spacing*spacing)
                {
                    if (samples.Count == MaxSamples) samples.RemoveAt(0);
                    samples.Add(new Sample(head, now));
                }
                lastMove = now;
            }
            previousPosition = position;
            previousTime = now;
            Draw(body, width, slowRatio, now);
        }

        private static Vector3 GroundOffset(SpriteRenderer body, Bounds bounds, Vector3 origin)
        {
            Vector3 foot = body.transform.TransformPoint(new Vector3(
                body.flipX ? -bounds.center.x : bounds.center.x, body.flipY ? -bounds.max.y : bounds.min.y, 0f));
            float ground = origin.y + .035f;
            Vector3 ray = body.transform.forward;
            if (Mathf.Abs(ray.y) < .1f && DontStarveCamera.GetActiveCamera() is Camera camera)
                ray = camera.transform.forward;
            if (Mathf.Abs(ray.y) >= .1f) foot += ray * ((ground - foot.y) / ray.y);
            foot.y = ground;
            return foot - origin;
        }

        private void Draw(SpriteRenderer body, float width, float ratio, double now)
        {
            double cutoff = now - Lifetime;
            if (samples.Count == 0 || lastMove <= cutoff)
            {
                samples.Clear();
                line.positionCount = 0;
                line.enabled = false;
                return;
            }

            // Keep the pair straddling the cutoff so the tail recedes smoothly along the actual route.
            int expired = 0;
            while (expired + 1 < samples.Count && samples[expired + 1].Time <= cutoff) expired++;
            if (expired > 0) samples.RemoveRange(0, expired);
            Sample first = samples[0];
            bool appendHead = (head - samples[samples.Count-1].Position).sqrMagnitude > 0f;
            line.positionCount = samples.Count + (appendHead ? 1 : 0);
            if (first.Time < cutoff)
            {
                Sample second = samples.Count > 1 ? samples[1] : new Sample(head, lastMove);
                float t = (float)((cutoff - first.Time) / Math.Max(1e-9, second.Time - first.Time));
                line.SetPosition(0, Vector3.Lerp(first.Position, second.Position, t));
            }
            else line.SetPosition(0, first.Position);
            for (int i = 1; i < samples.Count; i++) line.SetPosition(i, samples[i].Position);
            if (appendHead) line.SetPosition(samples.Count, head);

            line.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            line.gameObject.layer = body.gameObject.layer;
            line.sortingLayerID = body.sortingLayerID;
            line.sortingOrder = body.sortingOrder - 1;
            line.widthMultiplier = width;
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (float)((now-lastMove)/Lifetime));
            float strength = Mathf.Lerp(.63f, .88f, Mathf.Clamp01(ratio/.30f));
            tint.SetColor(Tint, new Color(1f, 1f, 1f, strength * fade));
            line.SetPropertyBlock(tint);
            line.enabled = line.positionCount >= 2;
        }

        internal void Clear()
        {
            tracking = false;
            samples.Clear();
            line.positionCount = 0;
            line.enabled = false;
        }
    }
}
