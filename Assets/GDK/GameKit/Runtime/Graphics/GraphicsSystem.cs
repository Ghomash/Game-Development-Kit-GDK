using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Ghomash.GameKit
{
    [CreateAssetMenu(menuName = "Ghomash/GameKit/Shader Material Profile")]
    public sealed class ShaderMaterialProfile : ScriptableObject
    {
        public string id;
        public Shader shader;
        public Color baseColor = Color.white;
        public float dissolve;
        public float hitFlash;
        public float glow = 1f;
        public string baseColorProperty = "_Color";
        public string dissolveProperty = "_DissolveAmount";
        public string hitFlashProperty = "_HitFlash";
        public string glowProperty = "_Glow";
    }

    public sealed class ShaderMaterialController : MonoBehaviour
    {
        [SerializeField] private ShaderMaterialProfile profile;
        [SerializeField] private Renderer[] renderers;
        private readonly Dictionary<Renderer, MaterialPropertyBlock> blocks = new Dictionary<Renderer, MaterialPropertyBlock>();

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0) renderers = GetComponentsInChildren<Renderer>(true);
            ApplyProfile();
        }

        public void ApplyProfile()
        {
            if (profile == null) return;
            SetColor(profile.baseColorProperty, profile.baseColor);
            SetFloat(profile.dissolveProperty, profile.dissolve);
            SetFloat(profile.hitFlashProperty, profile.hitFlash);
            SetFloat(profile.glowProperty, profile.glow);
        }

        public void SetFloat(string propertyName, float value)
        {
            if (string.IsNullOrEmpty(propertyName)) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                MaterialPropertyBlock block = GetBlock(renderer);
                block.SetFloat(propertyName, value);
                renderer.SetPropertyBlock(block);
            }
        }

        public void SetColor(string propertyName, Color value)
        {
            if (string.IsNullOrEmpty(propertyName)) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null) continue;
                MaterialPropertyBlock block = GetBlock(renderer);
                block.SetColor(propertyName, value);
                renderer.SetPropertyBlock(block);
            }
        }

        public void AnimateDissolve(float value, float duration)
        {
            string property = profile == null ? "_DissolveAmount" : profile.dissolveProperty;
            DOTween.To(delegate { return GetFloat(property); }, delegate(float current) { SetFloat(property, current); }, value, Mathf.Max(0f, duration)).SetId(this);
        }

        public void AnimateHitFlash(float value, float duration)
        {
            string property = profile == null ? "_HitFlash" : profile.hitFlashProperty;
            DOTween.To(delegate { return GetFloat(property); }, delegate(float current) { SetFloat(property, current); }, value, Mathf.Max(0f, duration)).SetId(this);
        }

        public void ResetProfile()
        {
            DOTween.Kill(this);
            ApplyProfile();
        }

        private float GetFloat(string propertyName)
        {
            if (profile != null && propertyName == profile.dissolveProperty) return profile.dissolve;
            if (profile != null && propertyName == profile.hitFlashProperty) return profile.hitFlash;
            return 0f;
        }

        private MaterialPropertyBlock GetBlock(Renderer renderer)
        {
            MaterialPropertyBlock block;
            if (!blocks.TryGetValue(renderer, out block)) { block = new MaterialPropertyBlock(); blocks.Add(renderer, block); }
            return block;
        }
    }

    [CreateAssetMenu(menuName = "Ghomash/GameKit/VFX Definition")]
    public sealed class VfxDefinition : ScriptableObject
    {
        public string id;
        public GameObject prefab;
        public string category = "feedback";
        public float lifetime = 2f;
        public bool usePool = true;
        public List<string> tags = new List<string>();
    }

    public sealed class VfxService : GameKitServiceBehaviour
    {
        public GameObject Play(VfxDefinition definition, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (definition == null) return null;
            return Play(definition.prefab, definition.lifetime, definition.usePool, position, rotation, parent);
        }

        public GameObject Play(GameObject prefab, float lifetime, bool usePool, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (prefab == null) return null;
            ObjectPoolService pool = usePool ? GetService<ObjectPoolService>() : null;
            GameObject instance = pool == null ? Instantiate(prefab, position, rotation) : pool.Get(prefab, position, rotation);
            if (instance == null) return null;
            if (parent != null) instance.transform.SetParent(parent, true);
            int version = pool == null ? 0 : pool.GetSpawnVersion(instance);
            StartCoroutine(ReleaseAfter(instance, pool, version, Mathf.Max(0.01f, lifetime)));
            return instance;
        }

        private IEnumerator ReleaseAfter(GameObject instance, ObjectPoolService pool, int spawnVersion, float lifetime)
        {
            yield return new WaitForSecondsRealtime(lifetime);
            if (instance == null) yield break;
            if (pool == null) Destroy(instance);
            else pool.ReleaseIfCurrent(instance, spawnVersion);
        }
    }
}
