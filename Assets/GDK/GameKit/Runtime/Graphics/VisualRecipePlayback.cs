using System;
using System.Collections;
using UnityEngine;

namespace Ghomash.GameKit.Visual
{
    // Presentation only; invoke after authoritative GameKit event. No automatic gameplay actions.
    public sealed class VisualRecipePlayback : MonoBehaviour
    {
        [Serializable] public sealed class Layer
        {
            public GameObject root;
            public float delay, duration=1;
        }
        [Serializable] public sealed class FloatAnimation
        {
            public string property;
            public float start,end,seconds=.25f;
        }
        public Layer[] layers=Array.Empty<Layer>();
        public FloatAnimation[] animations=Array.Empty<FloatAnimation>();
        public Material shaderTemplate;
        public SpriteRenderer target;
        private SpriteRenderer bound;
        private Material original,instance;

        // Bind a specific world SpriteRenderer; never silently target an arbitrary UI or shared renderer.
        public void BindRenderer(SpriteRenderer renderer) { Stop(); target=renderer; }
        [ContextMenu("Play Recipe (Play Mode)")]
        public void Play()
        {
            if(!Application.isPlaying) return;
            Stop();
            if(!isActiveAndEnabled) return;
            if(target!=null && shaderTemplate!=null && shaderTemplate.shader!=null && shaderTemplate.shader.isSupported)
            {
                bound=target; original=bound.sharedMaterial;
                instance=new Material(shaderTemplate);
                bound.sharedMaterial=instance;
                foreach(var a in animations)
                    if(a!=null && instance.HasProperty(a.property)) StartCoroutine(Animate(a));
            }
            foreach(var l in layers)
                if(l!=null && l.root!=null && l.root!=gameObject) StartCoroutine(PlayLayer(l));
        }
        IEnumerator Animate(FloatAnimation a)
        {
            float t=0, duration=Mathf.Max(.001f,a.seconds);
            while(t<duration && instance!=null)
            {
                instance.SetFloat(a.property,Mathf.Lerp(a.start,a.end,t/duration));
                yield return null;
                t+=Time.unscaledDeltaTime;
            }
            if(instance!=null) instance.SetFloat(a.property,a.end);
            // Keep final state until caller resets, e.g. when a dissolved object is removed.
        }
        IEnumerator PlayLayer(Layer l)
        {
            if(l.delay>0) yield return new WaitForSecondsRealtime(l.delay);
            if(l.root==null) yield break;
            l.root.SetActive(true);
            var particles=l.root.GetComponentsInChildren<ParticleSystem>(false);
            foreach(var p in particles) p.Play(false);
            yield return new WaitForSecondsRealtime(Mathf.Max(.01f,l.duration));
            ClearLayer(l);
        }
        static void ClearLayer(Layer l)
        {
            if(l==null || l.root==null) return;
            foreach(var p in l.root.GetComponentsInChildren<ParticleSystem>(true))
                p.Stop(false,ParticleSystemStopBehavior.StopEmittingAndClear);
            l.root.SetActive(false);
        }
        public void Stop()
        {
            StopAllCoroutines();
            foreach(var l in layers) if(l!=null && l.root!=gameObject) ClearLayer(l);
            if(bound!=null && bound.sharedMaterial==instance) bound.sharedMaterial=original;
            if(instance!=null)
            {
                if(Application.isPlaying) Destroy(instance);
                else DestroyImmediate(instance);
            }
            instance=null;original=null;bound=null;
        }
        void OnDisable(){Stop();}
    }
}
