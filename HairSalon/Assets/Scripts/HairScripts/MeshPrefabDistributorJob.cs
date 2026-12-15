using System.Collections.Generic;
using UnityEngine;

public class MeshPrefabDistributorJob : MonoBehaviour
{
    [Header("Settings")]
    [Tooltip("The prefab you want to distribute across the mesh.")]
    [SerializeField] private GameObject prefab;

    [Tooltip("The target number of prefabs to instantiate.")]
    [SerializeField] private int targetPrefabCount = 50;

    [Tooltip("The minimum allowed world-space distance between any two spawned prefabs.")]
    [SerializeField] private float minDistance = 0.5f;

    [Tooltip("How many times the script will try to find a valid spot for a single prefab before skipping it to prevent freezing.")]
    [SerializeField] private int maxAttemptsPerPrefab = 30;

    [SerializeField]
    private List<HairStrandJob> instantiatedPrefabsList = new List<HairStrandJob>();
    private List<Vector2> prefabUvs = new List<Vector2>();

    [Header("Data Saving")]
    [Tooltip("The ScriptableObject asset where references will be saved.")]
    [SerializeField] private HairStyleSO targetContainer;

    [Header("Client Hair")]
    [Tooltip("Turn this off when the ClientGenerator spawns the hair, otherwise the hair is spawned twice.")]
    [SerializeField] private bool distributeOnStart = false;
    [SerializeField] private bool distributeFromTargetContainer = true;

    public IReadOnlyList<HairStrandJob> Strands => instantiatedPrefabsList;

    private void Start()
    {
        if (!distributeOnStart) return;
        if (targetContainer != null && distributeFromTargetContainer)
            GenerateHairstyle(targetContainer);
        else
            DistributePrefabs();
        Debug.Log("Instantiated " + instantiatedPrefabsList.Count + " prefabs");
    }

    // Called by the ClientGenerator, swaps the old hair for the hair of the new client
    public void SetupAndDistribute(GameObject newPrefab, int count, float distance)
    {
        prefab = newPrefab;
        targetPrefabCount = count;
        minDistance = distance;

        ClearHair();
        DistributePrefabs();
    }

    // Same thing but reads everything from a HairStyleSO
    public void SetupAndDistribute(HairStyleSO style)
    {
        if (style == null)
        {
            Debug.LogError("[MeshPrefabDistributor] The hair profile has no Hair Style assigned!", this);
            return;
        }

        if (style.hairPrefab == null)
        {
            Debug.LogError($"[MeshPrefabDistributor] Hair Style {style.name} has no Hair Prefab assigned!", style);
            return;
        }
        SetupAndDistribute(style.hairPrefab, style.strandCount, style.minDistance);
    }

    // Removes all the hair strands that were spawned before
    public void ClearHair()
    {
        foreach (HairStrandJob strand in instantiatedPrefabsList)
        {
            if (strand != null) Destroy(strand.gameObject);

        }
        instantiatedPrefabsList.Clear();
        prefabUvs.Clear();
    }

    public void GenerateHairstyle(HairStyleSO style)
    {
        if (style == null)
        {
            Debug.LogError("[MeshPrefabDistributor] The hair profile has no Hair Style assigned!", this);
            return;
        }

        if (style.hairPrefab == null)
        {
            Debug.LogError($"[MeshPrefabDistributor] Hair Style {style.name} has no Hair Prefab assigned!", style);
            return;
        }

        ClearHair();
        instantiatedPrefabsList = new List<HairStrandJob>();
        foreach (HairStrandProperty strand in style.hairList)
        {

#if UNITY_EDITOR
            GameObject spawnedInstance = UnityEditor.PrefabUtility.InstantiatePrefab(style.hairPrefab, transform) as GameObject;
            if (spawnedInstance != null)
            {
                spawnedInstance.transform.position = strand.transformPos;
                spawnedInstance.transform.rotation = strand.transformRot;
                UnityEditor.Undo.RegisterCreatedObjectUndo(spawnedInstance, "Distributed Prefab");
            }
#else
                GameObject spawnedInstance = Instantiate(style.hairPrefab, strand.transformPos, strand.transformRot, transform);
#endif
            spawnedInstance.name = strand.sName;
            HairStrandJob hair = spawnedInstance.GetComponent<HairStrandJob>();
            // Set HairStrand properties
            hair.SetTotalLength(strand.slength);
            hair.SetTotalSegments(strand.segments);
            // Regenerating the hairstrand anew to apply properties
            hair.InitializeHairStrand();
            hair.SetDistributor(this);
            hair.SetDistributorIndex(instantiatedPrefabsList.Count);
            instantiatedPrefabsList.Add(spawnedInstance.GetComponent<HairStrandJob>());
        }
        PaintHaircapTexture();
    }

    public void DistributePrefabs()
    {
        Mesh mesh = GetMesh();
        if (mesh == null)
        {
            Debug.LogError($"[MeshPrefabDistributor] No Mesh found on {gameObject.name}!", this);
            return;
        }

        if (prefab == null)
        {
            Debug.LogError("[MeshPrefabDistributor] No Prefab assigned in the inspector!", this);
            DestroyBakedMesh();
            return;
        }

        instantiatedPrefabsList.Clear();

        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;

        // 1. Calculate triangle cumulative areas for weighting
        int numTriangles = triangles.Length / 3;
        float[] cumulativeAreas = new float[numTriangles];
        float totalArea = 0f;

        for (int i = 0; i < numTriangles; i++)
        {
            Vector3 vA = vertices[triangles[i * 3]];
            Vector3 vB = vertices[triangles[i * 3 + 1]];
            Vector3 vC = vertices[triangles[i * 3 + 2]];

            float triArea = Vector3.Cross(vB - vA, vC - vA).magnitude * 0.5f;
            totalArea += triArea;
            cumulativeAreas[i] = totalArea;
        }

        float minDistanceSqr = minDistance * minDistance;

        // 2. Rejection Sampling Loop
        for (int i = 0; i < targetPrefabCount; i++)
        {
            bool validSpotFound = false;
            Vector3 finalWorldPos = Vector3.zero;
            Vector3 finalWorldNormal = Vector3.zero;

            // Attempt to find a valid coordinate up to maxAttemptsPerPrefab times
            for (int attempt = 0; attempt < maxAttemptsPerPrefab; attempt++)
            {
                // Area-weighted distribution sample
                float targetAreaSample = Random.value * totalArea;
                int triIndex = System.Array.BinarySearch(cumulativeAreas, targetAreaSample);
                if (triIndex < 0) triIndex = ~triIndex;
                triIndex = Mathf.Clamp(triIndex, 0, numTriangles - 1);

                int iA = triangles[triIndex * 3];
                int iB = triangles[triIndex * 3 + 1];
                int iC = triangles[triIndex * 3 + 2];

                // Uniform Barycentric Coordinates
                float r1 = Random.value;
                float r2 = Random.value;
                //float r1 = 0f;
                //float r2 = 0f;
                if (r1 + r2 > 1f)
                {
                    r1 = 1f - r1;
                    r2 = 1f - r2;
                }
                float r3 = 1f - r1 - r2;
                //float r3 = 1f;

                Vector3 localPos = r1 * vertices[iA] + r2 * vertices[iB] + r3 * vertices[iC];
                Vector3 localNormal = (r1 * normals[iA] + r2 * normals[iB] + r3 * normals[iC]).normalized;

                Vector3 candidateWorldPos = transform.TransformPoint(localPos);

                // 3. Proximity Check
                if (IsPositionValid(candidateWorldPos, minDistanceSqr))
                {
                    finalWorldPos = candidateWorldPos;
                    finalWorldNormal = transform.TransformDirection(localNormal);
                    validSpotFound = true;
                    break; // Exit the attempt loop early
                }
            }

            // If a valid spot was secured, instantiate the asset
            if (validSpotFound)
            {
                Quaternion worldRot = Quaternion.FromToRotation(Vector3.up, finalWorldNormal);
                // For undos in editor
#if UNITY_EDITOR
                GameObject spawnedInstance = UnityEditor.PrefabUtility.InstantiatePrefab(prefab, transform) as GameObject;
                if (spawnedInstance != null)
                {
                    spawnedInstance.transform.position = finalWorldPos;
                    spawnedInstance.transform.rotation = worldRot;
                    UnityEditor.Undo.RegisterCreatedObjectUndo(spawnedInstance, "Distributed Prefab");
                }
#else
                GameObject spawnedInstance = Instantiate(prefab, finalWorldPos, worldRot, transform);
#endif
                HairStrandJob hair = spawnedInstance.GetComponent<HairStrandJob>();
                // Set HairStrand properties
                // Regenerating the hairstrand anew to apply properties
                //hair.InitializeHairStrand();
                hair.SetDistributor(this);
                hair.SetDistributorIndex(instantiatedPrefabsList.Count);
                instantiatedPrefabsList.Add(spawnedInstance.GetComponent<HairStrandJob>());
            }
        }

        DestroyBakedMesh();
    }

    /// <summary>
    /// Checks if a candidate position is far enough from all previously spawned prefabs.
    /// Uses squared magnitude calculation to avoid costly square root operations.
    /// </summary>
    private bool IsPositionValid(Vector3 candidatePos, float minDistanceSqr)
    {
        for (int i = 0; i < instantiatedPrefabsList.Count; i++)
        {
            // Vector3.sqrMagnitude avoids heavy CPU calculations compared to Vector3.Distance
            if ((instantiatedPrefabsList[i].transform.position - candidatePos).sqrMagnitude < minDistanceSqr)
            {
                return false; // Too close!
            }
        }
        return true; // Distance constraint satisfied
    }

    private Mesh GetMesh()
    {
        if (TryGetComponent(out MeshFilter filter) && filter.sharedMesh != null)
        {
            return filter.sharedMesh;
        }
        if (TryGetComponent(out SkinnedMeshRenderer skinned) && skinned.sharedMesh != null)
        {
            // The shared mesh is in the bind pose, so bake it to get the current pose of the character
            DestroyBakedMesh();
            bakedMesh = new Mesh();
            skinned.BakeMesh(bakedMesh);
            return bakedMesh;
        }
        return null;
    }

    // Snapshot of a skinned mesh, only needed while the hair is being placed
    private Mesh bakedMesh;

    private void DestroyBakedMesh()
    {
        if (bakedMesh == null) return;
        if (Application.isPlaying) Destroy(bakedMesh);
        else DestroyImmediate(bakedMesh);
        bakedMesh = null;
    }

    public void SaveToScriptableObject()
    {
        if (targetContainer == null)
        {
            Debug.LogError("[MeshPrefabDistributor] Target Container (ScriptableObject) is not assigned!", this);
            return;
        }
        Debug.Log("Save " + instantiatedPrefabsList.Count + " prefabs");
        if (instantiatedPrefabsList == null || instantiatedPrefabsList.Count == 0)
        {
            Debug.LogWarning("[MeshPrefabDistributor] No prefabs have been instantiated yet to save.", this);
            return;
        }
        List<HairStrandProperty> hairStrandProperties = new List<HairStrandProperty>();
        int i = 0;
        foreach (HairStrandJob prefab in instantiatedPrefabsList)
        {
            HairStrandProperty property = new HairStrandProperty();
            property.sName = prefab.name + i;
            property.transformPos = prefab.transform.position;
            property.transformRot = prefab.transform.rotation;
            property.slength = prefab.GetTotalLength();
            property.segments = prefab.GetTotalSegments();
            hairStrandProperties.Add(property);
            i++;
        }
        targetContainer.hairList = hairStrandProperties;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(targetContainer);
        UnityEditor.AssetDatabase.SaveAssets();
        Debug.Log($"[MeshPrefabDistributor] Successfully saved {instantiatedPrefabsList.Count} prefab references to {targetContainer.name}!", targetContainer);
#endif
    }

    /// <summary>
    /// Paints a texture for the haircap mesh using hair root colors, leaving other areas transparent.
    /// </summary>
    /// <param name="textureSize">Texture resolution (e.g., 1024)</param>
    /// <param name="brushRadius">Brush radius in UV space (e.g., 0.02f)</param>
    public void PaintHaircapTexture(int textureSize = 1024, float brushRadius = 0.04f)
    {
        Mesh mesh = GetMesh();
        if (mesh == null)
        {
            Debug.LogError("[MeshPrefabDistributorJob] No mesh found for painting texture.");
            return;
        }

        // Create transparent texture
        Texture2D tex = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[textureSize * textureSize];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 0); // transparent
        tex.SetPixels32(pixels);

        // Gather root UVs and colors
        List<Vector2> rootUVs = new List<Vector2>();
        List<Color> rootColors = new List<Color>();
        Vector3[] vertices = mesh.vertices;
        Vector2[] uvs = mesh.uv;
        if (prefabUvs.Count > 0)
        {
            rootUVs = prefabUvs;
        }

        foreach (var strand in instantiatedPrefabsList)
        {
            if (strand == null) continue;
            if (prefabUvs.Count > 0) {
                rootColors.Add(strand.GetKnotColor(0));
                continue; }
            Vector3 rootWorldPos = strand.transform.position;

            // Find closest mesh vertex to root
            int closest = 0;
            float minDist = float.MaxValue;
            for (int i = 0; i < vertices.Length; i++)
            {
                float dist = (transform.TransformPoint(vertices[i]) - rootWorldPos).sqrMagnitude;
                if (dist < minDist)
                {
                    minDist = dist;
                    closest = i;
                }
            }
            Vector2 uv = uvs[closest];
            Color rootColor = strand.GetKnotColor(0);
            //Debug.Log($"Root {strand.name}: Color={rootColor} UV={uv}");
            rootUVs.Add(uv);
            rootColors.Add(rootColor);
        }
        prefabUvs = rootUVs;

        // 1. Optimize pixel painting by modifying the Color32 array in memory (100x faster than GetPixel/SetPixel)
        for (int i = 0; i < rootUVs.Count; i++)
        {
            Vector2 uv = rootUVs[i];
            Color color = rootColors[i];
            color.a = 1f;

            int px = Mathf.RoundToInt(uv.x * (textureSize - 1));
            int py = Mathf.RoundToInt(uv.y * (textureSize - 1));
            int radiusPx = Mathf.Max(1, Mathf.RoundToInt(brushRadius * textureSize));

            for (int y = -radiusPx; y <= radiusPx; y++)
            {
                int ty = py + y;
                if (ty < 0 || ty >= textureSize) continue;
                for (int x = -radiusPx; x <= radiusPx; x++)
                {
                    int tx = px + x;
                    if (tx < 0 || tx >= textureSize) continue;
                    float dist = (x * x + y * y) / (float)(radiusPx * radiusPx);
                    if (dist > 1f) continue;

                    int index = ty * textureSize + tx;

                    // Optional soft edge:
                    float brushAlpha = Mathf.Clamp01(1f - dist);
                    //float brushAlpha = 1f;

                    Color existing = pixels[index];
                    float outAlpha = brushAlpha + existing.a * (1f - brushAlpha);

                    if (outAlpha > 0f)
                    {
                        float r = (color.r * brushAlpha + existing.r * existing.a * (1f - brushAlpha)) / outAlpha;
                        float g = (color.g * brushAlpha + existing.g * existing.a * (1f - brushAlpha)) / outAlpha;
                        float b = (color.b * brushAlpha + existing.b * existing.a * (1f - brushAlpha)) / outAlpha;
                        pixels[index] = new Color(r, g, b, outAlpha);
                    }
                }
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();

        // Assign to material (ensure your shader uses _MainTex and supports transparency)
        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null && renderer.material != null)
        {
            Material mat = renderer.material;
            mat.SetTexture("_BaseMap", tex);
            //mat.SetTexture("_MainTex", tex);

            // Properly configure URP Lit Transparency
            //mat.SetFloat("_Surface", 1f); // 1 = Transparent
            //mat.SetFloat("_Blend", 0f);   // 0 = Alpha Blend
            //mat.SetFloat("_AlphaClip", 0f);
            //mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            //mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            //mat.SetFloat("_ZWrite", 0f);

            //mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            //mat.DisableKeyword("_ALPHATEST_ON");
            //mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");

            //mat.SetOverrideTag("RenderType", "Transparent");
            //mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
    }

    /// <summary>
    /// Paints a texture of one strand on top of the previous texture (no transparency updates)
    /// </summary>
    /// <param name="textureSize">Texture resolution (e.g., 1024)</param>
    /// <param name="brushRadius">Brush radius in UV space (e.g., 0.02f)</param>
    public void PaintHaircapTexture(HairStrandJob strand, int textureSize = 1024, float brushRadius = 0.04f)
    {
        Renderer renderer = GetComponent<Renderer>();
        Material mat = renderer.material;

        // Create transparent texture
        Texture2D tex = mat.GetTexture("_BaseMap") as Texture2D;
       // Texture2D tex = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false);
        Color32[] pixels = tex.GetPixels32();

        // Find closest mesh vertex to root
        Vector2 uv = prefabUvs[strand.distributorIndex];
        Color rootColor = strand.GetKnotColor(0);
        rootColor.a = 1f;

        int px = Mathf.RoundToInt(uv.x * (textureSize - 1));
        int py = Mathf.RoundToInt(uv.y * (textureSize - 1));
        int radiusPx = Mathf.Max(1, Mathf.RoundToInt(brushRadius * textureSize));

        for (int y = -radiusPx; y <= radiusPx; y++)
        {
            int ty = py + y;
            if (ty < 0 || ty >= textureSize) continue;
            for (int x = -radiusPx; x <= radiusPx; x++)
            {
                int tx = px + x;
                if (tx < 0 || tx >= textureSize) continue;
                float dist = (x * x + y * y) / (float)(radiusPx * radiusPx);
                if (dist > 1f) continue;

                int index = ty * textureSize + tx;

                // Optional soft edge:
                float brushAlpha = Mathf.Clamp01(1f - dist);
                //float brushAlpha = 1f;

                Color existing = pixels[index];
                float outAlpha = brushAlpha + existing.a * (1f - brushAlpha);

                if (outAlpha > 0f)
                {
                    float r = (rootColor.r * brushAlpha + existing.r * (1f - brushAlpha)) / outAlpha;
                    float g = (rootColor.g * brushAlpha + existing.g * (1f - brushAlpha)) / outAlpha;
                    float b = (rootColor.b * brushAlpha + existing.b * (1f - brushAlpha)) / outAlpha;
                    pixels[index] = new Color(r, g, b, outAlpha);
                }
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        // Assign to material (ensure your shader uses _MainTex and supports transparency)
        if (renderer != null && renderer.material != null)
        {
            mat.SetTexture("_BaseMap", tex);
            //mat.SetTexture("_MainTex", tex);
        }
    }

    /* //function for clearing an array
    private void ClearExistingPrefabs()
    {
        if (instantiatedPrefabs != null)
        {
            for (int i = 0; i < instantiatedPrefabs.Length; i++)
            {
                if (instantiatedPrefabs[i] != null)
                {
                    if (Application.isPlaying) Destroy(instantiatedPrefabs[i]);
                    else DestroyImmediate(instantiatedPrefabs[i]);
                }
            }
        }
        instantiatedPrefabs = null;
    }*/
}