using UnityEngine;

//Short game sounds, generated in code so no audio files are needed.
//They play through the AudioListener, so the volume and mute settings apply.
public static class SoundCues
{
    private const int SampleRate = 44100;

    private static AudioSource _source;
    private static AudioClip _ownWord;
    private static AudioClip _otherWord;
    private static AudioClip _countdownTick;
    private static AudioClip _countdownGo;
    private static AudioClip _gameWon;
    private static AudioClip _gameOver;

    //A bright two-note chime when we found the word, a single softer note when someone else did.
    public static void PlayWordFound(bool byLocalPlayer)
    {
        if (byLocalPlayer)
            Play(_ownWord ??= CreateClip("OwnWord", 0.5f, 9f, (1046.5f, 0f), (1568f, 0.08f)), 0.8f);
        else
            Play(_otherWord ??= CreateClip("OtherWord", 0.35f, 12f, (659.3f, 0f)), 0.45f);
    }

    public static void PlayCountdownTick()
        => Play(_countdownTick ??= CreateClip("CountdownTick", 0.15f, 30f, (880f, 0f)), 0.5f);

    //The higher note at the end of the start countdown, when the board unlocks.
    public static void PlayCountdownGo()
        => Play(_countdownGo ??= CreateClip("CountdownGo", 0.35f, 10f, (1318.5f, 0f)), 0.6f);

    //A rising arpeggio for a win, two falling notes for a loss or a tie.
    public static void PlayGameOver(bool won)
    {
        if (won)
            Play(_gameWon ??= CreateClip("GameWon", 1f, 5f, (523.3f, 0f), (659.3f, 0.1f), (784f, 0.2f), (1046.5f, 0.3f)), 0.7f);
        else
            Play(_gameOver ??= CreateClip("GameOver", 0.7f, 6f, (392f, 0f), (261.6f, 0.18f)), 0.6f);
    }

    private static void Play(AudioClip clip, float volume)
    {
        if (_source == null)
        {
            var go = new GameObject("SoundCues");
            Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;
        }

        _source.PlayOneShot(clip, volume);
    }

    //Each note is a sine plus a quieter octave overtone, with a 5 ms attack and an exponential (bell like) decay.
    private static AudioClip CreateClip(string name, float length, float decay, params (float frequency, float start)[] notes)
    {
        var samples = new float[(int)(SampleRate * length)];

        foreach (var (frequency, start) in notes)
        {
            for (int i = (int)(start * SampleRate); i < samples.Length; i++)
            {
                float t = Mathf.Max(0f, i / (float)SampleRate - start);
                float envelope = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * decay);
                float wave = Mathf.Sin(2f * Mathf.PI * frequency * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * frequency * t);
                samples[i] += 0.35f * envelope * wave;
            }
        }

        //Fade out the last 20 ms so the clip does not end with a click.
        int fade = Mathf.Min(samples.Length, SampleRate / 50);
        for (int i = 0; i < samples.Length; i++)
        {
            int left = samples.Length - 1 - i;
            if (left < fade)
                samples[i] *= left / (float)fade;

            samples[i] = Mathf.Clamp(samples[i], -1f, 1f);
        }

        var clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
