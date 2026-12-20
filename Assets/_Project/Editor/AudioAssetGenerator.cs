using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace SpaceAdventure.EditorTools
{
    /// <summary>
    /// Generates every audio asset in Assets/Audio from code:
    ///   - 5 original chiptune loops / stings and 29 sound effects as 16-bit mono WAV files,
    ///   - the Master / Music / SFX AudioMixer with exposed MasterVolume, MusicVolume, SfxVolume,
    ///   - the AudioLibrary asset (in Assets/Audio/Resources) that binds clips + mixer.
    /// All audio is synthesised here, so it is original work with no third-party licensing.
    /// </summary>
    public static class AudioAssetGenerator
    {
        private const int SR = 44100;
        private const string AudioRoot = "Assets/Audio";
        private const string MusicRoot = AudioRoot + "/Music";
        private const string PlayerRoot = AudioRoot + "/SFX/Player";
        private const string EventsRoot = AudioRoot + "/SFX/Events";
        private const string WorldRoot = AudioRoot + "/SFX/World";
        private const string UiRoot = AudioRoot + "/SFX/UI";
        private const string ResourcesRoot = AudioRoot + "/Resources";
        private const string MixerPath = ResourcesRoot + "/AudioMixer.mixer";
        private const string LibraryPath = ResourcesRoot + "/AudioLibrary.asset";

        private enum Wave { Sine, Square, Triangle, Saw }

        [MenuItem("Space Adventure/Audio/Regenerate All Audio (Synth + Mixer + Library)")]
        public static void RegenerateAllMenu()
        {
            GenerateAll(true);
        }

        /// <summary>Called by EmergencyBuilder.BuildAll. Generates missing clips, keeps existing ones.</summary>
        public static void GenerateAll()
        {
            GenerateAll(false);
        }

        public static void GenerateAll(bool force)
        {
            EnsureFolders();
            List<string> written = new List<string>();

            GenerateMusic(written, force);
            GenerateSfx(written, force);

            if (written.Count > 0) AssetDatabase.Refresh();
            for (int i = 0; i < written.Count; i++)
                ConfigureImporter(written[i], written[i].Contains("/Music/"));

            EnsureMixer();
            BuildLibrary();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AudioAssetGenerator] Audio ready. WAV files written this run: " + written.Count);
        }

        // ============================================================
        //  Files and import settings
        // ============================================================
        private static void EnsureFolders()
        {
            string[] folders =
            {
                AudioRoot, MusicRoot, AudioRoot + "/SFX", PlayerRoot, EventsRoot, WorldRoot, UiRoot, ResourcesRoot
            };
            for (int i = 0; i < folders.Length; i++)
            {
                string path = folders[i];
                if (AssetDatabase.IsValidFolder(path)) continue;
                string parent = Path.GetDirectoryName(path).Replace("\\", "/");
                string leaf = Path.GetFileName(path);
                if (!AssetDatabase.IsValidFolder(parent)) AssetDatabase.CreateFolder(Path.GetDirectoryName(parent).Replace("\\", "/"), parent);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static void ConfigureImporter(string path, bool music)
        {
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                Debug.LogWarning("[AudioAssetGenerator] No AudioImporter for " + path);
                return;
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.PCM;
            settings.quality = music ? 0.72f : 1f;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = music;
            importer.SaveAndReimport();
        }

        private static void WriteClip(string path, float[] samples, float peak, float edgeFadeSeconds, bool force,
            List<string> written)
        {
            if (!force && File.Exists(path) && new FileInfo(path).Length > 1000) return;
            Normalize(samples, peak);
            if (edgeFadeSeconds > 0f) ApplyEdgeFades(samples, edgeFadeSeconds);
            WriteWav(path, samples);
            written.Add(path);
        }

        private static void WriteWav(string path, float[] samples)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            int dataSize = samples.Length * 2;
            using (FileStream stream = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (BinaryWriter writer = new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt "));
                writer.Write(16);
                writer.Write((short)1);          // PCM
                writer.Write((short)1);          // mono
                writer.Write(SR);
                writer.Write(SR * 2);            // byte rate
                writer.Write((short)2);          // block align
                writer.Write((short)16);         // bits per sample
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                for (int i = 0; i < samples.Length; i++)
                {
                    float v = Mathf.Clamp(samples[i], -1f, 1f);
                    writer.Write((short)Mathf.Clamp(Mathf.RoundToInt(v * 32767f), -32768, 32767));
                }
            }
        }

        // ============================================================
        //  Synth primitives
        // ============================================================
        private static float[] NewBuffer(float seconds)
        {
            return new float[Mathf.Max(1, Mathf.CeilToInt(seconds * SR))];
        }

        private static float Hz(int midi)
        {
            return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
        }

        private static void AddTone(float[] buffer, float start, float duration, float freqStart, float freqEnd,
            float amp, Wave wave, float attack = 0.005f, float release = 0.05f)
        {
            int startIndex = Mathf.Max(0, Mathf.FloorToInt(start * SR));
            int length = Mathf.Max(1, Mathf.FloorToInt(duration * SR));
            float attackSamples = Mathf.Max(1f, attack * SR);
            float releaseSamples = Mathf.Max(1f, release * SR);
            double phase = 0.0;

            for (int i = 0; i < length; i++)
            {
                int index = startIndex + i;
                if (index >= buffer.Length) break;
                float t = i / (float)length;
                float frequency = Mathf.Lerp(freqStart, freqEnd, t);
                phase += 2.0 * Math.PI * frequency / SR;
                if (phase > Math.PI * 2.0) phase -= Math.PI * 2.0;

                float sample;
                switch (wave)
                {
                    case Wave.Square:
                        sample = Math.Sin(phase) >= 0.0 ? 1f : -1f;
                        break;
                    case Wave.Triangle:
                        sample = (float)(2.0 / Math.PI * Math.Asin(Math.Sin(phase)));
                        break;
                    case Wave.Saw:
                        sample = (float)(2.0 * (phase / (2.0 * Math.PI)) - 1.0);
                        break;
                    default:
                        sample = (float)Math.Sin(phase);
                        break;
                }

                float env = 1f;
                if (i < attackSamples) env = i / attackSamples;
                if (i > length - releaseSamples) env = Mathf.Min(env, (length - i) / releaseSamples);
                buffer[index] += sample * amp * Mathf.Clamp01(env);
            }
        }

        private static void AddNote(float[] buffer, float start, float duration, int midi, float amp, Wave wave,
            float attack = 0.008f, float release = 0.08f)
        {
            float frequency = Hz(midi);
            AddTone(buffer, start, duration, frequency, frequency, amp, wave, attack, release);
        }

        private static void AddNoise(float[] buffer, float start, float duration, float amp, float lowpass,
            float attack, float release, int seed)
        {
            int startIndex = Mathf.Max(0, Mathf.FloorToInt(start * SR));
            int length = Mathf.Max(1, Mathf.FloorToInt(duration * SR));
            float attackSamples = Mathf.Max(1f, attack * SR);
            float releaseSamples = Mathf.Max(1f, release * SR);
            System.Random rng = new System.Random(seed);
            float filter = Mathf.Clamp(lowpass, 0.01f, 1f);
            float lp = 0f;

            for (int i = 0; i < length; i++)
            {
                int index = startIndex + i;
                if (index >= buffer.Length) break;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * filter;

                float env = 1f;
                if (i < attackSamples) env = i / attackSamples;
                if (i > length - releaseSamples) env = Mathf.Min(env, (length - i) / releaseSamples);
                buffer[index] += lp * amp * Mathf.Clamp01(env);
            }
        }

        private static void AddKick(float[] buffer, float start, float amp)
        {
            AddTone(buffer, start, 0.18f, 150f, 45f, amp, Wave.Sine, 0.002f, 0.14f);
        }

        private static void AddHat(float[] buffer, float start, float amp, int seed)
        {
            AddNoise(buffer, start, 0.045f, amp, 0.85f, 0.001f, 0.035f, seed);
        }

        private static void AddSnare(float[] buffer, float start, float amp, int seed)
        {
            AddNoise(buffer, start, 0.11f, amp, 0.6f, 0.001f, 0.09f, seed);
            AddTone(buffer, start, 0.07f, 230f, 150f, amp * 0.5f, Wave.Triangle, 0.001f, 0.06f);
        }

        private static void Normalize(float[] buffer, float peak)
        {
            float max = 0f;
            for (int i = 0; i < buffer.Length; i++) max = Mathf.Max(max, Mathf.Abs(buffer[i]));
            if (max < 1e-5f) return;

            // Gentle tanh drive rounds off harsh peaks, then scale to the requested peak level.
            float drive = 1.25f / max;
            float max2 = 0f;
            for (int i = 0; i < buffer.Length; i++)
            {
                float v = (float)Math.Tanh(buffer[i] * drive);
                buffer[i] = v;
                max2 = Mathf.Max(max2, Mathf.Abs(v));
            }
            if (max2 < 1e-5f) return;
            float gain = peak / max2;
            for (int i = 0; i < buffer.Length; i++) buffer[i] *= gain;
        }

        private static void ApplyEdgeFades(float[] buffer, float seconds)
        {
            int n = Mathf.Min(buffer.Length / 2, Mathf.FloorToInt(seconds * SR));
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                buffer[i] *= k;
                buffer[buffer.Length - 1 - i] *= k;
            }
        }

        // ============================================================
        //  Music
        // ============================================================
        private static void GenerateMusic(List<string> written, bool force)
        {
            WriteClip(MusicRoot + "/music_menu.wav", BuildMenuMusic(), 0.86f, 0.012f, force, written);
            WriteClip(MusicRoot + "/music_gameplay.wav", BuildGameplayMusic(), 0.86f, 0.012f, force, written);
            WriteClip(MusicRoot + "/music_shop.wav", BuildShopMusic(), 0.84f, 0.012f, force, written);
            WriteClip(MusicRoot + "/music_victory.wav", BuildVictoryMusic(), 0.88f, 0.01f, force, written);
            WriteClip(MusicRoot + "/music_defeat.wav", BuildDefeatMusic(), 0.86f, 0.02f, force, written);
        }

        private static float[] BuildMenuMusic()
        {
            const float bpm = 96f;
            float beat = 60f / bpm;
            float bar = beat * 4f;
            float[] buffer = NewBuffer(bar * 8f);

            int[] roots = { 45, 41, 36, 43 };
            int[][] chords =
            {
                new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 60, 64, 67 }, new[] { 55, 59, 62 }
            };
            int[] arp = { 0, 1, 2, 1, 0, 1, 2, 1, 2, 1, 0, 1, 2, 1, 0, 1 };

            for (int c = 0; c < 4; c++)
            {
                float t0 = c * 2f * bar;
                for (int n = 0; n < 3; n++)
                {
                    AddNote(buffer, t0, 2f * bar - 0.08f, chords[c][n], 0.055f, Wave.Triangle, 0.2f, 0.35f);
                    AddNote(buffer, t0, 2f * bar - 0.08f, chords[c][n] - 12, 0.032f, Wave.Sine, 0.25f, 0.35f);
                }

                for (int b = 0; b < 2; b++)
                    AddNote(buffer, t0 + b * bar, bar * 0.9f, roots[c] - 12, 0.11f, Wave.Sine, 0.02f, 0.2f);

                for (int k = 0; k < 16; k++)
                {
                    int midi = chords[c][arp[k]] + 12;
                    AddNote(buffer, t0 + k * beat * 0.5f, beat * 0.42f, midi, 0.04f, Wave.Square, 0.004f, 0.07f);
                }

                for (int b = 0; b < 2; b++)
                {
                    float tb = t0 + b * bar;
                    AddKick(buffer, tb, 0.1f);
                    AddKick(buffer, tb + beat * 2f, 0.07f);
                    for (int k = 0; k < 4; k++)
                        AddHat(buffer, tb + (k + 0.5f) * beat, 0.022f, 31 + c * 17 + b * 5 + k);
                }

                AddNote(buffer, t0 + bar + beat * 2f, bar * 0.8f, chords[c][2] + 24, 0.028f, Wave.Sine, 0.02f, 0.5f);
            }

            return buffer;
        }

        private static float[] BuildGameplayMusic()
        {
            const float bpm = 128f;
            float beat = 60f / bpm;
            float bar = beat * 4f;
            float[] buffer = NewBuffer(bar * 8f);

            int[] roots = { 40, 36, 43, 38, 40, 36, 43, 38 };
            int[][] chords =
            {
                new[] { 52, 55, 59 }, new[] { 52, 55, 59 }, new[] { 48, 52, 55 }, new[] { 48, 52, 55 },
                new[] { 55, 59, 62 }, new[] { 55, 59, 62 }, new[] { 50, 54, 57 }, new[] { 50, 54, 57 }
            };
            int[] arp = { 0, 1, 2, 1, 0, 1, 2, 1, 0, 1, 2, 1, 0, 1, 2, 2 };

            for (int b = 0; b < 8; b++)
            {
                float tb = b * bar;
                int[] chord = chords[b];
                int root = roots[b];

                for (int k = 0; k < 8; k++)
                {
                    float tk = tb + k * beat * 0.5f;
                    AddNote(buffer, tk, beat * 0.42f, root, 0.11f, Wave.Triangle, 0.004f, 0.06f);
                    AddNote(buffer, tk, beat * 0.42f, root, 0.08f, Wave.Sine, 0.004f, 0.06f);
                }

                for (int k = 0; k < 16; k++)
                {
                    int midi = chord[arp[k]] + 12;
                    AddNote(buffer, tb + k * beat * 0.25f, beat * 0.22f, midi, 0.032f, Wave.Square, 0.003f, 0.04f);
                }

                for (int k = 0; k < 4; k++)
                {
                    AddKick(buffer, tb + k * beat, 0.13f);
                    if (k == 1 || k == 3) AddSnare(buffer, tb + k * beat, 0.055f, 200 + b * 13 + k);
                    AddHat(buffer, tb + k * beat + beat * 0.5f, 0.022f, 300 + b * 11 + k);
                    AddHat(buffer, tb + k * beat, 0.012f, 400 + b * 7 + k);
                }

                if (b % 2 == 0)
                {
                    int[] lead = { chord[2] + 24, chord[1] + 24, chord[2] + 24, chord[0] + 24,
                        chord[2] + 24, chord[1] + 24, chord[2] + 24, chord[2] + 24 };
                    float[] positions = { 0f, 0.5f, 1f, 1.5f, 2f, 2.5f, 3f, 4f };
                    for (int m = 0; m < lead.Length; m++)
                    {
                        float duration = m == 7 ? beat * 3.2f : beat * 0.45f;
                        AddNote(buffer, tb + positions[m] * beat, duration, lead[m], 0.038f, Wave.Saw,
                            0.01f, m == 7 ? 0.3f : 0.08f);
                    }
                }
            }

            return buffer;
        }

        private static float[] BuildShopMusic()
        {
            const float bpm = 100f;
            float beat = 60f / bpm;
            float bar = beat * 4f;
            float[] buffer = NewBuffer(bar * 8f);

            int[] roots = { 36, 45, 41, 43 };
            int[][] chords =
            {
                new[] { 60, 64, 67, 71 }, new[] { 57, 60, 64, 67 }, new[] { 53, 57, 60, 64 }, new[] { 55, 59, 62, 65 }
            };
            int[] pluck = { 0, 1, 2, 3, 2, 1, 2, 3, 0, 1, 2, 3, 2, 1, 0, 1 };

            for (int c = 0; c < 4; c++)
            {
                float t0 = c * 2f * bar;
                for (int n = 0; n < 4; n++)
                    AddNote(buffer, t0, 2f * bar - 0.12f, chords[c][n], 0.04f, Wave.Triangle, 0.3f, 0.5f);

                for (int b = 0; b < 2; b++)
                {
                    float tb = t0 + b * bar;
                    AddNote(buffer, tb, bar * 0.9f, roots[c], 0.1f, Wave.Sine, 0.01f, 0.2f);
                    AddNote(buffer, tb + bar * 0.5f, bar * 0.4f, roots[c], 0.06f, Wave.Triangle, 0.01f, 0.15f);
                }

                for (int k = 0; k < 16; k++)
                {
                    float tk = t0 + k * beat * 0.5f;
                    int midi = chords[c][pluck[k]] + 12;
                    AddNote(buffer, tk, beat * 0.45f, midi, 0.05f, Wave.Sine, 0.005f, 0.12f);
                    AddNote(buffer, tk, beat * 0.35f, midi, 0.022f, Wave.Triangle, 0.004f, 0.08f);
                }

                for (int b = 0; b < 2; b++)
                {
                    float tb = t0 + b * bar;
                    AddKick(buffer, tb, 0.08f);
                    AddKick(buffer, tb + beat * 2f, 0.05f);
                    for (int k = 0; k < 4; k++)
                        AddHat(buffer, tb + (k + 0.5f) * beat, 0.015f, 500 + c * 9 + b * 3 + k);
                }

                AddNote(buffer, t0, bar * 1.5f, chords[c][3] + 24, 0.025f, Wave.Sine, 0.01f, 0.8f);
            }

            return buffer;
        }

        private static float[] BuildVictoryMusic()
        {
            float[] buffer = NewBuffer(8f);
            const float beat = 0.5f;

            // Chord stabs and bass.
            int[][] padChords =
            {
                new[] { 48, 52, 55, 60 }, new[] { 41, 53, 57, 60 }, new[] { 43, 55, 59, 62 },
                new[] { 36, 48, 52, 55, 60, 64 }
            };
            float[] padStart = { 0f, 2f, 3f, 4f };
            float[] padDur = { 1.9f, 1.0f, 1.0f, 3.4f };
            for (int c = 0; c < padChords.Length; c++)
            {
                for (int n = 0; n < padChords[c].Length; n++)
                    AddNote(buffer, padStart[c], padDur[c], padChords[c][n], 0.05f, Wave.Saw, 0.01f, 0.25f);
                AddNote(buffer, padStart[c], padDur[c], padChords[c][0] - 12, 0.13f, Wave.Sine, 0.01f, 0.3f);
            }

            // Melody (square + saw).
            int[] melodyMidi = { 67, 72, 76, 79, 76, 79, 84, 81, 77, 81, 84, 79, 83, 86, 84, 88 };
            float[] melodyStart = { 0f, 0.25f, 0.5f, 0.75f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 2.75f, 3.25f, 3.5f, 3.75f, 4f, 4.2f };
            float[] melodyDur = { 0.22f, 0.22f, 0.22f, 0.42f, 0.22f, 0.22f, 0.42f, 0.22f, 0.22f, 0.22f, 0.42f, 0.22f, 0.22f, 0.42f, 1.6f, 1.4f };
            for (int m = 0; m < melodyMidi.Length; m++)
            {
                AddNote(buffer, melodyStart[m], melodyDur[m], melodyMidi[m], 0.085f, Wave.Square, 0.006f, 0.09f);
                AddNote(buffer, melodyStart[m], melodyDur[m], melodyMidi[m], 0.045f, Wave.Saw, 0.006f, 0.09f);
            }

            // Final arpeggio run.
            int[] run = { 72, 76, 79, 84, 88, 91, 96 };
            for (int r = 0; r < run.Length; r++)
                AddNote(buffer, 4.1f + r * 0.09f, 0.25f, run[r], 0.055f, Wave.Triangle, 0.005f, 0.12f);

            // Percussion.
            for (int k = 0; k < 4; k++)
            {
                AddKick(buffer, k * beat, 0.13f);
                AddKick(buffer, 2f + k * beat, 0.12f);
            }
            AddSnare(buffer, 2f, 0.07f, 77);
            AddSnare(buffer, 3f, 0.07f, 78);
            AddSnare(buffer, 4f, 0.09f, 79);
            AddNoise(buffer, 0f, 0.45f, 0.2f, 0.9f, 0.002f, 0.4f, 55);
            AddNoise(buffer, 4f, 0.7f, 0.24f, 0.85f, 0.002f, 0.6f, 56);
            AddTone(buffer, 4f, 0.9f, 120f, 38f, 0.3f, Wave.Sine, 0.002f, 0.5f);

            return buffer;
        }

        private static float[] BuildDefeatMusic()
        {
            const float bpm = 90f;
            float beat = 60f / bpm;
            float bar = beat * 4f;
            float[] buffer = NewBuffer(bar * 4f + 0.3f);

            int[] roots = { 45, 41, 38, 40 };
            int[][] chords =
            {
                new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 50, 53, 57 }, new[] { 52, 56, 59 }
            };
            // A slow descending lead, two notes per bar, then a held final E.
            int[][] lead =
            {
                new[] { 76, 72 }, new[] { 72, 69 }, new[] { 69, 65 }, new[] { 64, 64 }
            };

            for (int c = 0; c < 4; c++)
            {
                float t0 = c * bar;
                for (int n = 0; n < 3; n++)
                {
                    AddNote(buffer, t0, bar - 0.08f, chords[c][n], 0.055f, Wave.Triangle, 0.25f, 0.5f);
                    AddNote(buffer, t0, bar - 0.08f, chords[c][n] - 12, 0.03f, Wave.Sine, 0.3f, 0.5f);
                }

                AddNote(buffer, t0, bar * 0.86f, roots[c], 0.12f, Wave.Sine, 0.02f, 0.35f);
                AddNote(buffer, t0, bar * 0.86f, roots[c] - 12, 0.08f, Wave.Triangle, 0.05f, 0.4f);
                AddKick(buffer, t0, 0.07f);

                AddNote(buffer, t0 + 0.02f, bar * 0.4f, lead[c][0], 0.04f, Wave.Saw, 0.04f, 0.2f);
                AddNote(buffer, t0 + 0.02f, bar * 0.4f, lead[c][0], 0.028f, Wave.Sine, 0.04f, 0.2f);
                AddNote(buffer, t0 + bar * 0.52f, bar * 0.42f, lead[c][1], 0.04f, Wave.Saw, 0.04f, 0.25f);
                AddNote(buffer, t0 + bar * 0.52f, bar * 0.42f, lead[c][1], 0.028f, Wave.Sine, 0.04f, 0.25f);
            }

            // Deep closing hit.
            AddTone(buffer, bar * 4f, 0.6f, 90f, 35f, 0.35f, Wave.Sine, 0.002f, 0.45f);
            return buffer;
        }

        // ============================================================
        //  Sound effects
        // ============================================================
        private static void GenerateSfx(List<string> written, bool force)
        {
            const float sfxPeak = 0.9f;

            // ---- Player ----
            WriteClip(PlayerRoot + "/sfx_player_ignition.wav", BuildIgnition(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_thrust_loop.wav", BuildThrustLoop(), 0.62f, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_shutdown.wav", BuildShutdown(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_launch.wav", BuildLaunch(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_landing.wav", BuildLanding(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_refuel.wav", BuildRefuel(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_damage.wav", BuildDamage(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_death.wav", BuildDeath(), sfxPeak, 0f, force, written);
            WriteClip(PlayerRoot + "/sfx_player_respawn.wav", BuildRespawn(), sfxPeak, 0f, force, written);

            // ---- Pickups and events ----
            WriteClip(EventsRoot + "/sfx_coin_pickup.wav", BuildCoin(), 0.8f, 0f, force, written);
            WriteClip(EventsRoot + "/sfx_beacon_activate.wav", BuildBeacon(), sfxPeak, 0f, force, written);
            WriteClip(EventsRoot + "/sfx_level_complete.wav", BuildLevelComplete(), sfxPeak, 0f, force, written);
            WriteClip(EventsRoot + "/sfx_level_failure.wav", BuildLevelFailure(), sfxPeak, 0f, force, written);

            // ---- Hazards and enemies ----
            WriteClip(WorldRoot + "/sfx_asteroid_collision.wav", BuildAsteroidCollision(), sfxPeak, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_mine_explosion.wav", BuildMineExplosion(), 0.95f, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_turret_fire.wav", BuildTurretFire(), 0.8f, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_projectile_impact.wav", BuildProjectileImpact(), 0.8f, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_drone_attack.wav", BuildDroneAttack(), 0.85f, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_player_collision.wav", BuildPlayerCollision(), 0.85f, 0f, force, written);
            WriteClip(WorldRoot + "/sfx_enemy_destroyed.wav", BuildEnemyDestroyed(), 0.9f, 0f, force, written);

            // ---- UI ----
            WriteClip(UiRoot + "/sfx_ui_click.wav", BuildUiClick(), 0.65f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_hover.wav", BuildUiHover(), 0.45f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_pause.wav", BuildUiPause(), 0.7f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_resume.wav", BuildUiResume(), 0.7f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_purchase.wav", BuildUiPurchase(), 0.8f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_insufficient.wav", BuildUiInsufficient(), 0.75f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_unlock.wav", BuildUiUnlock(), 0.82f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_level_select.wav", BuildUiLevelSelect(), 0.7f, 0f, force, written);
            WriteClip(UiRoot + "/sfx_ui_locked.wav", BuildUiLocked(), 0.7f, 0f, force, written);
        }

        private static float[] BuildIgnition()
        {
            float[] b = NewBuffer(0.36f);
            AddTone(b, 0f, 0.3f, 170f, 540f, 0.4f, Wave.Saw, 0.01f, 0.12f);
            AddTone(b, 0f, 0.08f, 900f, 500f, 0.2f, Wave.Square, 0.002f, 0.05f);
            AddNoise(b, 0f, 0.32f, 0.45f, 0.22f, 0.03f, 0.18f, 101);
            return b;
        }

        private static float[] BuildThrustLoop()
        {
            // Seamless 1 s loop: filtered noise crossfaded end-to-start plus whole-cycle hum partials.
            const float seconds = 1.0f;
            int n = Mathf.RoundToInt(SR * seconds);
            int fade = SR / 20; // 50 ms
            float[] raw = new float[n + fade];
            System.Random rng = new System.Random(9001);
            float lp = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (white - lp) * 0.22f;
                raw[i] = lp * 1.6f;
            }

            float[] result = new float[n];
            for (int i = 0; i < n; i++) result[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                result[i] = raw[i] * k + raw[n + i] * (1f - k);
            }

            for (int i = 0; i < n; i++)
            {
                double tt = i / (double)SR;
                float hum = (float)(Math.Sin(2.0 * Math.PI * 82.0 * tt) * 0.22 +
                                    Math.Sin(2.0 * Math.PI * 123.0 * tt) * 0.12 +
                                    Math.Sin(2.0 * Math.PI * 164.0 * tt) * 0.08);
                double flutter = 0.86 + 0.14 * Math.Sin(2.0 * Math.PI * 14.0 * tt);
                result[i] += hum * (float)flutter;
            }
            return result;
        }

        private static float[] BuildShutdown()
        {
            float[] b = NewBuffer(0.32f);
            AddTone(b, 0f, 0.28f, 430f, 110f, 0.38f, Wave.Saw, 0.004f, 0.16f);
            AddNoise(b, 0f, 0.25f, 0.3f, 0.2f, 0.004f, 0.18f, 102);
            return b;
        }

        private static float[] BuildLaunch()
        {
            float[] b = NewBuffer(0.62f);
            AddTone(b, 0f, 0.42f, 150f, 720f, 0.32f, Wave.Triangle, 0.01f, 0.15f);
            AddTone(b, 0f, 0.45f, 300f, 1440f, 0.16f, Wave.Saw, 0.01f, 0.18f);
            AddNoise(b, 0f, 0.5f, 0.34f, 0.3f, 0.08f, 0.25f, 103);
            AddTone(b, 0.44f, 0.16f, 1320f, 1320f, 0.18f, Wave.Sine, 0.004f, 0.1f);
            return b;
        }

        private static float[] BuildLanding()
        {
            float[] b = NewBuffer(0.26f);
            AddTone(b, 0f, 0.2f, 125f, 45f, 0.7f, Wave.Sine, 0.002f, 0.14f);
            AddNoise(b, 0f, 0.13f, 0.42f, 0.3f, 0.001f, 0.1f, 104);
            AddTone(b, 0f, 0.06f, 320f, 180f, 0.12f, Wave.Triangle, 0.001f, 0.04f);
            return b;
        }

        private static float[] BuildRefuel()
        {
            float[] b = NewBuffer(0.52f);
            int[] notes = { 79, 83, 86, 91 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.09f;
                AddNote(b, t, 0.16f, notes[i], 0.24f, Wave.Sine, 0.004f, 0.1f);
                AddNote(b, t, 0.12f, notes[i], 0.1f, Wave.Triangle, 0.004f, 0.08f);
            }
            AddNoise(b, 0.1f, 0.38f, 0.08f, 0.9f, 0.05f, 0.2f, 105);
            return b;
        }

        private static float[] BuildDamage()
        {
            float[] b = NewBuffer(0.32f);
            AddTone(b, 0f, 0.22f, 230f, 85f, 0.38f, Wave.Square, 0.002f, 0.1f);
            AddNoise(b, 0f, 0.16f, 0.38f, 0.55f, 0.001f, 0.12f, 106);
            AddTone(b, 0f, 0.14f, 120f, 60f, 0.3f, Wave.Sine, 0.002f, 0.08f);
            return b;
        }

        private static float[] BuildDeath()
        {
            float[] b = NewBuffer(1.05f);
            AddTone(b, 0f, 0.85f, 440f, 55f, 0.34f, Wave.Saw, 0.005f, 0.3f);
            AddTone(b, 0f, 0.7f, 90f, 30f, 0.55f, Wave.Sine, 0.002f, 0.35f);
            AddNoise(b, 0f, 0.65f, 0.55f, 0.14f, 0.002f, 0.5f, 107);
            AddNoise(b, 0f, 0.2f, 0.25f, 0.8f, 0.001f, 0.18f, 108);
            return b;
        }

        private static float[] BuildRespawn()
        {
            float[] b = NewBuffer(0.62f);
            int[] notes = { 67, 72, 76, 79, 84 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.08f;
                AddNote(b, t, 0.2f, notes[i], 0.22f, Wave.Sine, 0.004f, 0.14f);
                AddNote(b, t, 0.12f, notes[i], 0.09f, Wave.Triangle, 0.004f, 0.08f);
            }
            AddNoise(b, 0f, 0.5f, 0.09f, 0.9f, 0.15f, 0.25f, 109);
            return b;
        }

        private static float[] BuildCoin()
        {
            float[] b = NewBuffer(0.2f);
            AddNote(b, 0f, 0.07f, 83, 0.26f, Wave.Square, 0.002f, 0.03f);
            AddNote(b, 0.06f, 0.13f, 88, 0.26f, Wave.Square, 0.002f, 0.1f);
            AddNote(b, 0.06f, 0.13f, 76, 0.12f, Wave.Sine, 0.002f, 0.1f);
            return b;
        }

        private static float[] BuildBeacon()
        {
            float[] b = NewBuffer(1.05f);
            int[] chord = { 69, 73, 76, 81, 85 };
            for (int i = 0; i < chord.Length; i++)
            {
                float t = i * 0.09f;
                AddNote(b, t, 0.7f, chord[i], 0.17f, Wave.Triangle, 0.01f, 0.45f);
                AddNote(b, t, 0.6f, chord[i], 0.08f, Wave.Sine, 0.01f, 0.4f);
            }
            AddTone(b, 0f, 0.8f, 320f, 1280f, 0.13f, Wave.Sine, 0.05f, 0.5f);
            AddNoise(b, 0.1f, 0.8f, 0.08f, 0.9f, 0.2f, 0.5f, 110);
            return b;
        }

        private static float[] BuildLevelComplete()
        {
            float[] b = NewBuffer(1.45f);
            int[] notes = { 72, 76, 79, 84, 88, 91 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.105f;
                float dur = i == notes.Length - 1 ? 0.62f : 0.16f;
                AddNote(b, t, dur, notes[i], 0.22f, Wave.Square, 0.004f, i == notes.Length - 1 ? 0.35f : 0.06f);
                AddNote(b, t, dur, notes[i], 0.11f, Wave.Triangle, 0.004f, i == notes.Length - 1 ? 0.35f : 0.06f);
            }
            AddNote(b, 0.52f, 0.8f, 48, 0.22f, Wave.Sine, 0.01f, 0.5f);
            AddNote(b, 0.52f, 0.8f, 60, 0.1f, Wave.Triangle, 0.01f, 0.5f);
            AddNoise(b, 0.52f, 0.6f, 0.12f, 0.9f, 0.05f, 0.45f, 111);
            return b;
        }

        private static float[] BuildLevelFailure()
        {
            float[] b = NewBuffer(1.3f);
            int[] notes = { 76, 72, 69, 65, 62 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.17f;
                float dur = i == notes.Length - 1 ? 0.5f : 0.22f;
                AddNote(b, t, dur, notes[i], 0.2f, Wave.Saw, 0.01f, i == notes.Length - 1 ? 0.35f : 0.08f);
                AddNote(b, t, dur, notes[i], 0.12f, Wave.Sine, 0.01f, i == notes.Length - 1 ? 0.35f : 0.08f);
            }
            AddNote(b, 0.72f, 0.55f, 45, 0.24f, Wave.Sine, 0.02f, 0.4f);
            AddNote(b, 0.72f, 0.55f, 33, 0.16f, Wave.Triangle, 0.02f, 0.4f);
            return b;
        }

        private static float[] BuildAsteroidCollision()
        {
            float[] b = NewBuffer(0.42f);
            AddTone(b, 0f, 0.2f, 130f, 48f, 0.6f, Wave.Sine, 0.002f, 0.14f);
            AddNoise(b, 0f, 0.26f, 0.7f, 0.2f, 0.001f, 0.22f, 121);
            AddNoise(b, 0.02f, 0.32f, 0.3f, 0.55f, 0.002f, 0.28f, 122);
            AddTone(b, 0f, 0.12f, 420f, 160f, 0.18f, Wave.Square, 0.001f, 0.08f);
            return b;
        }

        private static float[] BuildMineExplosion()
        {
            float[] b = NewBuffer(0.85f);
            AddNoise(b, 0f, 0.7f, 0.85f, 0.14f, 0.001f, 0.6f, 131);
            AddTone(b, 0f, 0.6f, 105f, 30f, 0.65f, Wave.Sine, 0.002f, 0.45f);
            AddNoise(b, 0f, 0.22f, 0.45f, 0.8f, 0.001f, 0.2f, 132);
            AddTone(b, 0f, 0.16f, 260f, 70f, 0.3f, Wave.Saw, 0.001f, 0.1f);
            return b;
        }

        private static float[] BuildTurretFire()
        {
            float[] b = NewBuffer(0.22f);
            AddTone(b, 0f, 0.15f, 1600f, 320f, 0.3f, Wave.Square, 0.001f, 0.08f);
            AddTone(b, 0f, 0.16f, 900f, 200f, 0.24f, Wave.Sine, 0.001f, 0.1f);
            AddNoise(b, 0f, 0.07f, 0.2f, 0.8f, 0.001f, 0.05f, 141);
            return b;
        }

        private static float[] BuildProjectileImpact()
        {
            float[] b = NewBuffer(0.22f);
            AddNoise(b, 0f, 0.1f, 0.42f, 0.65f, 0.001f, 0.08f, 151);
            AddTone(b, 0f, 0.17f, 720f, 150f, 0.32f, Wave.Triangle, 0.001f, 0.1f);
            AddTone(b, 0f, 0.09f, 1100f, 500f, 0.16f, Wave.Square, 0.001f, 0.05f);
            return b;
        }

        private static float[] BuildDroneAttack()
        {
            float[] b = NewBuffer(0.38f);
            AddTone(b, 0f, 0.32f, 330f, 165f, 0.3f, Wave.Square, 0.004f, 0.1f);
            AddTone(b, 0f, 0.32f, 185f, 92f, 0.2f, Wave.Square, 0.004f, 0.1f);
            AddNoise(b, 0f, 0.3f, 0.2f, 0.35f, 0.01f, 0.15f, 161);
            AddTone(b, 0.05f, 0.14f, 740f, 320f, 0.14f, Wave.Saw, 0.003f, 0.08f);
            return b;
        }

        private static float[] BuildPlayerCollision()
        {
            float[] b = NewBuffer(0.26f);
            AddTone(b, 0f, 0.19f, 165f, 55f, 0.62f, Wave.Sine, 0.002f, 0.12f);
            AddNoise(b, 0f, 0.11f, 0.34f, 0.28f, 0.001f, 0.09f, 171);
            return b;
        }

        private static float[] BuildEnemyDestroyed()
        {
            float[] b = NewBuffer(0.55f);
            AddNoise(b, 0f, 0.45f, 0.65f, 0.22f, 0.001f, 0.38f, 181);
            AddTone(b, 0f, 0.32f, 410f, 80f, 0.28f, Wave.Square, 0.002f, 0.2f);
            AddTone(b, 0f, 0.3f, 95f, 35f, 0.45f, Wave.Sine, 0.002f, 0.2f);
            return b;
        }

        private static float[] BuildUiClick()
        {
            float[] b = NewBuffer(0.09f);
            AddTone(b, 0f, 0.035f, 1250f, 1250f, 0.26f, Wave.Square, 0.001f, 0.02f);
            AddTone(b, 0.025f, 0.05f, 920f, 920f, 0.2f, Wave.Square, 0.001f, 0.035f);
            return b;
        }

        private static float[] BuildUiHover()
        {
            float[] b = NewBuffer(0.06f);
            AddTone(b, 0f, 0.045f, 1500f, 1600f, 0.2f, Wave.Sine, 0.004f, 0.03f);
            return b;
        }

        private static float[] BuildUiPause()
        {
            float[] b = NewBuffer(0.22f);
            AddTone(b, 0f, 0.09f, 660f, 660f, 0.24f, Wave.Sine, 0.003f, 0.04f);
            AddTone(b, 0.08f, 0.12f, 440f, 440f, 0.24f, Wave.Sine, 0.003f, 0.07f);
            return b;
        }

        private static float[] BuildUiResume()
        {
            float[] b = NewBuffer(0.22f);
            AddTone(b, 0f, 0.09f, 440f, 440f, 0.24f, Wave.Sine, 0.003f, 0.04f);
            AddTone(b, 0.08f, 0.12f, 660f, 660f, 0.24f, Wave.Sine, 0.003f, 0.07f);
            return b;
        }

        private static float[] BuildUiPurchase()
        {
            float[] b = NewBuffer(0.52f);
            int[] notes = { 79, 83, 86, 91 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.075f;
                float dur = i == notes.Length - 1 ? 0.28f : 0.12f;
                AddNote(b, t, dur, notes[i], 0.2f, Wave.Triangle, 0.003f, 0.1f);
                AddNote(b, t, dur, notes[i], 0.1f, Wave.Sine, 0.003f, 0.1f);
            }
            return b;
        }

        private static float[] BuildUiInsufficient()
        {
            float[] b = NewBuffer(0.32f);
            AddTone(b, 0f, 0.1f, 185f, 185f, 0.26f, Wave.Square, 0.004f, 0.03f);
            AddTone(b, 0.11f, 0.15f, 140f, 140f, 0.26f, Wave.Square, 0.004f, 0.07f);
            AddTone(b, 0f, 0.26f, 92f, 92f, 0.16f, Wave.Triangle, 0.004f, 0.1f);
            return b;
        }

        private static float[] BuildUiUnlock()
        {
            float[] b = NewBuffer(0.74f);
            int[] notes = { 72, 76, 79, 84 };
            for (int i = 0; i < notes.Length; i++)
            {
                float t = i * 0.09f;
                float dur = i == notes.Length - 1 ? 0.42f : 0.14f;
                AddNote(b, t, dur, notes[i], 0.2f, Wave.Triangle, 0.003f, 0.1f);
                AddNote(b, t, dur, notes[i], 0.1f, Wave.Square, 0.003f, 0.1f);
            }
            AddNoise(b, 0.05f, 0.55f, 0.07f, 0.9f, 0.1f, 0.4f, 191);
            return b;
        }

        private static float[] BuildUiLevelSelect()
        {
            float[] b = NewBuffer(0.22f);
            AddTone(b, 0f, 0.13f, 700f, 1150f, 0.25f, Wave.Sine, 0.004f, 0.07f);
            AddTone(b, 0f, 0.05f, 1300f, 1300f, 0.12f, Wave.Square, 0.001f, 0.03f);
            return b;
        }

        private static float[] BuildUiLocked()
        {
            float[] b = NewBuffer(0.28f);
            AddTone(b, 0f, 0.08f, 210f, 190f, 0.4f, Wave.Sine, 0.002f, 0.05f);
            AddTone(b, 0.09f, 0.1f, 160f, 140f, 0.36f, Wave.Sine, 0.002f, 0.07f);
            AddNoise(b, 0f, 0.06f, 0.2f, 0.3f, 0.001f, 0.05f, 201);
            return b;
        }

        // ============================================================
        //  AudioMixer (Master > Music, SFX) with exposed volumes
        // ============================================================
        private static void EnsureMixer()
        {
            if (!File.Exists(MixerPath)) BuildMixerViaApi();
            if (MixerIsValid()) return;

            // Groups exist but the exposed volume parameters were not written (or the file was
            // re-imported with defaults): patch the YAML, re-import and verify.
            PatchMixerYaml();
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!MixerIsValid())
                Debug.LogError("[AudioAssetGenerator] AudioMixer at " + MixerPath + " is missing exposed parameters after generation.");
        }

        private static bool MixerIsValid()
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);
            if (mixer == null) return false;
            float unused;
            if (!mixer.GetFloat("MasterVolume", out unused)) return false;
            if (!mixer.GetFloat("MusicVolume", out unused)) return false;
            if (!mixer.GetFloat("SfxVolume", out unused)) return false;
            return mixer.FindMatchingGroups("Music").Length > 0 && mixer.FindMatchingGroups("SFX").Length > 0;
        }

        private static void BuildMixerViaApi()
        {
            Assembly asm = typeof(Editor).Assembly;
            Type controllerType = asm.GetType("UnityEditor.Audio.AudioMixerController");
            if (controllerType == null)
            {
                Debug.LogError("[AudioAssetGenerator] UnityEditor.Audio.AudioMixerController not found; cannot create mixer.");
                return;
            }

            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
            MethodInfo create = controllerType.GetMethod("CreateMixerControllerAtPath", flags);
            object controller = create.Invoke(null, new object[] { MixerPath });

            MethodInfo createGroup = controllerType.GetMethod("CreateNewGroup", flags);
            MethodInfo addChild = controllerType.GetMethod("AddChildToParent", flags);
            PropertyInfo masterProp = controllerType.GetProperty("masterGroup", flags);

            object master = masterProp.GetValue(controller);
            object music = createGroup.Invoke(controller, new object[] { "Music", false });
            object sfx = createGroup.Invoke(controller, new object[] { "SFX", false });
            addChild.Invoke(controller, new[] { music, master });
            addChild.Invoke(controller, new[] { sfx, master });

            EditorUtility.SetDirty((UnityEngine.Object)controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[AudioAssetGenerator] Created AudioMixer with groups Master > Music, SFX.");
        }

        private static void PatchMixerYaml()
        {
            if (!File.Exists(MixerPath))
            {
                Debug.LogError("[AudioAssetGenerator] Mixer file was not created at " + MixerPath);
                return;
            }

            string text = File.ReadAllText(MixerPath);
            string nl = text.Contains("\r\n") ? "\r\n" : "\n";

            string masterVol = FindGroupProperty(text, "Master", "m_Volume");
            string musicVol = FindGroupProperty(text, "Music", "m_Volume");
            string sfxVol = FindGroupProperty(text, "SFX", "m_Volume");
            string masterId = FindGroupProperty(text, "Master", "m_GroupID");
            string musicId = FindGroupProperty(text, "Music", "m_GroupID");
            string sfxId = FindGroupProperty(text, "SFX", "m_GroupID");

            if (masterVol == null || musicVol == null || sfxVol == null)
            {
                Debug.LogError("[AudioAssetGenerator] Could not find mixer group volume GUIDs in YAML. Groups missing?");
                return;
            }

            string exposed =
                "m_ExposedParameters:" + nl +
                "  - guid: " + masterVol + nl +
                "    name: MasterVolume" + nl +
                "  - guid: " + musicVol + nl +
                "    name: MusicVolume" + nl +
                "  - guid: " + sfxVol + nl +
                "    name: SfxVolume";
            text = text.Replace("m_ExposedParameters: []", exposed);

            string floats =
                "m_FloatValues:" + nl +
                "    " + masterVol + ": 0" + nl +
                "    " + musicVol + ": -6" + nl +
                "    " + sfxVol + ": -3";
            text = text.Replace("m_FloatValues: {}", floats);

            if (masterId != null && musicId != null && sfxId != null)
            {
                string views =
                    "m_AudioMixerGroupViews:" + nl +
                    "  - guids:" + nl +
                    "    - " + masterId + nl +
                    "    - " + musicId + nl +
                    "    - " + sfxId + nl +
                    "    name: View";
                text = text.Replace("m_AudioMixerGroupViews: []", views);
            }

            File.WriteAllText(MixerPath, text);
            AssetDatabase.ImportAsset(MixerPath, ImportAssetOptions.ForceUpdate);
        }

        private static string FindGroupProperty(string yaml, string groupName, string property)
        {
            MatchCollection blocks = Regex.Matches(yaml,
                "AudioMixerGroupController:\\r?\\n(?<body>(?:[ \\t]+.*(?:\\r?\\n|$))*)");
            for (int b = 0; b < blocks.Count; b++)
            {
                string body = blocks[b].Groups["body"].Value;
                Match name = Regex.Match(body, "^[ \\t]*m_Name:[ \\t]*(?<v>.*?)[ \\t]*\\r?$", RegexOptions.Multiline);
                if (!name.Success || name.Groups["v"].Value != groupName) continue;

                Match value = Regex.Match(body, "^[ \\t]*" + Regex.Escape(property) + ":[ \\t]*(?<v>\\S+)[ \\t]*\\r?$",
                    RegexOptions.Multiline);
                if (value.Success) return value.Groups["v"].Value;
            }
            return null;
        }

        // ============================================================
        //  AudioLibrary asset
        // ============================================================
        private static void BuildLibrary()
        {
            AudioLibrary library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }

            library.mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(MixerPath);

            library.menuMusic = LoadClip(MusicRoot + "/music_menu.wav");
            library.gameplayMusic = LoadClip(MusicRoot + "/music_gameplay.wav");
            library.shopMusic = LoadClip(MusicRoot + "/music_shop.wav");
            library.victoryMusic = LoadClip(MusicRoot + "/music_victory.wav");
            library.defeatMusic = LoadClip(MusicRoot + "/music_defeat.wav");

            library.playerIgnition = LoadClip(PlayerRoot + "/sfx_player_ignition.wav");
            library.playerThrustLoop = LoadClip(PlayerRoot + "/sfx_player_thrust_loop.wav");
            library.playerShutdown = LoadClip(PlayerRoot + "/sfx_player_shutdown.wav");
            library.playerLaunch = LoadClip(PlayerRoot + "/sfx_player_launch.wav");
            library.playerLanding = LoadClip(PlayerRoot + "/sfx_player_landing.wav");
            library.playerRefuel = LoadClip(PlayerRoot + "/sfx_player_refuel.wav");
            library.playerDamage = LoadClip(PlayerRoot + "/sfx_player_damage.wav");
            library.playerDeath = LoadClip(PlayerRoot + "/sfx_player_death.wav");
            library.playerRespawn = LoadClip(PlayerRoot + "/sfx_player_respawn.wav");

            library.coinPickup = LoadClip(EventsRoot + "/sfx_coin_pickup.wav");
            library.beaconActivate = LoadClip(EventsRoot + "/sfx_beacon_activate.wav");
            library.levelComplete = LoadClip(EventsRoot + "/sfx_level_complete.wav");
            library.levelFailure = LoadClip(EventsRoot + "/sfx_level_failure.wav");

            library.asteroidCollision = LoadClip(WorldRoot + "/sfx_asteroid_collision.wav");
            library.mineExplosion = LoadClip(WorldRoot + "/sfx_mine_explosion.wav");
            library.turretFire = LoadClip(WorldRoot + "/sfx_turret_fire.wav");
            library.projectileImpact = LoadClip(WorldRoot + "/sfx_projectile_impact.wav");
            library.droneAttack = LoadClip(WorldRoot + "/sfx_drone_attack.wav");
            library.playerCollision = LoadClip(WorldRoot + "/sfx_player_collision.wav");
            library.enemyDestroyed = LoadClip(WorldRoot + "/sfx_enemy_destroyed.wav");

            library.uiClick = LoadClip(UiRoot + "/sfx_ui_click.wav");
            library.uiHover = LoadClip(UiRoot + "/sfx_ui_hover.wav");
            library.uiPause = LoadClip(UiRoot + "/sfx_ui_pause.wav");
            library.uiResume = LoadClip(UiRoot + "/sfx_ui_resume.wav");
            library.uiPurchase = LoadClip(UiRoot + "/sfx_ui_purchase.wav");
            library.uiInsufficient = LoadClip(UiRoot + "/sfx_ui_insufficient.wav");
            library.uiUnlock = LoadClip(UiRoot + "/sfx_ui_unlock.wav");
            library.uiLevelSelect = LoadClip(UiRoot + "/sfx_ui_level_select.wav");
            library.uiLocked = LoadClip(UiRoot + "/sfx_ui_locked.wav");

            EditorUtility.SetDirty(library);
        }

        private static AudioClip LoadClip(string path)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) Debug.LogWarning("[AudioAssetGenerator] Missing clip at " + path);
            return clip;
        }
    }
}
