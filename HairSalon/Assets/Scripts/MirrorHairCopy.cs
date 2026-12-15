using System.Collections.Generic;
using UnityEngine;

// Draws a reflected copy of every hair strand in the mirror world.
public class MirrorHairCopy : MonoBehaviour
{
    [SerializeField] private MeshPrefabDistributorJob hairDistributor;
    [SerializeField] private Transform mirror;
    [SerializeField] private Transform copyParent;

    [Header("Head bones")]
    [SerializeField] private Transform realHeadBone;
    [SerializeField] private Transform mirrorHeadBone;

    [Header("Other")]
    [SerializeField] private string fallbackLayerName = "Mirror";
    [SerializeField] private float colorInterval = 0.2f;

    private class Pair
    {
        public LineRenderer source;
        public LineRenderer copy;
    }

    private readonly List<Pair> pairs = new List<Pair>();
    private IReadOnlyList<HairStrandJob> lastStrands;
    private Vector3[] buffer = new Vector3[64];
    private float nextColorTime;

    // LateUpdate so it runs after the hair strands moved their lines
    void LateUpdate()
    {
        bool hasHeadBones = realHeadBone != null && mirrorHeadBone != null;
        if (hairDistributor == null || (mirror == null && !hasHeadBones)) return;

        var strands = hairDistributor.Strands;
        if (!ReferenceEquals(strands, lastStrands) || strands.Count != pairs.Count) Rebuild(strands);

        bool copyColors = Time.time >= nextColorTime;
        if (copyColors) nextColorTime = Time.time + colorInterval;

        foreach (Pair p in pairs)
        {
            if (p.source == null || p.copy == null) continue;

            LineRenderer s = p.source;
            bool visible = s.enabled && s.gameObject.activeInHierarchy;
            if (p.copy.enabled != visible) p.copy.enabled = visible;
            if (!visible) continue;

            int n = s.positionCount;
            if (n == 0) continue;
            if (buffer.Length < n) buffer = new Vector3[n];

            s.GetPositions(buffer);
            for (int i = 0; i < n; i++) buffer[i] = Reflect(buffer[i]);

            if (p.copy.positionCount != n) p.copy.positionCount = n;
            p.copy.SetPositions(buffer);

            if (copyColors) p.copy.colorGradient = s.colorGradient;
        }
    }

    // Where a point of the real hair is in the mirror world
    private Vector3 Reflect(Vector3 world)
    {
        // Same place relative to the head, but on the head of the mirror copy (its negative scale does the flipping)
        if (realHeadBone != null && mirrorHeadBone != null)
            return mirrorHeadBone.TransformPoint(realHeadBone.InverseTransformPoint(world));

        // Without head bones the point is reflected through the mirror plane
        if (mirror == null) return world;
        Vector3 local = mirror.InverseTransformPoint(world);
        local.z = -local.z;
        return mirror.TransformPoint(local);
    }

    private void Rebuild(IReadOnlyList<HairStrandJob> strands)
    {
        ClearCopies();
        lastStrands = strands;

        int layer = copyParent != null ? copyParent.gameObject.layer : LayerMask.NameToLayer(fallbackLayerName);
        if (layer < 0) layer = 0;

        foreach (HairStrandJob strand in strands)
        {
            if (strand == null) continue;
            LineRenderer src = strand.GetComponent<LineRenderer>();
            if (src == null) continue;

            var go = new GameObject("MirrorHair_" + strand.name);
            go.layer = layer;
            go.transform.SetParent(copyParent != null ? copyParent : transform, false);

            LineRenderer lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 0;
            lr.sharedMaterials = src.sharedMaterials;
            lr.widthCurve = src.widthCurve;
            lr.widthMultiplier = src.widthMultiplier;
            lr.numCapVertices = src.numCapVertices;
            lr.numCornerVertices = src.numCornerVertices;
            lr.alignment = src.alignment;
            lr.textureMode = src.textureMode;
            lr.colorGradient = src.colorGradient;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;

            pairs.Add(new Pair { source = src, copy = lr });
        }
    }

    private void ClearCopies()
    {
        foreach (Pair p in pairs)
            if (p.copy != null) Destroy(p.copy.gameObject);
        pairs.Clear();
    }

    void OnDestroy()
    {
        ClearCopies();
    }
}