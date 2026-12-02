using UnityEngine;

namespace ARLab3D
{
    [RequireComponent(typeof(AudioSource))]
    public class ProceduralAudioLab : MonoBehaviour
    {
        public EducationalModuleType currentMode = EducationalModuleType.Engine;
        public bool soundEnabled = false;
        public bool boostActive = false;
        public float simSpeed = 1.0f;

        private double sampleRate;
        private double phase;
        private double heartTimer;

        private void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.loop = true;
            src.playOnAwake = true;
            if (!src.isPlaying) src.Play();
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (!soundEnabled)
            {
                for (int i = 0; i < data.Length; i++) data[i] = 0f;
                return;
            }

            double dt = 1.0 / sampleRate;
            for (int i = 0; i < data.Length; i += channels)
            {
                float sample = 0f;
                if (currentMode == EducationalModuleType.Engine)
                {
                    double freq = (boostActive ? 190.0 : 112.0) * simSpeed;
                    phase += freq * dt;
                    if (phase > 1.0) phase -= 1.0;
                    sample = (float)((phase * 2.0 - 1.0) * 0.045 + System.Math.Sin(phase * 6.28318 * 2.0) * 0.03);
                }
                else if (currentMode == EducationalModuleType.Heart)
                {
                    double bpm = 72.0 * simSpeed * (boostActive ? 1.7 : 1.0);
                    double period = 60.0 / bpm;
                    heartTimer = (heartTimer + dt) % period;
                    double p = heartTimer / period;
                    if (p < 0.11)
                        sample = (float)(System.Math.Sin(p * 6.28318 * 48.0) * System.Math.Exp(-p * 32.0) * 0.25);
                    else if (p > 0.19 && p < 0.29)
                    {
                        double lp = p - 0.19;
                        sample = (float)(System.Math.Sin(lp * 6.28318 * 64.0) * System.Math.Exp(-lp * 36.0) * 0.18);
                    }
                }
                for (int c = 0; c < channels; c++) data[i + c] = sample;
            }
        }

        public void ToggleSound() => soundEnabled = !soundEnabled;
    }
}
