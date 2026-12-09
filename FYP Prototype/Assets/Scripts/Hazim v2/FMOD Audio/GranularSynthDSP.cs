using System;
using UnityEngine;

public class GranularSynthDSP : MonoBehaviour
{
    internal sealed class DSPParams
    {
        public readonly float grainDensity;
        public readonly float grainDurationMs;
        public readonly float playbackRate;
        public readonly float lowPassCutoffHz;
        public readonly float outputGain;
        public readonly int materialID;

        public DSPParams(float density, float durMs, float rate, float cutoff, float gain, int matID)
        {
            grainDensity = density;
            grainDurationMs = durMs;
            playbackRate = rate;
            lowPassCutoffHz = cutoff;
            outputGain = gain;
            materialID = matID;
        }
    }

    [Header("Sample Source")]
    [Tooltip("Base audio clip for granular synthesis. Must have Load Type = Decompress On Load.")]
    [SerializeField] private AudioClip sourceClip;

    [Header("Real-time Parameters (driven by gameplay scripts)")]
    [Range(1f, 500f)] [SerializeField] private float grainDensity = 50f;
    [Range(1f, 200f)] [SerializeField] private float grainDurationMs = 20f;
    [Range(0.1f, 3f)] [SerializeField] private float playbackRate = 1f;
    [Range(100f, 20000f)] [SerializeField] private float lowPassCutoffHz = 8000f;
    [Range(0f, 1f)] [SerializeField] private float outputGain = 0.8f;
    [Range(0.1f, 1.0f)] [SerializeField] private float safePeakCeiling = 0.85f;

    [Header("Internal State")]
    [SerializeField] private bool isActive = false;

    private AudioSource _audioSource;
    private float[] _sampleBuffer;
    private int _sampleRate;
    private int _bufferLength;

    private volatile DSPParams _currentParams;
    private DSPParams _nextParams;

    private uint _randomSeed;
    private float[] _hannWindow;
    private int _maxGrainSamples;

    private struct GrainVoice
    {
        public bool active;
        public int startOffset;
        public float phase;
        public float phaseInc;
        public int lengthSamples;
        public float amplitude;
    }
    private const int MaxVoices = 32;
    private GrainVoice[] _voices;

    private float _lpStateL;
    private float _lpStateR;
    private float _targetGain;
    private float _currentGain;
    private int _materialID;
    private const float GainRampSpeed = 50f;

    private static readonly System.Collections.Generic.List<GranularSynthDSP> _instances = new System.Collections.Generic.List<GranularSynthDSP>();

    public bool IsActive
    {
        get => isActive;
        set
        {
            isActive = value;
            _targetGain = value ? 1f : 0f;
            if (value) AudioManager.Instance?.EnsureActiveAudioListener();
        }
    }

    public float GrainDensity
    {
        get => grainDensity;
        set => grainDensity = Mathf.Clamp(value, 1f, 500f);
    }

    public float GrainDurationMs
    {
        get => grainDurationMs;
        set => grainDurationMs = Mathf.Clamp(value, 1f, 200f);
    }

    public float PlaybackRate
    {
        get => playbackRate;
        set => playbackRate = Mathf.Clamp(value, 0.1f, 3f);
    }

    public float LowPassCutoffHz
    {
        get => lowPassCutoffHz;
        set => lowPassCutoffHz = Mathf.Clamp(value, 100f, 20000f);
    }

    public float OutputGain
    {
        get => outputGain;
        set => outputGain = Mathf.Clamp(value, 0f, 1f);
    }

    public AudioClip SourceClip
    {
        get => sourceClip;
        set
        {
            sourceClip = value;
            if (value != null) LoadSampleBuffer(value);
        }
    }

    private void Awake()
    {
        _audioSource = gameObject.AddComponent<AudioSource>();
        _instances.Add(this);

        _randomSeed = (uint)(GetInstanceID() ^ Environment.TickCount);
        _voices = new GrainVoice[MaxVoices];

        var silentClip = AudioClip.Create("GranularSilentTrigger", 1, 1, 48000, false);
        silentClip.SetData(new float[1] { 0f }, 0);

        _audioSource.clip = silentClip;
        _audioSource.loop = true;
        _audioSource.playOnAwake = true;
        _audioSource.volume = 1f;
        _audioSource.spatialBlend = 0f;
        _audioSource.Play();

        if (sourceClip != null)
        {
            LoadSampleBuffer(sourceClip);
        }

        _currentParams = new DSPParams(grainDensity, grainDurationMs, playbackRate, lowPassCutoffHz, outputGain, 0);
        _nextParams = _currentParams;
        _targetGain = isActive ? 1f : 0f;
        _currentGain = _targetGain;
    }

    private void OnDisable()
    {
        ForceDeactivate();
    }

    private void OnDestroy()
    {
        _instances.Remove(this);
    }

    private void Update()
    {
        var newParams = new DSPParams(grainDensity, grainDurationMs, playbackRate, lowPassCutoffHz, outputGain, _materialID);
        System.Threading.Interlocked.Exchange(ref _currentParams, newParams);

        if (_currentGain != _targetGain)
        {
            float step = GainRampSpeed * Time.unscaledDeltaTime;
            if (_currentGain < _targetGain)
            {
                _currentGain = Math.Min(_currentGain + step, _targetGain);
            }
            else
            {
                _currentGain = Math.Max(_currentGain - step, _targetGain);
            }
        }
    }

    public void SetParams(float density, float durMs, float rate, float cutoff, float gain, int matID)
    {
        grainDensity = Mathf.Clamp(density, 1f, 500f);
        grainDurationMs = Mathf.Clamp(durMs, 1f, 200f);
        playbackRate = Mathf.Clamp(rate, 0.1f, 3f);
        lowPassCutoffHz = Mathf.Clamp(cutoff, 100f, 20000f);
        outputGain = Mathf.Clamp(gain, 0f, 1f);
        _materialID = matID;

        _nextParams = new DSPParams(grainDensity, grainDurationMs, playbackRate, lowPassCutoffHz, outputGain, matID);
        System.Threading.Interlocked.Exchange(ref _currentParams, _nextParams);
    }

    public void LoadSampleBuffer(AudioClip clip)
    {
        if (clip == null) return;

        int channels = clip.channels;
        int samples = clip.samples;
        _sampleRate = clip.frequency;

        float[] raw = new float[samples * channels];
        if (!clip.GetData(raw, 0))
        {
            Debug.LogWarning($"[GranularSynthDSP] GetData failed for clip: {clip.name}. Ensure Load Type = Decompress On Load.");
            return;
        }

        _sampleBuffer = new float[samples];
        _bufferLength = samples;

        float peak = 0f;
        for (int i = 0; i < samples; i++)
        {
            float sum = 0f;
            for (int ch = 0; ch < channels; ch++)
            {
                sum += raw[i * channels + ch];
            }
            _sampleBuffer[i] = sum / channels;
            float abs = Math.Abs(_sampleBuffer[i]);
            if (abs > peak) peak = abs;
        }
        if (peak > 0f)
        {
            float scale = 0.95f / peak;
            for (int i = 0; i < samples; i++) _sampleBuffer[i] *= scale;
        }

        int maxGrainMs = 200;
        _maxGrainSamples = (int)(_sampleRate * maxGrainMs / 1000f);
        _hannWindow = new float[_maxGrainSamples];
        for (int i = 0; i < _maxGrainSamples; i++)
        {
            double phase = Math.PI * i / (_maxGrainSamples - 1);
            _hannWindow[i] = (float)(0.5 * (1.0 - Math.Cos(2.0 * phase)));
        }

        Debug.Log($"[GranularSynthDSP] Loaded '{clip.name}': {samples} samples, {channels}ch, {_sampleRate}Hz, mono buffer ready.");
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        var p = System.Threading.Volatile.Read(ref _currentParams);
        if (p == null || !isActive || _sampleBuffer == null || _bufferLength == 0)
        {
            Array.Clear(data, 0, data.Length);
            return;
        }

        int blockSize = data.Length / channels;
        float gain = p.outputGain * _currentGain;

        float grainsPerSample = p.grainDensity / _sampleRate;
        float lpCoeff = 1f - (float)Math.Exp(-2.0 * Math.PI * p.lowPassCutoffHz / _sampleRate);

        uint randState = _randomSeed;

        for (int i = 0; i < blockSize; i++)
        {
            // Trigger new grains probabilistically into first inactive voice slot
            randState = randState * 1664525u + 1013904223u;
            float triggerProb = (randState >> 8) * (1f / 16777216f);
            if (triggerProb < grainsPerSample)
            {
                for (int v = 0; v < MaxVoices; v++)
                {
                    if (!_voices[v].active)
                    {
                        randState = randState * 1664525u + 1013904223u;
                        int grainOffset = (int)((randState >> 8) * (1f / 16777216f) * (_bufferLength - 1));

                        randState = randState * 1664525u + 1013904223u;
                        int grainLenSamples = (int)(_sampleRate * p.grainDurationMs / 1000f);
                        grainLenSamples = Math.Min(grainLenSamples, _maxGrainSamples);
                        grainLenSamples = Math.Max(grainLenSamples, 2);

                        randState = randState * 1664525u + 1013904223u;
                        float grainAmp = 0.7f + ((randState >> 8) * (1f / 16777216f)) * 0.3f;

                        randState = randState * 1664525u + 1013904223u;
                        float pitchJitter = 1f + ((randState >> 8) * (1f / 16777216f) - 0.5f) * 0.05f;
                        float effectiveRate = p.playbackRate * pitchJitter;

                        _voices[v].active = true;
                        _voices[v].startOffset = grainOffset;
                        _voices[v].phase = 0f;
                        _voices[v].phaseInc = effectiveRate;
                        _voices[v].lengthSamples = grainLenSamples;
                        _voices[v].amplitude = grainAmp;
                        break;
                    }
                }
            }

            float outL = 0f, outR = 0f;

            for (int v = 0; v < MaxVoices; v++)
            {
                if (!_voices[v].active) continue;

                var voice = _voices[v];
                int readIdx = voice.startOffset + (int)voice.phase;
                if (readIdx >= _bufferLength) readIdx = _bufferLength - 1;

                float envPos = voice.phase / voice.lengthSamples;
                int winIdx = (int)(envPos * (_maxGrainSamples - 1));
                if (winIdx < 0) winIdx = 0;
                if (winIdx >= _maxGrainSamples) winIdx = _maxGrainSamples - 1;
                float env = _hannWindow[winIdx];

                float sample = _sampleBuffer[readIdx] * env * voice.amplitude;
                outL += sample;
                outR += sample;

                voice.phase += voice.phaseInc;
                if (voice.phase >= voice.lengthSamples)
                {
                    voice.active = false;
                }
                _voices[v] = voice;
            }

            outL *= 0.85f;
            outR *= 0.85f;

            _lpStateL = lpCoeff * outL + (1f - lpCoeff) * _lpStateL;
            _lpStateR = lpCoeff * outR + (1f - lpCoeff) * _lpStateR;

            float limitedL = (float)Math.Tanh(gain * 2.5f * _lpStateL);
            float limitedR = (float)Math.Tanh(gain * 2.5f * _lpStateR);
            if (float.IsNaN(limitedL) || float.IsInfinity(limitedL)) limitedL = 0f;
            if (float.IsNaN(limitedR) || float.IsInfinity(limitedR)) limitedR = 0f;
            limitedL = Mathf.Clamp(limitedL, -safePeakCeiling, safePeakCeiling);
            limitedR = Mathf.Clamp(limitedR, -safePeakCeiling, safePeakCeiling);

            data[i * channels] = limitedL;
            if (channels > 1) data[i * channels + 1] = limitedR;
        }

        _randomSeed = randState;
    }

    public void ForceDeactivate()
    {
        isActive = false;
        _targetGain = 0f;
        _currentGain = 0f;
        for (int i = 0; i < MaxVoices; i++) _voices[i].active = false;
        System.Threading.Interlocked.Exchange(ref _currentParams, new DSPParams(0f, 1f, 1f, 100f, 0f, 0));
    }
    public static void NotifyBackendChanged(AudioBackend backend)
    {
        foreach (var dsp in _instances)
        {
            dsp.ForceDeactivate();
            if (backend == AudioBackend.FMOD)
            {
                if (dsp._audioSource != null) dsp._audioSource.mute = false;
            }
            else
            {
                if (dsp._audioSource != null) dsp._audioSource.mute = true;
            }
        }
    }
}




