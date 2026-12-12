using Starfall.Combat;
using UnityEngine;

namespace Starfall.Devices
{
    /// <summary>
    /// Plays one of the code-generated sounds (ProceduralSfx) from an AudioSource, so builders and
    /// UnityEvents can trigger them; procedural clips cannot be saved in the scene.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SfxEmitter : MonoBehaviour
    {
        public enum Sound
        {
            HatchOpen,
            Clank,
            Alarm,
            ButtonClick
        }

        [SerializeField] private Sound sound = Sound.HatchOpen;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        private AudioSource source;

        private void Awake() => source = GetComponent<AudioSource>();

        public void Play()
        {
            source.pitch = Random.Range(0.93f, 1.07f);
            source.PlayOneShot(Clip(sound), volume);
        }

        private static AudioClip Clip(Sound s) => s switch
        {
            Sound.Clank => ProceduralSfx.Clank,
            Sound.Alarm => ProceduralSfx.Alarm,
            Sound.ButtonClick => ProceduralSfx.ButtonClick,
            _ => ProceduralSfx.HatchOpen,
        };
    }
}
