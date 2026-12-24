using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    // Anchors are pixel coordinates measured from the bottom left of each sliced attack pose.
    public sealed class RangedMuzzleSockets : ScriptableObject
    {
        [Serializable]
        private struct Socket
        {
            public Sprite sprite;
            public Vector2 pixel;
            public Sprite beamPose;
        }

        [SerializeField] private Socket[] sockets;
        private readonly Dictionary<Sprite, Socket> bySprite = new Dictionary<Sprite, Socket>();
        private static RangedMuzzleSockets instance;

        private void OnEnable()
        {
            bySprite.Clear();
            if (sockets == null) return;
            foreach (var socket in sockets)
            {
                if (socket.sprite != null) bySprite.Add(socket.sprite, socket);
                if (socket.beamPose != null) bySprite.Add(socket.beamPose, socket);
            }
        }

        private static RangedMuzzleSockets Load()
        {
            if (instance == null) instance = Resources.Load<RangedMuzzleSockets>("AttackVisuals/RangedMuzzleSockets");
            return instance;
        }

        internal static Sprite BeamPoseFor(Sprite authored)
        {
            var sockets = Load();
            return authored != null && sockets != null && sockets.bySprite.TryGetValue(authored, out var slot)
                && slot.beamPose != null ? slot.beamPose : authored;
        }

        internal static bool TryGetWorldPosition(SpriteRenderer body, out Vector3 position)
        {
            position = default;
            if (body == null || !body.enabled || body.sprite == null) return false;
            var sockets = Load();
            var sprite = body.sprite;
            if (sockets == null || !sockets.bySprite.TryGetValue(sprite, out var slot)) return false;
            Vector2 local = (slot.pixel - sprite.pivot) / sprite.pixelsPerUnit;
            if (body.flipX) local.x = -local.x;
            if (body.flipY) local.y = -local.y;
            position = body.transform.TransformPoint(local);
            return true;
        }
    }
}
