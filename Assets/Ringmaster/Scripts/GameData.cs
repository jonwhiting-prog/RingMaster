using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ringmaster
{
    /// Shared game rules and tuning values. Change numbers here to tune the game.
    public static class GameData
    {
        public static readonly string[] Seq = { "fire", "water", "wind", "standard" };

        public static readonly Dictionary<string, HoopInfo> Hoops = new Dictionary<string, HoopInfo>
        {
            { "fire", new HoopInfo("Fire", "#ff7a2f", "#ff7a2f", "#ffffff") },
            { "water", new HoopInfo("Water", "#2f8bff", "#2f8bff", "#ffffff") },
            { "wind", new HoopInfo("Wind", "#3cc98f", "#3cc98f", "#ffffff") },
            { "standard", new HoopInfo("Star", "#ffffff", "#ffffff", "#f5b400") },
        };

        /// Placeholder shapes. Each is a "model" with the same size and different stats,
        /// so a finished character can replace it later without changing levels.
        public static readonly string[] ShapeOrder = { "circle", "square", "triangle" };
        public static readonly Dictionary<string, ShapeStats> Shapes = new Dictionary<string, ShapeStats>
        {
            { "circle", new ShapeStats("Circle", "#ffcf3f", 1.0f, 1.0f, 0.8f, 1.0f, 1.0f) },
            { "square", new ShapeStats("Square", "#b48cff", 0.9f, 0.8f, 0.6f, 0.35f, 1.0f) },
            { "triangle", new ShapeStats("Triangle", "#ff6fa8", 1.12f, 1.4f, 0.6f, 1.0f, 1.35f) },
        };

        public static readonly string[] DiffNames = { "Gentle", "Normal", "Quick", "Speedy", "Super speedy" };
        public static readonly float[] DiffSpeeds = { 0.85f, 1.0f, 1.15f, 1.3f, 1.45f };

        public const float BaseSpeed = 230f;
        public const float FireBoost = 1.45f;
        public const float HeatSeconds = 5f;
        public const float ToastySeconds = 2f;
        public const float HoopRadius = 58f;
        public const float WrongBounce = 220f;   // how far back a wrong hoop knocks you
        public const float MissLoop = 330f;      // how far back a missed gate knocks you
        public const float BounceSeconds = 0.7f; // length of the bounce-back animation
        public const int BurstStars = 28;        // stars in the burst when you bounce
        public const string FailLine = "No matter, {name}! Let's go again!";

        public static readonly Color Ink = Hex("#23324a");

        public static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }
    }

    public struct HoopInfo
    {
        public string name;
        public Color ring, badge, icon;

        public HoopInfo(string name, string ring, string badge, string icon)
        {
            this.name = name;
            this.ring = GameData.Hex(ring);
            this.badge = GameData.Hex(badge);
            this.icon = GameData.Hex(icon);
        }
    }

    public struct ShapeStats
    {
        public string label;
        public Color color;
        public float speed, steer, heavy, gust, heat;

        public ShapeStats(string label, string color, float speed, float steer, float heavy, float gust, float heat)
        {
            this.label = label;
            this.color = GameData.Hex(color);
            this.speed = speed;
            this.steer = steer;
            this.heavy = heavy;
            this.gust = gust;
            this.heat = heat;
        }
    }

    // Level file format (Resources/Levels/*.json). Copy a level file to make a new one.
    [Serializable]
    public class LevelData
    {
        public string title;
        public string[] theme;
        public string intro;
        public string outro;
        public int sparkles_per_gap = 3;
        public float finish_after = 600f;
        public GateData[] gates;
    }

    [Serializable]
    public class GateData
    {
        public float x;
        public HoopData[] hoops;
    }

    [Serializable]
    public class HoopData
    {
        public string type;
        public float y;
        public float amp;
    }
}
