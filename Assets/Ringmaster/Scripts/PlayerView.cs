using UnityEngine;

namespace Ringmaster
{
    /// Placeholder player "model". Swap this for a finished character later;
    /// the game only sets kind, tint, mood and glow, and moves/rotates/scales root.
    public class PlayerView
    {
        public readonly Transform root;
        readonly SpriteRenderer glowOuter, glowInner, body, border, face;
        string kind = "";
        bool oops;

        public PlayerView(Transform parent)
        {
            root = new GameObject("Player").transform;
            root.SetParent(parent, false);
            glowOuter = SpriteFactory.Make(root, SpriteFactory.Disc, new Color(1f, 0.55f, 0.24f, 0.25f), 10, "glow-outer");
            glowOuter.transform.localScale = Vector3.one * (54f / 32f);
            glowInner = SpriteFactory.Make(root, SpriteFactory.Disc, new Color(1f, 0.55f, 0.24f, 0.3f), 11, "glow-inner");
            glowInner.transform.localScale = Vector3.one * (38f / 32f);
            body = SpriteFactory.Make(root, null, Color.white, 12, "body");
            border = SpriteFactory.Make(root, null, GameData.Ink, 13, "border");
            face = SpriteFactory.Make(root, null, GameData.Ink, 14, "face");
            SetKind("circle");
            SetGlow(false);
        }

        public void SetKind(string k)
        {
            if (k == kind) return;
            kind = k;
            body.sprite = SpriteFactory.Body(k);
            border.sprite = SpriteFactory.Border(k);
            face.sprite = SpriteFactory.Face(k, oops);
        }

        public void SetMood(bool isOops)
        {
            if (isOops == oops) return;
            oops = isOops;
            face.sprite = SpriteFactory.Face(kind, oops);
        }

        public void SetTint(Color c) => body.color = c;

        public void SetGlow(bool on)
        {
            glowOuter.enabled = on;
            glowInner.enabled = on;
        }

        public void SetVisible(bool on) => root.gameObject.SetActive(on);
    }
}
