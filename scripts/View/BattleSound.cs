using System;
using Godot;

namespace RTSWorld.View
{
    // 총과 포의 효과음. 소리 수백 개가 한꺼번에 나지 않게 종류마다 간격을 둔다.
    public sealed partial class BattleSound : Node3D
    {
        private const string Root = "res://assets/sounds/";
        private const float MaxRange = 900.0f;

        // SoundKind 순서
        private static readonly string[][] Files =
        {
            new string[] { "rifle_1", "rifle_2", "rifle_3" },
            new string[] { "machine_gun_2" },
            new string[] { "cannon_1" },
            new string[] { "blast_1", "blast_2" },
            new string[] { "blast_2" },
        };
        private static readonly float[] Gaps = { 0.045f, 0.12f, 0.15f, 0.12f, 0.3f };
        private static readonly float[] Volumes = { -9.0f, 0.0f, 2.0f, 0.0f, 4.0f };
        private static readonly float[] Pitches = { 1.0f, 0.62f, 1.0f, 1.0f, 0.45f };
        private static readonly float[] Reaches = { 30.0f, 55.0f, 80.0f, 75.0f, 90.0f };
        private static readonly int[] Voices = { 10, 4, 3, 6, 3 };

        private readonly AudioStreamPlayer3D[][] players = new AudioStreamPlayer3D[Files.Length][];
        private readonly int[] next = new int[Files.Length];
        private readonly float[] quiet = new float[Files.Length];

        public void Setup()
        {
            for (int kind = 0; kind < Files.Length; kind++)
            {
                AudioStreamRandomizer stream = new AudioStreamRandomizer();
                foreach (string file in Files[kind])
                {
                    if (ResourceLoader.Exists($"{Root}{file}.ogg"))
                    {
                        stream.AddStream(-1, GD.Load<AudioStream>($"{Root}{file}.ogg"));
                    }
                }
                stream.RandomPitch = 1.12f;
                players[kind] = new AudioStreamPlayer3D[Voices[kind]];
                for (int voice = 0; voice < Voices[kind]; voice++)
                {
                    AudioStreamPlayer3D player = new AudioStreamPlayer3D();
                    player.Stream = stream;
                    player.VolumeDb = Volumes[kind];
                    player.PitchScale = Pitches[kind];
                    player.UnitSize = Reaches[kind];
                    player.MaxDistance = MaxRange;
                    AddChild(player);
                    players[kind][voice] = player;
                }
            }
        }

        public void Refresh(float delta)
        {
            for (int kind = 0; kind < quiet.Length; kind++)
            {
                quiet[kind] = Math.Max(0.0f, quiet[kind] - delta);
            }
        }

        public void Play(SoundKind sound, Vector3 at)
        {
            int kind = (int)sound;
            if (quiet[kind] > 0.0f || !IsVisibleInTree())
            {
                return;
            }
            quiet[kind] = Gaps[kind];
            AudioStreamPlayer3D player = players[kind][next[kind]];
            next[kind] = (next[kind] + 1) % Voices[kind];
            player.Position = at;
            player.Play();
        }
    }
}
