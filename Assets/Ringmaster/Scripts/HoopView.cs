using UnityEngine;

namespace Ringmaster
{
    /// One hoop: a coloured ring with an icon badge above it.
    public class HoopView
    {
        public string type;
        public float baseY, amp, phase;
        public bool done;
        public float alpha;
        public readonly Transform root;

        readonly SpriteRenderer outline, ring, edge, badge, icon;
        readonly Color outlineCol, ringCol, edgeCol, badgeCol, iconCol;

        public HoopView(string type, Transform parent)
        {
            this.type = type;
            var info = GameData.Hoops[type];
            root = new GameObject("Hoop-" + type).transform;
            root.SetParent(parent, false);
            outlineCol = new Color(GameData.Ink.r, GameData.Ink.g, GameData.Ink.b, 0.35f);
            ringCol = info.ring;
            edgeCol = type == "standard" ? GameData.Hex("#c9d3e0") : new Color(1f, 1f, 1f, 0.9f);
            badgeCol = info.badge;
            iconCol = info.icon;
            outline = SpriteFactory.Make(root, SpriteFactory.HoopOutline, outlineCol, 0, "outline");
            ring = SpriteFactory.Make(root, SpriteFactory.HoopRing, ringCol, 1, "ring");
            float by = -(GameData.HoopRadius + 22f) / 100f;
            edge = SpriteFactory.Make(root, SpriteFactory.Disc, edgeCol, 2, "badge-edge");
            edge.transform.localPosition = new Vector3(0, -by, 0);
            edge.transform.localScale = Vector3.one * (18.5f / 32f);
            badge = SpriteFactory.Make(root, SpriteFactory.Disc, badgeCol, 3, "badge");
            badge.transform.localPosition = new Vector3(0, -by, 0);
            badge.transform.localScale = Vector3.one * (16f / 32f);
            icon = SpriteFactory.Make(root, SpriteFactory.Icon(type), iconCol, 4, "icon");
            icon.transform.localPosition = new Vector3(0, -by, 0);
            icon.transform.localScale = Vector3.one * 0.96f;
            SetAlpha(0f);
        }

        public void SetAlpha(float a)
        {
            alpha = a;
            bool show = a > 0.01f;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            float dim = done ? 0.35f : 1f;
            outline.color = Fade(outlineCol, a * dim);
            ring.color = Fade(ringCol, a * dim);
            edge.color = Fade(edgeCol, a * dim);
            badge.color = Fade(badgeCol, a * dim);
            icon.color = Fade(iconCol, a * dim);
        }

        static Color Fade(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
    }
}
