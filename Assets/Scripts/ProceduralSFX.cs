using System;
using UnityEngine;

namespace MinatoTag
{
    public class ProceduralSFX : MonoBehaviour
    {
        public static ProceduralSFX Instance { get; private set; }

        private AudioSource _source;
        private AudioClip _jumpClip;
        private AudioClip _superJumpClip;
        private AudioClip _dashClip;
        private AudioClip _flyStartClip;
        private AudioClip _flyEndClip;
        private AudioClip _mountClip;
        private AudioClip _exitClip;
        private AudioClip _alertClip;
        private AudioClip _winClip;
        private AudioClip _caughtClip;
        private float _lastAlertTime = -10f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            _source = gameObject.GetComponent<AudioSource>();
            if (_source == null) _source = gameObject.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            _source.spatialBlend = 0f;

            try
            {
                _jumpClip = BuildChirp("SFX_Jump", 0.14f, 260f, 520f, 0.25f);
                _superJumpClip = BuildSuperJump("SFX_SuperJump", 0.55f);
                _dashClip = BuildChirp("SFX_Dash", 0.16f, 680f, 290f, 0.28f);
                _flyStartClip = BuildArpeggio("SFX_FlyStart", new float[] { 440f, 587.33f, 783.99f, 987.77f }, 0.34f);
                _flyEndClip = BuildTwoTone("SFX_FlyEnd", 587.33f, 392f, 0.20f);
                _mountClip = BuildTwoTone("SFX_Mount", 440f, 660f, 0.18f);
                _exitClip = BuildTwoTone("SFX_Exit", 520f, 330f, 0.16f);
                _alertClip = BuildChirp("SFX_Alert", 0.10f, 880f, 760f, 0.16f);
                _winClip = BuildArpeggio("SFX_Win", new float[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.55f);
                _caughtClip = BuildChirp("SFX_Caught", 0.45f, 220f, 95f, 0.35f);
            }
            catch (Exception)
            {
                // Safe fallback on environments where audio clip generation is restricted
            }
        }

        public void PlayJump() { Play(_jumpClip, 0.65f); }
        public void PlaySuperJump() { Play(_superJumpClip, 0.85f); }
        public void PlayDash() { Play(_dashClip, 0.72f); }
        public void PlayFlyStart() { Play(_flyStartClip, 0.78f); }
        public void PlayFlyEnd() { Play(_flyEndClip, 0.55f); }
        public void PlayMount() { Play(_mountClip, 0.7f); }
        public void PlayExit() { Play(_exitClip, 0.65f); }
        public void PlayWin() { Play(_winClip, 0.8f); }
        public void PlayCaught() { Play(_caughtClip, 0.8f); }

        public void PlayOniAlert()
        {
            if (Time.unscaledTime - _lastAlertTime < 0.85f) return;
            _lastAlertTime = Time.unscaledTime;
            Play(_alertClip, 0.35f);
        }

        private void Play(AudioClip clip, float volume)
        {
            if (_source != null && clip != null)
            {
                _source.PlayOneShot(clip, volume);
            }
        }

        private static AudioClip BuildChirp(string clipName, float duration, float f0, float f1, float amp)
        {
            const int sr = 22050;
            int n = Mathf.Max(64, Mathf.RoundToInt(sr * duration));
            float[] samples = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(f0, f1, t);
                phase += 2f * Mathf.PI * freq / sr;
                float env = (1f - t) * Mathf.Clamp01(t * 20f);
                samples[i] = Mathf.Sin(phase) * env * amp;
            }
            AudioClip clip = AudioClip.Create(clipName, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildSuperJump(string clipName, float duration)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * duration);
            float[] samples = new float[n];
            float phase = 0f;
            System.Random rng = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = Mathf.Lerp(140f, 780f, t * t);
                phase += 2f * Mathf.PI * freq / sr;
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 1.1f)) * (1f - t * 0.4f);
                float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.14f * (1f - t);
                samples[i] = (Mathf.Sin(phase) * 0.28f + noise) * env;
            }
            AudioClip clip = AudioClip.Create(clipName, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildTwoTone(string clipName, float f0, float f1, float duration)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * duration);
            float[] samples = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float freq = t < 0.45f ? f0 : f1;
                phase += 2f * Mathf.PI * freq / sr;
                float env = 1f - t;
                samples[i] = Mathf.Sin(phase) * env * 0.25f;
            }
            AudioClip clip = AudioClip.Create(clipName, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private static AudioClip BuildArpeggio(string clipName, float[] notes, float duration)
        {
            const int sr = 22050;
            int n = Mathf.RoundToInt(sr * duration);
            float[] samples = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                int idx = Mathf.Min(notes.Length - 1, Mathf.FloorToInt(t * notes.Length));
                phase += 2f * Mathf.PI * notes[idx] / sr;
                float env = (1f - t * 0.7f);
                samples[i] = Mathf.Sin(phase) * env * 0.28f;
            }
            AudioClip clip = AudioClip.Create(clipName, n, 1, sr, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
