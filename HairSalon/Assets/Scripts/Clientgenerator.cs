using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections;

public class ClientGenerator : MonoBehaviour
{

    public TMP_Text clientText;
    public TMP_Text typeText;
    public TMP_Text wantsText;

    //Lists the random client is picked from, edit these in the Inspector or here
    public string[] names = { "Morgana", "Lilith", "Isolde", "Beatrice", "Seraphina", "Willow", "Rowena", "Esmeralda", "Ophelia", "Griselda", "Mavis", "Persephone" };
    public string[] types = { "Zombie", "Vampire", "Werewolf" };
    public string[] wants = { "Haircut", "Hair dyeing", "Hair washing", "Hair styling", "Hair trim" };

    //How many things a client can want at most, every client wants at least 1
    public int maxWants = 3;

    private bool clientAccepted;

    public ShowerSeatSwap showerSwap;

    //The hair a client type gets, the type has to be written exactly like in the types list
    [System.Serializable]
    public class HairProfile
    {
        public string type;
        public HairStyleSO hairStyle;
    }

    [Header("Hair")]
    public MeshPrefabDistributorJob hairDistributor;
    public HairProfile[] hairProfiles;

    [Header("Mirror")]
    public GameObject[] mirrorObjects;
    public string[] noReflectionTypes = {"Vampire"};

    //The skin tint a client type gets, the type has to be written exactly like in the types list
    [System.Serializable]
    public class SkinProfile
    {
        public string type;
        [ColorUsage(false, true)] public Color skinColor = Color.white; //HDR, values above 1 make the skin brighter
    }

    //A mesh that shows skin and which of its materials is the skin
    [System.Serializable]
    public class SkinTarget
    {
        public Renderer renderer;
        public int materialIndex = 0;
    }

    [Header("Skin")]
    public SkinTarget[] skinTargets; //every mesh that should change color
    public string colorProperty = "_BaseColor"; //URP Lit uses _BaseColor, Built-in uses _Color
    public SkinProfile[] skinProfiles;

    private MaterialPropertyBlock skinBlock;

    [Header("Client Picture")]
    public Image faceImage; //gets the skin color of the client type
    public Image hairImage; //gets the color of the client's hair

    [Header("Client Character")]
    public GameObject clientObject; //StylizedFemale, only shown after the client is accepted

    [Header("Review")]
    public HairReviewSystem reviewSystem;
    public Color[] dyeColors = { Color.red, Color.blue, Color.green, Color.magenta, Color.yellow };
    private string[] dyeColorNames = { "red", "blue", "green", "magenta", "yellow" };
    public float nextClientDelay = 6f;
    public Image targetColorImage; // optional swatch on the TV, shown only for dyeing clients

    public float targetLengthRatio { get; private set; }
    public Color targetColor { get; private set; }

    //The client that is currently shown on the TV
    public string currentName { get; private set; }
    public string currentType { get; private set; }
    //All the things the current client wants
    public List<string> currentWants = new List<string>();

    public DayManager dayManager;

    private void Start()
    {
        NextClient();
    }

    //Picks a random name, monster type and 1 to maxWants different wishes and shows them on the TV
    public void NextClient()
    {
        CancelInvoke(nameof(NextClient));
        if (showerSwap != null) showerSwap.ReturnToStart();
        if (dayManager != null && dayManager.IsNight)
        {
            if (clientObject != null) clientObject.SetActive(false);
            SetMirrorObjects(false);
            ShowClosed();
            dayManager.EndDay();
            return;
        }
        currentName = names[Random.Range(0, names.Length)];
        currentType = types[Random.Range(0, types.Length)];

        //The character is hidden until the client is accepted, the TV picture shows the client before that
        if (clientObject != null) clientObject.SetActive(false);
        SetMirrorObjects(false);
        SetPicture();

        //How many things this client wants (Random.Range with ints leaves out the max value)
        int count = Mathf.Min(Random.Range(1, maxWants + 1), wants.Length);

        //Take items out of a copy of the list so the same thing is never picked twice
        List<string> pool = new List<string>(wants);
        currentWants.Clear();
        for (int i = 0; i < count; i++)
        {
            int pick = Random.Range(0, pool.Count);
            currentWants.Add(pool[pick]);
            pool.RemoveAt(pick);
        }

        clientText.text = "Client: " + currentName;
        typeText.text = "Type: " + currentType;
        wantsText.text = "Wants: " + string.Join(", ", currentWants);

        if (currentWants.Contains("Haircut")) targetLengthRatio = Random.Range(0.3f, 0.6f);
        else if (currentWants.Contains("Hair trim")) targetLengthRatio = Random.Range(0.8f, 0.9f);
        else targetLengthRatio = 1f;

        bool wantsDye = currentWants.Contains("Hair dyeing");
        int dyeNum = Random.Range(0, dyeColors.Length);
        targetColor = wantsDye ? dyeColors[dyeNum] : OriginalHairColor();
        string dyeName = dyeColorNames[dyeNum];
        if (targetColorImage != null)
        {
            targetColorImage.gameObject.SetActive(wantsDye);
            targetColorImage.color = targetColor;
        }

        // Tell the player the wanted length
        List<string> shown = new List<string>();
        foreach (string w in currentWants)
        {
            shown.Add((w == "Haircut" || w == "Hair trim") ? w + " (to " + Mathf.RoundToInt(targetLengthRatio * 100) + "%)" : 
                (w == "Hair dyeing") ? w + " " + dyeName:w);
        }
        wantsText.text = "Wants: " + string.Join(", ", shown);
    }

    //Finds the hair profile of the current type and spawns that hair on the head
    private void SpawnHair()
    {
        foreach (var profile in hairProfiles)
        {
            if (profile.type == currentType)
            {
                if (hairDistributor != null) hairDistributor.GenerateHairstyle(profile.hairStyle);//hairDistributor.SetupAndDistribute(profile.hairStyle);
                return;
            }
        }
        Debug.LogWarning("No hair profile for type " + currentType);
    }

    //Colors the face and hair on the TV picture for the current type
    private void SetPicture()
    {
        foreach (var profile in skinProfiles)
        {
            if (profile.type == currentType)
            {
                if (faceImage != null) faceImage.color = ToUIColor(profile.skinColor);
                break;
            }
        }

        foreach (var profile in hairProfiles)
        {
            if (profile.type == currentType)
            {
                SetHairPicture(profile.hairStyle);
                break;
            }
        }
    }

    //UI colors can't go above 1, so bright HDR colors are scaled down instead of turning white
    private Color ToUIColor(Color color)
    {
        float max = Mathf.Max(color.r, color.g, color.b);
        if (max > 1f) color /= max;
        color.a = 1f;
        return color;
    }

    //Colors the hair on the TV picture with the color of the hair prefab
    private void SetHairPicture(HairStyleSO style)
    {
        if (hairImage == null || style == null || style.hairPrefab == null) return;
        if (style.hairPrefab.TryGetComponent(out HairStrandJob strand)) hairImage.color = strand.BaseColor;
    }

    //Finds the skin profile of the current type and tints the skin with it
    private void SetSkin()
    {
        foreach (var profile in skinProfiles)
        {
            if (profile.type == currentType)
            {
                //property block tints these renderers only and doesn't change the material asset
                if (skinBlock == null) skinBlock = new MaterialPropertyBlock();
                if (skinTargets != null)
                {
                    foreach (var target in skinTargets)
                    {
                        if (target.renderer == null) continue;
                        target.renderer.GetPropertyBlock(skinBlock, target.materialIndex);
                        skinBlock.SetColor(colorProperty, profile.skinColor);
                        target.renderer.SetPropertyBlock(skinBlock, target.materialIndex);
                    }
                }
                return;
            }
        }
        Debug.LogWarning("No skin profile for type " + currentType);
    }

    //Shows the character on the chair and gives her the hair and skin of the current type
    private void SpawnClient()
    {
        if (clientObject != null) clientObject.SetActive(true);
        SpawnHair();
        SetSkin();
        SetMirrorObjects(System.Array.IndexOf(noReflectionTypes, currentType) < 0);
    }

    // Mirror copies are only shown while a client sits in the chair, and never for the types that have no reflection
    private void SetMirrorObjects(bool visible)
    {
        if (mirrorObjects == null) return;
        foreach (GameObject go in mirrorObjects)
            if (go != null) go.SetActive(visible);
    }

    //Hook this to the On Pressed event of the yes button
    public void Accept()
    {
        if (dayManager != null && dayManager.IsNight) return;
        if (clientAccepted || IsInvoking(nameof(NextClient))) return; // already serving, or review is showing
        clientAccepted = true;

        Debug.Log("Accepted " + currentName + " the " + currentType + " who wants: " + string.Join(", ", currentWants));
        SpawnClient();
        if (reviewSystem != null) reviewSystem.BeginSession(targetLengthRatio, targetColor, currentWants.Count);
    }

    //Turns the client away and shows a new one
    public void Decline()
    {
        if (clientAccepted) return; // can't turn away someone already in the chair
        Debug.Log("Declined " + currentName);
        NextClient();
    }

    private Color OriginalHairColor()
    {
        foreach (var profile in hairProfiles)
            if (profile.type == currentType && profile.hairStyle != null && profile.hairStyle.hairPrefab != null
                && profile.hairStyle.hairPrefab.TryGetComponent(out HairStrandJob strand))
                return strand.BaseColor;
        return Color.white;
    }

    // Hook this to a Done button
    public void Finish()
    {
        if (!clientAccepted || reviewSystem == null) return;
        clientAccepted = false;
        HairReviewSystem.Result result = reviewSystem.Finish();
        if (dayManager != null) dayManager.AddReview(result.overall);
        Invoke(nameof(NextClient), nextClientDelay);
    }

    public void doExitGame()
    {
        Application.Quit();
    }

    public void OnNightFall()
    {
        if (!clientAccepted && !IsInvoking(nameof(NextClient))) NextClient();
    }

    //Replaces the client on the TV with a closed message
    private void ShowClosed()
    {
        clientText.text = "The salon is closed";
        typeText.text = "";
        wantsText.text = "See you tomorrow!";
        if (faceImage != null) faceImage.gameObject.SetActive(false);
        if (hairImage != null) hairImage.gameObject.SetActive(false);
        if (targetColorImage != null) targetColorImage.gameObject.SetActive(false);
    }

    public void ResetForNewDay()
    {
        clientAccepted = false;
        CancelInvoke();
        if (clientObject != null) clientObject.SetActive(false);
        SetMirrorObjects(false);
    }
}