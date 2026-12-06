using Godot;
using System.Collections.Generic;

public partial class Music : Node
{
    public static Music Instance { get; private set; }

    private static readonly Dictionary<string, string> Tracks = new()
    {
        { "menu", "res://assets/audio/music/menu_theme.wav" },
        { "battle", "res://assets/audio/music/battle_theme.wav" },
        { "boss", "res://assets/audio/music/boss_theme.wav" },
        { "gameover", "res://assets/audio/music/game_over.wav" }
    };

    private const float FadeTime = 1.2f;

    private readonly Dictionary<string, AudioStreamWav> _streams = new();
    private readonly List<AudioStreamPlayer> _players = new();
    private int _currentIdx = -1;
    private string _active = "";
    private Tween _fadeTween;

    public override void _Ready()
    {
        Instance = this;
        foreach (var key in Tracks.Keys)
        {
            _streams[key] = LoadTrack(Tracks[key]);
        }
        _players.Add(MakePlayer());
        _players.Add(MakePlayer());
    }

    private AudioStreamWav LoadTrack(string path)
    {
        AudioStreamWav s = null;
        if (path.StartsWith("res://"))
        {
            s = GD.Load<AudioStreamWav>(path);
        }
        else
        {
            s = AudioStreamWav.LoadFromFile(path);
        }
        if (s != null)
        {
            s.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            s.LoopBegin = 0;
            s.LoopEnd = (int)(s.GetLength() * s.MixRate);
        }
        return s;
    }

    private AudioStreamPlayer MakePlayer()
    {
        var p = new AudioStreamPlayer { Bus = "Music", VolumeDb = -80.0f };
        AddChild(p);
        return p;
    }

    public void Play(string key, float fade = FadeTime)
    {
        if (!_streams.TryGetValue(key, out var stream) || stream == null || key == _active)
            return;

        if (_fadeTween != null && _fadeTween.IsValid())
        {
            _fadeTween.Kill();
        }
        _fadeTween = null;

        int incomingIdx = _currentIdx != 0 ? 0 : 1;
        int outgoingIdx = 1 - incomingIdx;
        _active = key;
        _currentIdx = incomingIdx;

        var incoming = _players[incomingIdx];
        var outgoing = _players[outgoingIdx];

        incoming.Stream = stream;
        incoming.VolumeDb = -80.0f;
        incoming.Play();

        _fadeTween = CreateTween().SetParallel(true);
        _fadeTween.TweenProperty(incoming, "volume_db", 0.0f, fade);
        _fadeTween.TweenProperty(outgoing, "volume_db", -80.0f, fade);
        _fadeTween.Chain().TweenCallback(Callable.From(() =>
        {
            if (outgoing != _players[_currentIdx])
                outgoing.Stop();
        }));
    }

    public void PlayBattleTier(int tier, float fade = FadeTime)
    {
        if (tier <= 1)
        {
            Play("battle", fade);
            return;
        }

        string key = $"battle_tier_{tier}";
        if (!_streams.ContainsKey(key))
        {
            AudioStreamWav stream = LoadTrack(ChiptuneGenerator.EnsureBattleTier(tier));
            if (stream == null)
            {
                return;
            }

            _streams[key] = stream;
        }

        Play(key, fade);
    }

    public void Stop(float fade = FadeTime)
    {
        if (_fadeTween != null && _fadeTween.IsValid())
            _fadeTween.Kill();
        _fadeTween = null;
        foreach (var p in _players)
        {
            var tw = CreateTween();
            tw.TweenProperty(p, "volume_db", -80.0f, fade);
        }
        _active = "";
        _currentIdx = -1;
    }
}