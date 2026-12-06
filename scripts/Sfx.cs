using Godot;
using System.Collections.Generic;

public partial class Sfx : Node
{
    public static Sfx Instance { get; private set; }

    private const string SfxDir = "res://assets/audio/sfx";
    private static readonly string[] Names = { "coin", "dash", "explode", "hurt", "powerup", "wave", "gameover" };

    private static readonly Dictionary<string, int> Polyphony = new()
    {
        { "coin", 12 },
        { "dash", 4 },
        { "explode", 8 },
        { "hurt", 4 },
        { "powerup", 6 }
    };

    private readonly Dictionary<string, AudioStream> _streams = new();
    private readonly Dictionary<string, AudioStreamPlayer> _polyPlayers = new();
    private AudioStreamPlayer _coinPlayer;
    private AudioStreamPolyphonic _coinPoly;

    public override void _Ready()
    {
        Instance = this;
        foreach (var soundName in Names)
        {
            _streams[soundName] = GD.Load<AudioStream>($"{SfxDir}/{soundName}.wav");
        }
        foreach (var soundName in Polyphony.Keys)
        {
            var poly = new AudioStreamPolyphonic { Polyphony = Polyphony[soundName] };
            var player = new AudioStreamPlayer
            {
                Stream = poly,
                Bus = "Sfx"
            };
            AddChild(player);
            player.Play();
            _polyPlayers[soundName] = player;
            if (soundName == "coin")
            {
                _coinPoly = poly;
                _coinPlayer = player;
            }
        }
    }

    public void Play(string soundName, float pitchScale = 1.0f, float volumeDb = 0.0f)
    {
        if (!_streams.TryGetValue(soundName, out var stream) || stream == null)
            return;

        if (_polyPlayers.TryGetValue(soundName, out var polyPlayer) && polyPlayer != null)
        {
            var pb = polyPlayer.GetStreamPlayback() as AudioStreamPlaybackPolyphonic;
            if (pb != null)
            {
                pb.PlayStream(stream, 0, volumeDb, pitchScale);
            }
            return;
        }

        var p = new AudioStreamPlayer
        {
            Stream = stream,
            PitchScale = pitchScale,
            VolumeDb = volumeDb,
            Bus = "Sfx"
        };
        p.Finished += () => p.QueueFree();
        AddChild(p);
        p.Play();
    }
}