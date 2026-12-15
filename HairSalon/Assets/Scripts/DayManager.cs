using UnityEngine;
using TMPro;
using Borodar.FarlandSkies.LowPoly;

public class DayManager : MonoBehaviour
{
    [Header("References")]
    public SkyboxCycleManager cycle;
    public ClientGenerator clientGenerator;
    public TMP_Text summaryText;

    [Header("Day")]
    public float dayLengthSeconds = 300f;
    public float morningProgress = 20f;
    public float nightStartProgress = 70f;
    public float nightEndProgress = 90f; 
    public float nightFadeSeconds = 30f;

    public bool IsNight { get; private set; }
    public int TotalStars { get; private set; }
    public int ClientsServed { get; private set; }

    private float elapsed;
    private bool dayEnded;

    private void Start()
    {
        if (cycle == null) cycle = SkyboxCycleManager.Instance;
        if (cycle != null)
        {
            cycle.Paused = true;
            cycle.CycleProgress = morningProgress;
        }
        if (summaryText != null) summaryText.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (cycle == null) return;
        elapsed += Time.deltaTime;

        float progress;
        if (elapsed < dayLengthSeconds)
        {
            //Morning to dusk
            progress = Mathf.Lerp(morningProgress, nightStartProgress, elapsed / dayLengthSeconds);
        }
        else
        {
            //The night falls once, the clients are told to close the salon
            if (!IsNight)
            {
                IsNight = true;
                if (clientGenerator != null) clientGenerator.OnNightFall();
            }
            //Dusk to deep night
            float t = Mathf.Clamp01((elapsed - dayLengthSeconds) / Mathf.Max(nightFadeSeconds, 0.01f));
            progress = Mathf.Lerp(nightStartProgress, nightEndProgress, t);
        }

        cycle.CycleProgress = Mathf.Repeat(progress, 100f);
    }

    //Called by the ClientGenerator when a client has been reviewed
    public void AddReview(int stars)
    {
        TotalStars += stars;
        ClientsServed++;
    }

    //Called by the ClientGenerator when the night has fallen and nobody is in the chair anymore
    public void EndDay()
    {
        if (dayEnded) return;
        dayEnded = true;

        if (summaryText != null)
        {
            summaryText.gameObject.SetActive(true);
            summaryText.text = "Day over!\nClients served: " + ClientsServed +
                "\nStars collected: " + TotalStars + " / " + (ClientsServed * 5);
        }
        Debug.Log("Day over, stars collected: " + TotalStars + " from " + ClientsServed + " clients");
    }
}
