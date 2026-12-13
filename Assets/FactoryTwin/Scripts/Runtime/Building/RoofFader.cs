using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fades a set of roof parts. Fully shown they keep their own materials; part-way they wear fading copies;
/// fully faded they are not drawn at all, so nothing is left to vanish in one frame.
/// </summary>
internal sealed class RoofFader
{
    private static readonly int Fade = Shader.PropertyToID("_Fade");

    private readonly List<Renderer> parts = new List<Renderer>();
    private readonly List<Material[]> solid = new List<Material[]>();
    private readonly List<Material[]> fading = new List<Material[]>();
    private readonly Dictionary<Material, Material> copies = new Dictionary<Material, Material>();
    private float shown = 1f;

    public RoofFader(params Transform[] roots)
    {
        var shader = Resources.Load<Shader>("Shaders/RoofFade");
        foreach (Transform root in roots)
        {
            if (root == null) continue;
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] own = part.sharedMaterials;
                var faded = new Material[own.Length];
                for (int i = 0; i < own.Length; i++) faded[i] = shader != null ? Copy(own[i], shader) : own[i];
                parts.Add(part);
                solid.Add(own);
                fading.Add(faded);
            }
        }
    }

    private Material Copy(Material source, Shader shader)
    {
        if (copies.TryGetValue(source, out Material copy)) return copy;
        copy = new Material(shader) { name = source.name + " (fading)" };
        if (source.HasProperty("_BaseColor")) copy.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        if (source.HasProperty("_BaseMap")) copy.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
        if (source.HasProperty("_Metallic")) copy.SetFloat("_Metallic", source.GetFloat("_Metallic"));
        if (source.HasProperty("_Smoothness")) copy.SetFloat("_Smoothness", source.GetFloat("_Smoothness"));
        copies.Add(source, copy);
        return copy;
    }

    /// <param name="amount">1 for solid, 0 for gone.</param>
    public void Show(float amount)
    {
        amount = Mathf.Clamp01(amount);
        if (Mathf.Approximately(amount, shown)) return;
        bool wasSolid = shown >= 1f;
        shown = amount;
        foreach (Material copy in copies.Values) copy.SetFloat(Fade, amount);
        for (int i = 0; i < parts.Count; i++)
        {
            parts[i].enabled = amount > 0f;
            if (wasSolid != amount >= 1f) parts[i].sharedMaterials = amount >= 1f ? solid[i] : fading[i];
        }
    }

    public void Destroy()
    {
        Show(1f);
        foreach (Material copy in copies.Values) Object.Destroy(copy);
    }
}
