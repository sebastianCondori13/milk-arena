using System.Collections.Generic;
using UnityEngine;

namespace MilkArena
{
    /// <summary>Bloque del mapa que puede volverse translúcido. Crea su material transparente solo si hace falta.</summary>
    public class FadeBlock : MonoBehaviour
    {
        static readonly List<FadeBlock> Active = new List<FadeBlock>();
        static readonly int AlphaId = Shader.PropertyToID("_Alpha");
        static readonly int SrcId = Shader.PropertyToID("_SrcBlend");
        static readonly int DstId = Shader.PropertyToID("_DstBlend");
        static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");

        MeshRenderer[] renderers;
        Material[][] opaque;
        Material[][] faded;
        float alpha = 1f;
        float wanted = 1f;
        bool listed, isFaded;

        void Awake()
        {
            renderers = GetComponentsInChildren<MeshRenderer>();
            opaque = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) opaque[i] = renderers[i].sharedMaterials;
        }

        void OnDestroy()
        {
            Active.Remove(this);
            if (faded == null) return;
            foreach (var set in faded)
                foreach (var m in set)
                    if (m != null) Destroy(m);
        }

        public void Request(float target)
        {
            wanted = Mathf.Min(wanted, target);
            if (listed) return;
            listed = true;
            Active.Add(this);
        }

        public static void TickAll(float dt)
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var b = Active[i];
                b.Tick(dt);
                if (b.alpha >= 0.999f && b.wanted >= 0.999f)
                {
                    b.SetFaded(false);
                    b.listed = false;
                    Active.RemoveAt(i);
                }
                b.wanted = 1f;
            }
        }

        void Tick(float dt)
        {
            alpha = Mathf.MoveTowards(alpha, wanted, dt * 3.5f);
            if (alpha < 0.999f) SetFaded(true);
            if (!isFaded || faded == null) return;
            foreach (var set in faded)
                foreach (var m in set)
                    m.SetFloat(AlphaId, alpha);
        }

        void SetFaded(bool value)
        {
            if (value == isFaded) return;
            isFaded = value;
            if (value && faded == null) BuildFaded();
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].sharedMaterials = value ? faded[i] : opaque[i];
        }

        void BuildFaded()
        {
            faded = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++)
            {
                faded[i] = new Material[opaque[i].Length];
                for (int k = 0; k < opaque[i].Length; k++)
                {
                    var m = new Material(opaque[i][k]);
                    m.SetFloat(SrcId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetFloat(DstId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetFloat(ZWriteId, 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 1;
                    faded[i][k] = m;
                }
            }
        }
    }
}
