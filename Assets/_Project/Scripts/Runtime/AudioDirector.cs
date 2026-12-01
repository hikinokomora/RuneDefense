using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Procedural sound effects: every clip is synthesised at startup, so the project needs no
    /// audio assets and no licensing. Kept deliberately cheap (one AudioSource, short clips).
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public enum Sfx
        {
            Shot,
            Hit,
            EnemyDeath,
            CrystalHit,
            Summon,
            WaveStart,
            Victory,
            Defeat,
            Place,
            Denied,
            Click,
            RuneFail
        }

        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [SerializeField] private int sampleRate = 44100;

        private AudioSource _source;
        private AudioClip[] _clips;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            _clips = new AudioClip[System.Enum.GetValues(typeof(Sfx)).Length];
            _clips[(int)Sfx.Shot] = BuildTone("shot", 0.08f, 880f, 520f, 0.35f, true);
            _clips[(int)Sfx.Hit] = BuildNoise("hit", 0.06f, 0.25f);
            _clips[(int)Sfx.EnemyDeath] = BuildTone("death", 0.22f, 420f, 110f, 0.5f, false);
            _clips[(int)Sfx.CrystalHit] = BuildTone("crystal_hit", 0.3f, 160f, 60f, 0.6f, true);
            _clips[(int)Sfx.Summon] = BuildArpeggio("summon", new[] { 440f, 554f, 659f, 880f }, 0.07f);
            _clips[(int)Sfx.WaveStart] = BuildArpeggio("wave", new[] { 220f, 330f }, 0.1f);
            _clips[(int)Sfx.Victory] = BuildArpeggio("victory", new[] { 523f, 659f, 784f, 1046f }, 0.12f);
            _clips[(int)Sfx.Defeat] = BuildTone("defeat", 0.8f, 220f, 70f, 0.6f, false);
            _clips[(int)Sfx.Place] = BuildTone("place", 0.09f, 330f, 520f, 0.35f, false);
            _clips[(int)Sfx.Denied] = BuildTone("denied", 0.16f, 180f, 140f, 0.3f, true);
            _clips[(int)Sfx.Click] = BuildTone("click", 0.035f, 1400f, 900f, 0.25f, false);
            _clips[(int)Sfx.RuneFail] = BuildArpeggio("rune_fail", new[] { 392f, 311f }, 0.09f);

            UI.DiegeticButton.AnyPressed += HandleButton;
        }

        private void OnDestroy() => UI.DiegeticButton.AnyPressed -= HandleButton;

        private void HandleButton(UI.DiegeticButton button) => Play(Sfx.Click);

        public void Play(Sfx sfx)
        {
            if (_clips == null) return;
            var clip = _clips[(int)sfx];
            if (clip != null) _source.PlayOneShot(clip, volume);
        }

        private AudioClip BuildTone(string name, float duration, float fromHz, float toHz, float gain, bool square)
        {
            var samples = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
            var data = new float[samples];
            var phase = 0f;

            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)samples;
                var frequency = Mathf.Lerp(fromHz, toHz, t);
                phase += 2f * Mathf.PI * frequency / sampleRate;

                var value = square ? Mathf.Sign(Mathf.Sin(phase)) * 0.5f : Mathf.Sin(phase);
                var envelope = Mathf.Pow(1f - t, 2f);
                data[i] = value * envelope * gain;
            }

            return CreateClip(name, data);
        }

        private AudioClip BuildNoise(string name, float duration, float gain)
        {
            var samples = Mathf.Max(1, Mathf.RoundToInt(duration * sampleRate));
            var data = new float[samples];
            var random = new System.Random(1337);

            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)samples;
                var envelope = Mathf.Pow(1f - t, 3f);
                data[i] = ((float)random.NextDouble() * 2f - 1f) * envelope * gain;
            }

            return CreateClip(name, data);
        }

        private AudioClip BuildArpeggio(string name, float[] notes, float noteLength)
        {
            var perNote = Mathf.Max(1, Mathf.RoundToInt(noteLength * sampleRate));
            var data = new float[perNote * notes.Length];

            for (var n = 0; n < notes.Length; n++)
            {
                for (var i = 0; i < perNote; i++)
                {
                    var t = i / (float)perNote;
                    var envelope = Mathf.Sin(Mathf.PI * t);
                    data[n * perNote + i] = Mathf.Sin(2f * Mathf.PI * notes[n] * i / sampleRate)
                                            * envelope * 0.4f;
                }
            }

            return CreateClip(name, data);
        }

        private AudioClip CreateClip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, sampleRate, false);
            clip.SetData(data, 0);
            RuntimeResources.Track(clip);
            return clip;
        }
    }
}
