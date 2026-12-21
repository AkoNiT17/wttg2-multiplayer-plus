using System;
using System.IO;

namespace WTTG2MP.Core.Protocol
{
    /// <summary>The host's difficulty (protocol 1.15). The original game has only Normal and Leet; the others are WTTG2+'s.</summary>
    public enum GameDifficulty : byte
    {
        Normal = 0,
        /// <summary>1337 mode.</summary>
        Leet = 1,
        Casual = 2,
        Nightmare = 3,
        /// <summary>WTTG2+'s separate game without enemies: not playable in a session.</summary>
        Hacker = 4,
    }

    /// <summary>WTTG2+'s date events. Each PC picks them by its own date; in a session the host's count for both (protocol 1.15).</summary>
    [Flags]
    public enum DateEvents : byte
    {
        None = 0,
        AprilFools = 1,
        Easter = 2,
        Halloween = 4,
        Christmas = 8,
        NewYear = 16,
    }

    /// <summary>Parts of the host's game that the original game does not have.</summary>
    [Flags]
    public enum GameFeatures : uint
    {
        None = 0,
        Keypad = 1,
        Elevator = 2,
        Tarot = 4,
        Phone = 8,
        Swan = 16,
        Laser = 32,
    }

    /// <summary>
    /// What the host's game can do (protocol 1.15, plus-plan 4.1): the guest asks this list instead of "is it WTTG2+?". The
    /// original game's list has its own five enemies and no features.
    /// </summary>
    public sealed class GameCapabilities
    {
        public bool Plus;
        /// <summary>The enemies this game has, one bit per ENEMY_STATE value (see <see cref="State.EnemySet"/>).</summary>
        public uint Enemies = State.EnemySet.Original;
        public GameFeatures Features;

        public GameCapabilities Clone() { return new GameCapabilities { Plus = Plus, Enemies = Enemies, Features = Features }; }

        public void Write(BinaryWriter w)
        {
            w.Write(Plus);
            w.Write(Enemies);
            w.Write((uint)Features);
        }

        public static GameCapabilities Read(BinaryReader r)
        {
            return new GameCapabilities { Plus = r.ReadBoolean(), Enemies = State.EnemySet.Clean(r.ReadUInt32()), Features = (GameFeatures)r.ReadUInt32() };
        }

        public override string ToString()
        {
            return (Plus ? "WTTG2+" : "original game") + ", " + State.EnemySet.Count(Enemies) + " enemies, features: " + Features;
        }
    }

    public static class Difficulties
    {
        public static string Name(GameDifficulty d)
        {
            switch (d)
            {
                case GameDifficulty.Leet: return "1337";
                case GameDifficulty.Casual: return "casual";
                case GameDifficulty.Nightmare: return "nightmare";
                case GameDifficulty.Hacker: return "Hacker Mode";
                default: return "normal";
            }
        }

        public const string HackerModeRefused = "WTTG2+'s Hacker Mode has no multiplayer: choose another difficulty";

        /// <summary>A difficulty this build does not know cannot be started: a protocol error, like an unknown enemy state.</summary>
        public static GameDifficulty Read(BinaryReader r)
        {
            byte b = r.ReadByte();
            if (b > (byte)GameDifficulty.Hacker) throw new IOException("unknown difficulty " + b);
            return (GameDifficulty)b;
        }
    }
}
