using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Audio Cue")]
    public class AudioCue : ScriptableObject
    {
        public string id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Range(0f, 1f)] public float minVolume = 1f;
        [Range(0f, 1f)] public float maxVolume = 1f;
        [Range(0.5f, 2f)] public float minPitch = 1f;
        [Range(0.5f, 2f)] public float maxPitch = 1f;
        [Range(0f, 1f)] public float spatialBlend;
        public int priority = 128;
        public AudioMixerGroup outputGroup;
        public string bus = "sfx";
        public bool loop;
        public float cooldownSeconds;
        public bool suppressDuplicates;
        public List<string> tags = new List<string>();
    }
}
