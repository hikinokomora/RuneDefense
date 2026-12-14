using UnityEngine;

namespace RuneDefense.Runtime
{
    /// <summary>
    /// Procedural medieval soundscape: every effect and the ambient loop are synthesised once per app
    /// launch (no assets, no licences) and reused across scene reloads. Effects are rate-limited per type
    /// so many towers firing at once never clip; the ambient ducks on pause and on the result screen.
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
            RuneFail,
            Frost,
            Fire,
            Golem,
            Crossbow,
            Thrust,
            Catapult,
            MeteorCast,
            MeteorImpact,
            Fusion,
            Firework,
            Lightning,
            IceWall,
            DragonRoar,
            DragonFire
        }

        private const int SampleRate = 22050;
        private const float AmbientSeconds = 32f;

        [SerializeField, Range(0f, 1f)] private float volume = 0.6f;
        [Tooltip("Ambient loop level, about -18 dB.")]
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.126f;

        private static AudioClip[] s_clips;
        private static AudioClip s_ambient;

        // Minimum seconds between two plays of the same effect.
        private static readonly float[] MinInterval =
            { 0.06f, 0.05f, 0.05f, 0.15f, 0.1f, 0.5f, 1f, 1f, 0.05f, 0.25f, 0.05f, 0.3f, 0.25f, 0.12f, 0.12f,
              0.1f, 0.08f, 0.2f, 0.2f, 0.15f, 0.3f,
              0.12f, 0.2f, 0.3f, 1f, 0.4f };

        private readonly float[] _lastPlayed = new float[MinInterval.Length];
        private AudioSource _source;
        private AudioSource _music;
        private GameRuntime _runtime;

        private void Awake()
        {
            _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            if (s_clips == null) s_clips = BuildClips();
            if (s_ambient == null) s_ambient = BuildAmbient();

            _music = gameObject.AddComponent<AudioSource>();
            _music.clip = s_ambient;
            _music.loop = true;
            _music.spatialBlend = 0f;
            _music.volume = musicVolume;
            _music.Play();

            for (var i = 0; i < _lastPlayed.Length; i++) _lastPlayed[i] = -10f;
            _runtime = GetComponent<GameRuntime>();
            UI.DiegeticButton.AnyPressed += HandleButton;
        }

        private void OnDestroy() => UI.DiegeticButton.AnyPressed -= HandleButton;

        private void HandleButton(UI.DiegeticButton button) => Play(Sfx.Click);

        private void Update()
        {
            if (_runtime == null) return;
            var target = _runtime.State == GameRuntime.Flow.Result ? musicVolume * 0.35f
                : _runtime.State == GameRuntime.Flow.Paused ? musicVolume * 0.5f
                : musicVolume;
            _music.volume = Mathf.MoveTowards(_music.volume, target, Time.unscaledDeltaTime * 0.15f);
        }

        public void Play(Sfx sfx)
        {
            if (s_clips == null) return;
            var index = (int)sfx;
            var now = Time.unscaledTime;
            if (now - _lastPlayed[index] < MinInterval[index]) return;
            _lastPlayed[index] = now;
            var clip = s_clips[index];
            if (clip != null) _source.PlayOneShot(clip, volume);
        }

        private const int SpatialVoices = 10;
        private AudioSource[] _voices;
        private int _nextVoice;

        /// <summary>
        /// Sound from a point in the room: arrows twang at the archer, the crystal rings at the crystal, the dragon
        /// roars from where it flies. Unity's built-in 3D panning and distance roll-off tuned for a tabletop.
        /// </summary>
        public void Play(Sfx sfx, Vector3 position)
        {
            if (s_clips == null) return;
            var index = (int)sfx;
            var now = Time.unscaledTime;
            if (now - _lastPlayed[index] < MinInterval[index]) return;
            _lastPlayed[index] = now;
            var clip = s_clips[index];
            if (clip == null) return;
            if (_voices == null) BuildVoices();
            var voice = _voices[_nextVoice];
            _nextVoice = (_nextVoice + 1) % _voices.Length;
            voice.transform.position = position;
            voice.clip = clip;
            voice.volume = volume;
            voice.Play();
        }

        private static AudioClip s_wings;

        /// <summary>Looping wing beats that follow a flying object (the dragon), heard from where it is.</summary>
        public AudioSource AttachWingLoop(Transform target)
        {
            if (s_wings == null) s_wings = BuildWings();
            var source = target.gameObject.AddComponent<AudioSource>();
            source.clip = s_wings;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 0.3f;
            source.maxDistance = 6f;
            source.dopplerLevel = 0f;
            source.volume = volume * 0.8f;
            return source;
        }

        // Two seconds of heavy wing beats: low noise pulsed about twice a second; seamless loop.
        private static AudioClip BuildWings()
        {
            var samples = Samples(2f);
            var data = new float[samples];
            var random = new System.Random(5);
            var last = 0f;
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)SampleRate;
                last = Mathf.Lerp(last, (float)(random.NextDouble() * 2.0 - 1.0), 0.08f);
                var beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * 2f * t)), 3f);
                data[i] = last * (0.15f + beat) * 2.2f;
            }

            Normalize(data, 0.8f);
            var clip = AudioClip.Create("wings", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void BuildVoices()
        {
            _voices = new AudioSource[SpatialVoices];
            for (var i = 0; i < _voices.Length; i++)
            {
                var go = new GameObject("SpatialVoice");
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                // Tabletop distances: full level within 35 cm, still audible across a room.
                source.minDistance = 0.35f;
                source.maxDistance = 6f;
                source.dopplerLevel = 0f;
                source.spread = 30f;
                _voices[i] = source;
            }
        }

        private static AudioClip[] BuildClips()
        {
            var clips = new AudioClip[MinInterval.Length];
            var random = new System.Random(1337);
            clips[(int)Sfx.Shot] = Clip("bow", Mix(Pluck(random, 0.22f, 330f, 0.985f, 0.6f), Noise(random, 0.03f, 0.25f, 4f)));
            clips[(int)Sfx.Hit] = Clip("hit", Noise(random, 0.07f, 0.35f, 3f));
            clips[(int)Sfx.EnemyDeath] = Clip("death", Mix(Sweep(0.22f, 380f, 90f, 0.4f, 0.3f), Noise(random, 0.12f, 0.25f, 2f)));
            clips[(int)Sfx.CrystalHit] = Clip("crystal", Bell(0.7f, 880f, 0.45f));
            clips[(int)Sfx.Summon] = Clip("summon", Arpeggio(new[] { 587f, 740f, 880f, 1175f }, 0.08f, 0.35f, true));
            clips[(int)Sfx.WaveStart] = Clip("horn", Horn(new[] { 146.8f, 220f }, new[] { 0.35f, 0.7f }, 1.0f));
            clips[(int)Sfx.Victory] = Clip("victory", Horn(new[] { 293.7f, 370f, 440f, 587.3f }, new[] { 0.18f, 0.18f, 0.18f, 0.7f }, 1.0f));
            clips[(int)Sfx.Defeat] = Clip("defeat", Horn(new[] { 220f, 207.7f, 174.6f, 146.8f }, new[] { 0.3f, 0.3f, 0.3f, 0.9f }, 1.0f));
            clips[(int)Sfx.Place] = Clip("place", Mix(Pluck(random, 0.12f, 180f, 0.9f, 0.5f), Noise(random, 0.02f, 0.3f, 6f)));
            clips[(int)Sfx.Denied] = Clip("denied", Mix(Sweep(0.16f, 190f, 150f, 0.35f, 0.5f), Sweep(0.16f, 200f, 158f, 0.25f, 0.5f)));
            clips[(int)Sfx.Click] = Clip("click", Pluck(random, 0.05f, 1200f, 0.8f, 0.3f));
            clips[(int)Sfx.RuneFail] = Clip("rune_fail", Arpeggio(new[] { 392f, 311f }, 0.1f, 0.3f, false));
            clips[(int)Sfx.Frost] = Clip("frost", Shimmer(random, 0.35f, 0.18f));
            clips[(int)Sfx.Fire] = Clip("fire", Crackle(random, 0.22f, 0.3f));
            clips[(int)Sfx.Golem] = Clip("golem", Mix(Sweep(0.28f, 85f, 38f, 0.7f, 0f), Noise(random, 0.08f, 0.3f, 2f)));
            // Crossbow: a low, tight string snap with a wooden knock.
            clips[(int)Sfx.Crossbow] = Clip("crossbow", Mix(Pluck(random, 0.18f, 196f, 0.97f, 0.7f), Noise(random, 0.04f, 0.45f, 5f)));
            clips[(int)Sfx.Thrust] = Clip("thrust", Mix(Sweep(0.09f, 900f, 300f, 0.15f, 0f), Noise(random, 0.06f, 0.35f, 3f)));
            // Catapult: creaking release and a heavy thump.
            clips[(int)Sfx.Catapult] = Clip("catapult", Mix(Sweep(0.35f, 70f, 45f, 0.6f, 0.2f), Noise(random, 0.18f, 0.25f, 1.5f)));
            clips[(int)Sfx.MeteorCast] = Clip("meteor_cast", Mix(Arpeggio(new[] { 440f, 659f, 880f }, 0.06f, 0.25f, true), Crackle(random, 0.3f, 0.2f)));
            clips[(int)Sfx.MeteorImpact] = Clip("meteor_impact", Mix(Sweep(0.5f, 120f, 30f, 0.8f, 0.3f), Crackle(random, 0.45f, 0.5f)));
            clips[(int)Sfx.Fusion] = Clip("fusion", Mix(Arpeggio(new[] { 293.7f, 440f, 587.3f, 880f, 1174.7f }, 0.07f, 0.35f, true), Shimmer(random, 0.5f, 0.12f)));
            clips[(int)Sfx.Firework] = Clip("firework", Mix(Noise(random, 0.05f, 0.6f, 6f), Crackle(random, 0.5f, 0.35f)));
            // Lightning: a sharp white crack then a rolling low tail.
            clips[(int)Sfx.Lightning] = Clip("lightning", Mix(Noise(random, 0.04f, 0.9f, 2f), Sweep(0.6f, 110f, 40f, 0.5f, 0.6f)));
            clips[(int)Sfx.IceWall] = Clip("ice_wall", Mix(Shimmer(random, 0.6f, 0.25f), Noise(random, 0.15f, 0.4f, 3f)));
            // Dragon roar: detuned saw-like sweep falling in pitch with noise breath.
            clips[(int)Sfx.DragonRoar] = Clip("dragon_roar", Mix(Mix(Sweep(1.1f, 180f, 70f, 0.6f, 0.8f), Sweep(1.1f, 187f, 73f, 0.4f, 0.8f)),
                Noise(random, 1.0f, 0.3f, 1f)));
            clips[(int)Sfx.DragonFire] = Clip("dragon_fire", Mix(Crackle(random, 0.9f, 0.6f), Noise(random, 0.9f, 0.35f, 0.8f)));
            return clips;
        }

        private static AudioClip Clip(string name, float[] data)
        {
            Normalize(data, 0.9f);
            var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // Karplus-Strong plucked string: a noise burst through a damped delay line.
        private static float[] Pluck(System.Random random, float seconds, float hz, float decay, float gain)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            var period = Mathf.Max(2, Mathf.RoundToInt(SampleRate / hz));
            var line = new float[period];
            for (var i = 0; i < period; i++) line[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            for (var i = 0; i < samples; i++)
            {
                var a = line[i % period];
                var b = line[(i + 1) % period];
                var value = 0.5f * (a + b) * decay;
                line[i % period] = value;
                data[i] = value * gain * Envelope(i, samples, 0.002f);
            }

            return data;
        }

        private static float[] Noise(System.Random random, float seconds, float gain, float power)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            var last = 0f;
            for (var i = 0; i < samples; i++)
            {
                // One-pole low-pass keeps it woody instead of hissy.
                last = Mathf.Lerp(last, (float)(random.NextDouble() * 2.0 - 1.0), 0.35f);
                data[i] = last * gain * Mathf.Pow(1f - i / (float)samples, power);
            }

            return data;
        }

        private static float[] Sweep(float seconds, float fromHz, float toHz, float gain, float squareMix)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            var phase = 0f;
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)samples;
                phase += 2f * Mathf.PI * Mathf.Lerp(fromHz, toHz, t) / SampleRate;
                var sine = Mathf.Sin(phase);
                var value = Mathf.Lerp(sine, Mathf.Sign(sine) * 0.6f, squareMix);
                data[i] = value * gain * Mathf.Pow(1f - t, 2f) * Envelope(i, samples, 0.003f);
            }

            return data;
        }

        // Inharmonic partials of a small glass bell.
        private static float[] Bell(float seconds, float hz, float gain)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            float[] ratios = { 1f, 2.76f, 5.4f, 8.93f };
            float[] levels = { 1f, 0.5f, 0.25f, 0.12f };
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)SampleRate;
                var value = 0f;
                for (var p = 0; p < ratios.Length; p++)
                    value += Mathf.Sin(2f * Mathf.PI * hz * ratios[p] * t) * levels[p] * Mathf.Exp(-t * (4f + p * 3f));
                data[i] = value * gain * Envelope(i, samples, 0.001f);
            }

            return data;
        }

        private static float[] Arpeggio(float[] notes, float noteSeconds, float gain, bool sparkle)
        {
            var perNote = Samples(noteSeconds);
            var tail = Samples(0.25f);
            var data = new float[perNote * notes.Length + tail];
            for (var n = 0; n < notes.Length; n++)
            {
                var length = perNote + tail;
                for (var i = 0; i < length && n * perNote + i < data.Length; i++)
                {
                    var t = i / (float)SampleRate;
                    var value = Mathf.Sin(2f * Mathf.PI * notes[n] * t) + (sparkle ? 0.3f * Mathf.Sin(4f * Mathf.PI * notes[n] * t) : 0f);
                    data[n * perNote + i] += value * gain * Mathf.Exp(-t * 7f) * Envelope(i, length, 0.004f);
                }
            }

            return data;
        }

        // Brass-like tone: a few harmonics with a slow attack, one note after another.
        private static float[] Horn(float[] notes, float[] durations, float gain)
        {
            var total = 0;
            for (var i = 0; i < durations.Length; i++) total += Samples(durations[i]);
            var data = new float[total];
            var offset = 0;
            for (var n = 0; n < notes.Length; n++)
            {
                var length = Samples(durations[n]);
                for (var i = 0; i < length; i++)
                {
                    var t = i / (float)SampleRate;
                    var vibrato = 1f + 0.004f * Mathf.Sin(2f * Mathf.PI * 5f * t);
                    var phase = 2f * Mathf.PI * notes[n] * vibrato * t;
                    var value = Mathf.Sin(phase) + 0.5f * Mathf.Sin(2f * phase) + 0.3f * Mathf.Sin(3f * phase) + 0.15f * Mathf.Sin(4f * phase);
                    var attack = Mathf.Clamp01(t / 0.05f);
                    var release = Mathf.Clamp01((length - i) / (SampleRate * 0.08f));
                    data[offset + i] = value * gain * 0.5f * attack * release;
                }

                offset += length;
            }

            return data;
        }

        private static float[] Shimmer(System.Random random, float seconds, float gain)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            float[] tones = { 1568f, 2093f, 2637f };
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)SampleRate;
                var value = 0f;
                for (var k = 0; k < tones.Length; k++)
                    value += Mathf.Sin(2f * Mathf.PI * tones[k] * t) * (0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (11f + k * 4f) * t));
                value += (float)(random.NextDouble() * 2.0 - 1.0) * 0.15f;
                data[i] = value * gain * Mathf.Pow(1f - i / (float)samples, 1.5f) * Envelope(i, samples, 0.01f);
            }

            return data;
        }

        private static float[] Crackle(System.Random random, float seconds, float gain)
        {
            var samples = Samples(seconds);
            var data = new float[samples];
            var burst = 0f;
            for (var i = 0; i < samples; i++)
            {
                if (random.NextDouble() < 0.004) burst = 1f;
                burst *= 0.993f;
                var noise = (float)(random.NextDouble() * 2.0 - 1.0);
                data[i] = noise * (0.15f + burst) * gain * Mathf.Pow(1f - i / (float)samples, 1.2f);
            }

            return data;
        }

        /// <summary>
        /// D dorian drone with a plucked lute line. Notes running past the end wrap to the start and the
        /// drone frequencies fit a whole number of cycles, so the loop has no seam.
        /// </summary>
        private static AudioClip BuildAmbient()
        {
            var samples = Samples(AmbientSeconds);
            var data = new float[samples];
            float[] drone = { 73.42f, 110f, 146.83f };
            float[] levels = { 0.35f, 0.22f, 0.12f };
            for (var d = 0; d < drone.Length; d++)
            {
                var hz = Mathf.Round(drone[d] * AmbientSeconds) / AmbientSeconds;
                for (var i = 0; i < samples; i++)
                {
                    var t = i / (float)SampleRate;
                    var swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * (d + 1) * t / AmbientSeconds);
                    data[i] += Mathf.Sin(2f * Mathf.PI * hz * t) * levels[d] * swell;
                }
            }

            // Lute: D dorian, one phrase every ~1.33 s with occasional rests.
            float[] scale = { 293.66f, 329.63f, 349.23f, 392f, 440f, 493.88f, 523.25f, 587.33f };
            var random = new System.Random(77);
            var step = Samples(AmbientSeconds / 24f);
            for (var beat = 0; beat < 24; beat++)
            {
                if (random.NextDouble() < 0.25) continue;
                var note = scale[random.Next(scale.Length)] * (random.NextDouble() < 0.3 ? 0.5f : 1f);
                var pluck = Pluck(random, 1.2f, note, 0.996f, 0.28f);
                var start = beat * step;
                for (var i = 0; i < pluck.Length; i++) data[(start + i) % samples] += pluck[i];
            }

            Normalize(data, 0.8f);
            var clip = AudioClip.Create("ambient", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static float[] Mix(float[] a, float[] b)
        {
            var result = new float[Mathf.Max(a.Length, b.Length)];
            for (var i = 0; i < a.Length; i++) result[i] += a[i];
            for (var i = 0; i < b.Length; i++) result[i] += b[i];
            return result;
        }

        private static void Normalize(float[] data, float peak)
        {
            var max = 0f;
            for (var i = 0; i < data.Length; i++) max = Mathf.Max(max, Mathf.Abs(data[i]));
            if (max <= peak || max <= 0f) return;
            var scale = peak / max;
            for (var i = 0; i < data.Length; i++) data[i] *= scale;
        }

        private static int Samples(float seconds) => Mathf.Max(1, Mathf.RoundToInt(seconds * SampleRate));

        private static float Envelope(int i, int length, float fadeSeconds)
        {
            var fade = Mathf.Max(1, Mathf.RoundToInt(fadeSeconds * SampleRate));
            if (i < fade) return i / (float)fade;
            return Mathf.Clamp01((length - i) / (float)fade);
        }
    }
}
